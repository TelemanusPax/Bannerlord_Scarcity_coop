using System;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// The game's alliance model, decorated: with "Reunify the Empire" on, two empire kingdoms can't ally (rival
    /// claimants to one throne stay hostile). An alliance made before stays until it ends. Everything else is
    /// delegated. Deterministic (kingdom ids and a setting), so it agrees on every machine.
    /// </summary>
    internal sealed class SnsAllianceModel : AllianceModel
    {
        public override CampaignTime MaxDurationOfAlliance => BaseModel.MaxDurationOfAlliance;
        public override CampaignTime MaxDurationOfWarParticipation => BaseModel.MaxDurationOfWarParticipation;
        public override int MaxNumberOfAlliances => BaseModel.MaxNumberOfAlliances;
        public override CampaignTime DurationForOffers => BaseModel.DurationForOffers;

        public override bool CanMakeAlliance(Kingdom kingdom, Kingdom targetKingdom, IFaction evaluatingFaction, out TextObject reason,
            bool includeReason = false)
        {
            if (!BaseModel.CanMakeAlliance(kingdom, targetKingdom, evaluatingFaction, out reason, includeReason)) return false;
            try
            {
                if (!WarState.IsImperialPair(kingdom, targetKingdom)) return true;
                reason = includeReason
                    ? new TextObject("{=sns_war_no_imperial_alliance}Rival claimants to the Empire will not ally.")
                    : null;
                return false;
            }
            catch (Exception ex)
            {
                Log.Error(WarState.FeatureId, ex, "CanMakeAlliance");
                return true;
            }
        }

        public override int GetCallToWarCost(Kingdom callingKingdom, Kingdom calledKingdom, Kingdom kingdomToCallToWarAgainst) =>
            BaseModel.GetCallToWarCost(callingKingdom, calledKingdom, kingdomToCallToWarAgainst);

        public override ExplainedNumber GetScoreOfStartingAlliance(Kingdom kingdomDeclaresAlliance, Kingdom kingdomDeclaredAlliance,
            out TextObject explanation, bool includeDescription = false) =>
            BaseModel.GetScoreOfStartingAlliance(kingdomDeclaresAlliance, kingdomDeclaredAlliance, out explanation, includeDescription);

        public override float GetSupportScoreOfStartingAllianceForClan(Kingdom kingdomDeclaresAlliance, Kingdom kingdomDeclaredAlliance,
            Clan evaluatingClan, out TextObject explanation, bool includeDescription = false) =>
            BaseModel.GetSupportScoreOfStartingAllianceForClan(kingdomDeclaresAlliance, kingdomDeclaredAlliance, evaluatingClan,
                out explanation, includeDescription);

        public override float GetScoreOfCallingToWar(Kingdom callingKingdom, Kingdom calledKingdom, Kingdom kingdomToCallToWarAgainst,
            IFaction evaluatingFaction, out TextObject reason) =>
            BaseModel.GetScoreOfCallingToWar(callingKingdom, calledKingdom, kingdomToCallToWarAgainst, evaluatingFaction, out reason);

        public override float GetScoreOfJoiningWar(Kingdom offeringKingdom, Kingdom kingdomToOfferToJoinWarWith,
            Kingdom kingdomToOfferToJoinWarAgainst, IFaction evaluatingFaction, out TextObject reason) =>
            BaseModel.GetScoreOfJoiningWar(offeringKingdom, kingdomToOfferToJoinWarWith, kingdomToOfferToJoinWarAgainst, evaluatingFaction,
                out reason);

        public override int GetInfluenceCostOfProposingStartingAlliance(Clan proposingClan) =>
            BaseModel.GetInfluenceCostOfProposingStartingAlliance(proposingClan);

        public override int GetInfluenceCostOfCallingToWar(Clan proposingClan) => BaseModel.GetInfluenceCostOfCallingToWar(proposingClan);

        public override float GetAllianceFactorForDeclaringWar(IFaction factionDeclaresWar, IFaction factionDeclaredWar) =>
            BaseModel.GetAllianceFactorForDeclaringWar(factionDeclaresWar, factionDeclaredWar);

        public override float GetAllianceFactorForDeclaringPeace(IFaction factionDeclaresPeace, IFaction factionDeclaredPeace) =>
            BaseModel.GetAllianceFactorForDeclaringPeace(factionDeclaresPeace, factionDeclaredPeace);

        public override Clan GetProposerClanForAllianceDecision(Kingdom proposerKingdom, Kingdom proposedKingdom) =>
            BaseModel.GetProposerClanForAllianceDecision(proposerKingdom, proposedKingdom);
    }
}
