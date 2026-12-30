using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.BarterSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.LogEntries;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// The game's diplomacy model, decorated (everything else delegated). The game's AI proposes peace when its
    /// peace score passes its decision threshold and the other side finds peace "suitable", and war when its war score
    /// does; kingdom votes and the player's options read the same functions. This adds:
    /// <list type="bullet">
    /// <item>peace scores (kingdom and clan alike): exhausted kingdoms seek peace, fresh ones fight on, untaken claims
    /// hold a kingdom in the war and taken ones let it go (<see cref="WarDecisions.PeaceBias"/>);</item>
    /// <item>"is peace suitable": no peace between two empire kingdoms below the imperial exhaustion, and an attacker
    /// with untaken claims below the seek-peace exhaustion refuses (<see cref="WarDecisions.RefusesPeace"/>);</item>
    /// <item>war scores: empire kingdoms want war with each other again soon after a peace, exhaustion holds anyone
    /// back (<see cref="WarDecisions.WarBias"/>);</item>
    /// <item>daily tribute: cut for each claimed town the receiver took from the payer;</item>
    /// <item>wars without end (Middle-earth, <see cref="EndlessWars"/>): no peace is suitable there, and a co-op player's
    /// game learns from the host which wars those are.</item>
    /// </list>
    /// Biases scale with the game's decision threshold. Inputs are synchronised game state (war statistics, owners)
    /// plus the claims of the ledger this machine sees; the AI only decides on the authority, so a co-op player's
    /// game differs at most in what its kingdom screen shows before its ledger answer arrives.
    /// </summary>
    internal sealed class SnsDiplomacyModel : DiplomacyModel
    {
        /// <summary>The game's "always" and "never" scores (peace with an unreachable realm, war that can't happen).</summary>
        private const float SentinelScore = 10000000f;

        private const int MaxLoggedErrors = 5;
        private static int _errors;

        /// <summary>Inside the game's tribute formula (models run on the main thread only).</summary>
        private static int _tributeDepth;

        public override int MaxRelationLimit => BaseModel.MaxRelationLimit;
        public override int MinRelationLimit => BaseModel.MinRelationLimit;
        public override int MaxNeutralRelationLimit => BaseModel.MaxNeutralRelationLimit;
        public override int MinNeutralRelationLimit => BaseModel.MinNeutralRelationLimit;
        public override int MinimumRelationWithConversationCharacterToJoinKingdom => BaseModel.MinimumRelationWithConversationCharacterToJoinKingdom;
        public override int GiftingTownRelationshipBonus => BaseModel.GiftingTownRelationshipBonus;
        public override int GiftingCastleRelationshipBonus => BaseModel.GiftingCastleRelationshipBonus;
        public override float WarDeclarationScorePenaltyAgainstTradePartners => BaseModel.WarDeclarationScorePenaltyAgainstTradePartners;

        // ------------------------------------------------------------------ decorated

        public override float GetScoreOfDeclaringPeaceForClan(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace, Clan evaluatingClan,
            out TextObject reason, bool includeReason = false)
        {
            var score = BaseModel.GetScoreOfDeclaringPeaceForClan(factionDeclaresPeace, factionDeclaredPeace, evaluatingClan, out reason, includeReason);
            return score + PeaceAdjustment(factionDeclaresPeace, factionDeclaredPeace, score);
        }

        public override float GetScoreOfDeclaringPeace(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace)
        {
            var score = BaseModel.GetScoreOfDeclaringPeace(factionDeclaresPeace, factionDeclaredPeace);
            return score + PeaceAdjustment(factionDeclaresPeace, factionDeclaredPeace, score);
        }

        public override bool IsPeaceSuitable(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace)
        {
            // Asked here and not of the kingdoms' permission model, which itself asks whether a peace is suitable.
            if (IsAtConstantWar(factionDeclaresPeace, factionDeclaredPeace)) return false;
            try
            {
                // Our rules first: a side whose war goals are met, whose enemy is beaten or that seeks peace itself
                // accepts, whatever the game's own test (how little the other side wants peace) would say.
                if (Accepts(factionDeclaresPeace, factionDeclaredPeace)) return true;
            }
            catch (Exception ex)
            {
                ReportError(ex, "IsPeaceSuitable (accepts)");
            }

            // The game's own test already reads the decorated peace scores (it asks Campaign.Current.Models).
            if (!BaseModel.IsPeaceSuitable(factionDeclaresPeace, factionDeclaredPeace)) return false;
            try
            {
                return !Refuses(factionDeclaresPeace, factionDeclaredPeace);
            }
            catch (Exception ex)
            {
                ReportError(ex, "IsPeaceSuitable");
                return true;
            }
        }

        public override float GetScoreOfDeclaringWar(IFaction factionDeclaresWar, IFaction factionDeclaredWar, Clan evaluatingClan,
            out TextObject reason, bool includeReason = false)
        {
            var score = BaseModel.GetScoreOfDeclaringWar(factionDeclaresWar, factionDeclaredWar, evaluatingClan, out reason, includeReason);
            return score + WarAdjustment(factionDeclaresWar, factionDeclaredWar, score);
        }

        public override int GetDailyTributeToPay(Clan factionToPay, Clan factionToReceive, out int tributeDurationInDays)
        {
            // The game's tribute formula reads both sides' peace scores; it sees its own, without the biases above
            // (an exhausted payer would otherwise always land in the top tribute tier).
            int tribute;
            _tributeDepth++;
            try
            {
                tribute = BaseModel.GetDailyTributeToPay(factionToPay, factionToReceive, out tributeDurationInDays);
            }
            finally
            {
                _tributeDepth--;
            }

            try
            {
                if (tribute <= 0) return tribute;
                var t = WarState.Tuning();
                if (!t.Claims) return tribute;
                var payer = factionToPay?.MapFaction as Kingdom;
                var receiver = factionToReceive?.MapFaction as Kingdom;
                if (payer == null || receiver == null || payer == receiver) return tribute;
                var tally = WarState.Tally(receiver, payer);
                var scaled = WarDecisions.ScaleTribute(tribute, WarDecisions.TributeFactor(tally.Taken, t));
                if (scaled <= 0)
                {
                    tributeDurationInDays = 0;
                    return 0;
                }

                return scaled;
            }
            catch (Exception ex)
            {
                ReportError(ex, "GetDailyTributeToPay");
                return tribute;
            }
        }

        private float PeaceAdjustment(IFaction declares, IFaction declared, float baseScore)
        {
            if (_tributeDepth > 0) return 0f;
            try
            {
                var t = WarState.Tuning();
                if (!t.AiDecisions || IsSentinel(baseScore)) return 0f;
                if (!(declares is Kingdom a) || !(declared is Kingdom b) || a == b || !a.IsAtWarWith(b)) return 0f;
                var unit = WarDecisions.Unit(BaseModel.GetDecisionMakingThreshold(a));
                return WarDecisions.PeaceScore(baseScore, unit, WarState.Exhaustion(a, b), WarState.Tally(a, b), t) - baseScore;
            }
            catch (Exception ex)
            {
                ReportError(ex, "peace score");
                return 0f;
            }
        }

        /// <summary>Whether <paramref name="declared"/> accepts the peace <paramref name="declares"/> would make, by our rules.</summary>
        private static bool Accepts(IFaction declares, IFaction declared)
        {
            var t = WarState.Tuning();
            if (!t.AiDecisions) return false;
            if (!(declares is Kingdom a) || !(declared is Kingdom b) || a == b || a.IsEliminated || b.IsEliminated || !a.IsAtWarWith(b))
                return false;
            return WarDecisions.AcceptsPeace(WarState.IsImperialPair(a, b), WarState.Exhaustion(a, b), WarState.Exhaustion(b, a),
                WarState.Tally(b, a), t);
        }

        /// <summary>Whether <paramref name="declared"/> refuses the peace <paramref name="declares"/> would make.</summary>
        private static bool Refuses(IFaction declares, IFaction declared)
        {
            var t = WarState.Tuning();
            if (!t.AiDecisions) return false;
            if (!(declares is Kingdom a) || !(declared is Kingdom b) || a == b || !a.IsAtWarWith(b)) return false;
            return WarDecisions.RefusesPeace(WarState.IsImperialPair(a, b), WarState.Exhaustion(a, b), WarState.Exhaustion(b, a),
                WarState.Tally(b, a), t);
        }

        private float WarAdjustment(IFaction declares, IFaction declared, float baseScore)
        {
            try
            {
                var t = WarState.Tuning();
                if (!t.AiDecisions || IsSentinel(baseScore)) return 0f;
                if (!(declares is Kingdom a) || !(declared is Kingdom b) || a == b || a.IsAtWarWith(b)) return 0f;
                var unit = WarDecisions.Unit(BaseModel.GetDecisionMakingThreshold(b));
                return WarDecisions.WarScore(baseScore, unit, WarState.IsImperialPair(a, b), WarState.Residual(a, b),
                    WarState.WorstOngoingExhaustion(a), t) - baseScore;
            }
            catch (Exception ex)
            {
                ReportError(ex, "war score");
                return 0f;
            }
        }

        /// <summary>
        /// The game's "always" and "never", also with something added: Tales from the Age of Men subtracts them from a score
        /// (10,000,000 for a war whose time hasn't come, ten times that for allies), so they seldom come out round.
        /// </summary>
        private static bool IsSentinel(float score) => float.IsNaN(score) || Math.Abs(score) >= SentinelScore * 0.9f;

        private static void ReportError(Exception ex, string where)
        {
            _errors++;
            if (_errors <= MaxLoggedErrors) Log.Error(WarState.FeatureId, ex, where);
        }

        // ------------------------------------------------------------------ delegated

        public override float GetStrengthThresholdForNonMutualWarsToBeIgnoredToJoinKingdom(Kingdom kingdomToJoin) =>
            BaseModel.GetStrengthThresholdForNonMutualWarsToBeIgnoredToJoinKingdom(kingdomToJoin);

        public override int GetEffectiveRelationChange(Hero originalHero, Hero originalGainedRelationWith, int relationChange) =>
            BaseModel.GetEffectiveRelationChange(originalHero, originalGainedRelationWith, relationChange);

        public override int GetInfluenceAwardForSettlementCapturer(Settlement settlement) =>
            BaseModel.GetInfluenceAwardForSettlementCapturer(settlement);

        public override float GetHourlyInfluenceAwardForRaidingEnemyVillage(MobileParty mobileParty) =>
            BaseModel.GetHourlyInfluenceAwardForRaidingEnemyVillage(mobileParty);

        public override float GetHourlyInfluenceAwardForBesiegingEnemyFortification(MobileParty mobileParty) =>
            BaseModel.GetHourlyInfluenceAwardForBesiegingEnemyFortification(mobileParty);

        public override float GetHourlyInfluenceAwardForBeingArmyMember(MobileParty mobileParty) =>
            BaseModel.GetHourlyInfluenceAwardForBeingArmyMember(mobileParty);

        public override float GetScoreOfClanToJoinKingdom(Clan clan, Kingdom kingdom) => BaseModel.GetScoreOfClanToJoinKingdom(clan, kingdom);

        public override float GetScoreOfClanToLeaveKingdom(Clan clan, Kingdom kingdom) => BaseModel.GetScoreOfClanToLeaveKingdom(clan, kingdom);

        public override float GetScoreOfKingdomToGetClan(Kingdom kingdom, Clan clan) => BaseModel.GetScoreOfKingdomToGetClan(kingdom, clan);

        public override float GetScoreOfKingdomToSackClan(Kingdom kingdom, Clan clan) => BaseModel.GetScoreOfKingdomToSackClan(kingdom, clan);

        public override float GetScoreOfMercenaryToJoinKingdom(Clan clan, Kingdom kingdom) => BaseModel.GetScoreOfMercenaryToJoinKingdom(clan, kingdom);

        public override float GetScoreOfMercenaryToLeaveKingdom(Clan clan, Kingdom kingdom) => BaseModel.GetScoreOfMercenaryToLeaveKingdom(clan, kingdom);

        public override float GetScoreOfKingdomToHireMercenary(Kingdom kingdom, Clan mercenaryClan) =>
            BaseModel.GetScoreOfKingdomToHireMercenary(kingdom, mercenaryClan);

        public override float GetScoreOfKingdomToSackMercenary(Kingdom kingdom, Clan mercenaryClan) =>
            BaseModel.GetScoreOfKingdomToSackMercenary(kingdom, mercenaryClan);

        public override ExplainedNumber GetWarProgressScore(IFaction factionDeclaresWar, IFaction factionDeclaredWar, bool includeDescriptions = false) =>
            BaseModel.GetWarProgressScore(factionDeclaresWar, factionDeclaredWar, includeDescriptions);

        public override float GetScoreOfLettingPartyGo(MobileParty party, MobileParty partyToLetGo) => BaseModel.GetScoreOfLettingPartyGo(party, partyToLetGo);

        public override float GetValueOfHeroForFaction(Hero examinedHero, IFaction targetFaction, bool forMarriage = false) =>
            BaseModel.GetValueOfHeroForFaction(examinedHero, targetFaction, forMarriage);

        public override int GetRelationCostOfExpellingClanFromKingdom() => BaseModel.GetRelationCostOfExpellingClanFromKingdom();

        public override int GetInfluenceCostOfSupportingClan() => BaseModel.GetInfluenceCostOfSupportingClan();

        public override int GetInfluenceCostOfExpellingClan(Clan proposingClan) => BaseModel.GetInfluenceCostOfExpellingClan(proposingClan);

        public override int GetInfluenceCostOfProposingPeace(Clan proposingClan) => BaseModel.GetInfluenceCostOfProposingPeace(proposingClan);

        public override int GetInfluenceCostOfProposingWar(Clan proposingClan) => BaseModel.GetInfluenceCostOfProposingWar(proposingClan);

        public override int GetInfluenceValueOfSupportingClan() => BaseModel.GetInfluenceValueOfSupportingClan();

        public override int GetRelationValueOfSupportingClan() => BaseModel.GetRelationValueOfSupportingClan();

        public override int GetInfluenceCostOfAnnexation(Clan proposingClan) => BaseModel.GetInfluenceCostOfAnnexation(proposingClan);

        public override int GetInfluenceCostOfChangingLeaderOfArmy() => BaseModel.GetInfluenceCostOfChangingLeaderOfArmy();

        public override int GetInfluenceCostOfDisbandingArmy() => BaseModel.GetInfluenceCostOfDisbandingArmy();

        public override int GetRelationCostOfDisbandingArmy(bool isLeaderParty) => BaseModel.GetRelationCostOfDisbandingArmy(isLeaderParty);

        public override int GetInfluenceCostOfPolicyProposalAndDisavowal(Clan proposingClan) =>
            BaseModel.GetInfluenceCostOfPolicyProposalAndDisavowal(proposingClan);

        public override int GetInfluenceCostOfAbandoningArmy() => BaseModel.GetInfluenceCostOfAbandoningArmy();

        public override int GetEffectiveRelation(Hero hero, Hero hero1) => BaseModel.GetEffectiveRelation(hero, hero1);

        public override int GetBaseRelation(Hero hero, Hero hero1) => BaseModel.GetBaseRelation(hero, hero1);

        public override void GetHeroesForEffectiveRelation(Hero hero1, Hero hero2, out Hero effectiveHero1, out Hero effectiveHero2) =>
            BaseModel.GetHeroesForEffectiveRelation(hero1, hero2, out effectiveHero1, out effectiveHero2);

        public override int GetRelationChangeAfterClanLeaderIsDead(Hero deadLeader, Hero relationHero) =>
            BaseModel.GetRelationChangeAfterClanLeaderIsDead(deadLeader, relationHero);

        public override int GetRelationChangeAfterVotingInSettlementOwnerPreliminaryDecision(Hero supporter, bool hasHeroVotedAgainstOwner) =>
            BaseModel.GetRelationChangeAfterVotingInSettlementOwnerPreliminaryDecision(supporter, hasHeroVotedAgainstOwner);

        public override float GetClanStrength(Clan clan) => BaseModel.GetClanStrength(clan);

        public override float GetHeroCommandingStrengthForClan(Hero hero) => BaseModel.GetHeroCommandingStrengthForClan(hero);

        public override float GetHeroGoverningStrengthForClan(Hero hero) => BaseModel.GetHeroGoverningStrengthForClan(hero);

        public override uint GetNotificationColor(ChatNotificationType notificationType) => BaseModel.GetNotificationColor(notificationType);

        public override float GetDecisionMakingThreshold(IFaction consideringFaction) => BaseModel.GetDecisionMakingThreshold(consideringFaction);

        public override float GetValueOfSettlementsForFaction(IFaction faction) => BaseModel.GetValueOfSettlementsForFaction(faction);

        public override bool CanSettlementBeGifted(Settlement settlement) => BaseModel.CanSettlementBeGifted(settlement);

        public override bool IsClanEligibleToBecomeRuler(Clan clan) => BaseModel.IsClanEligibleToBecomeRuler(clan);

        public override IEnumerable<BarterGroup> GetBarterGroups() => BaseModel.GetBarterGroups();

        public override int GetCharmExperienceFromRelationGain(Hero hero, float relationChange, ChangeRelationAction.ChangeRelationDetail detail) =>
            BaseModel.GetCharmExperienceFromRelationGain(hero, relationChange, detail);

        public override float DenarsToInfluence() => BaseModel.DenarsToInfluence();

        public override DiplomacyStance? GetShallowDiplomaticStance(IFaction faction1, IFaction faction2) =>
            BaseModel.GetShallowDiplomaticStance(faction1, faction2);

        public override DiplomacyStance GetDefaultDiplomaticStance(IFaction faction1, IFaction faction2) =>
            BaseModel.GetDefaultDiplomaticStance(faction1, faction2);

        public override bool IsAtConstantWar(IFaction faction1, IFaction faction2) =>
            BaseModel.IsAtConstantWar(faction1, faction2) || EndlessWars.HostSaysSo(faction1, faction2) || Ashen.AshenRealm.IsEndless(faction1, faction2);
    }
}
