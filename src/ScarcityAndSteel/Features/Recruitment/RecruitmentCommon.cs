using System;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>Campaign phase checks shared by the recruitment and economy features.</summary>
    internal static class CampaignState
    {
        /// <summary>
        /// False while a new campaign is being created (starting armies, initial volunteers and the initial party
        /// top-up stay vanilla); true from the first campaign tick and for every loaded save, including co-op clients.
        /// </summary>
        public static bool Started
        {
            get
            {
                var campaign = Campaign.Current;
                return campaign != null && campaign.GameStarted;
            }
        }

        /// <summary>
        /// The first days of a Middle-earth campaign, in which its own mod still makes the starting armies of its added
        /// realms and the first recruits of its castles (<see cref="CampaignOpening"/>). Never in the game's own world.
        /// </summary>
        public static bool Opening
        {
            get
            {
                if (!GameWorld.MiddleEarth) return false;
                var times = Campaign.Current?.Models?.CampaignTimeModel;
                return times != null && CampaignOpening.Covers(true, (CampaignTime.Now - times.CampaignStartTime).ToDays);
            }
        }
    }

    /// <summary>
    /// Which heroes are human players. Single-player: the main hero. Co-op: Coop's own player registry, read by
    /// reflection from GameInterface.Services.Heroes.Extensions.HeroExtensions.IsPlayerHero(Hero) so the mod has no
    /// compile-time dependency on Coop. If that method can't be found every non-local hero counts as AI.
    /// </summary>
    internal static class PlayerHeroes
    {
        private const string FeatureId = "recruit.rights";
        private static Func<Hero, bool> _coopIsPlayerHero;
        private static bool _resolved;

        public static bool IsHumanPlayer(Hero hero)
        {
            if (hero == null) return false;
            if (NetworkRole.HasLocalPlayer && hero == Hero.MainHero) return true;
            if (!NetworkRole.CoopActive) return false;
            var check = Resolve();
            if (check == null) return false;
            try
            {
                return check(hero);
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "Coop IsPlayerHero");
                return false;
            }
        }

        /// <summary>
        /// A human player's clan, also on Coop's server, where Clan.PlayerClan belongs to no player (DECISIONS CO21).
        /// </summary>
        public static bool IsPlayersClan(Clan clan)
            => clan != null && ((NetworkRole.HasLocalPlayer && clan == Clan.PlayerClan) || IsHumanPlayer(clan.Leader));

        private static Func<Hero, bool> Resolve()
        {
            if (_resolved) return _coopIsPlayerHero;
            _resolved = true;
            try
            {
                var type = AccessTools.TypeByName("GameInterface.Services.Heroes.Extensions.HeroExtensions");
                var method = type?.GetMethod("IsPlayerHero", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(Hero) }, null);
                if (method != null && method.ReturnType == typeof(bool))
                    _coopIsPlayerHero = (Func<Hero, bool>)Delegate.CreateDelegate(typeof(Func<Hero, bool>), method);
                else
                    Log.Warn("[" + FeatureId + "] Coop's IsPlayerHero not found; the other player's fiefs use the relation rule.");
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "resolve Coop IsPlayerHero");
            }
            return _coopIsPlayerHero;
        }
    }

    /// <summary>Applies the recruiting-rights rules (Core) to game objects.</summary>
    internal static class RightsService
    {
        public static RightsRules CurrentRules() => new RightsRules
        {
            PlayerMinTier = Settings.Int(K.RecruitRightsPlayerMinTier),
            FreeRelation = Settings.Int(K.RecruitRightsFreeRelation),
            PaidRelation = Settings.Int(K.RecruitRightsPaidRelation),
            FeePercent = Settings.Double(K.RecruitRightsFeePercent),
            Partner = RecruitingRights.PolicyFromSetting(Settings.Int(K.RecruitRightsPartnerPolicy)),
            PartnerRequests = Settings.On(K.RecruitRightsPartnerRequests),
            // Middle-earth's simpler rule (DECISIONS ME18); Calradia keeps the relation bands.
            Simple = GameWorld.MiddleEarth,
            RealmRelation = GameWorld.MiddleEarth ? Settings.Int(K.RecruitRightsRealmRelation) : RightsRules.Defaults.RealmRelation
        };

        /// <summary>True when rights apply to this requester at all (feature on; AI only if AI respects rights).</summary>
        public static bool Applies(bool requesterIsPlayer)
            => Settings.On(K.RecruitRights) && (requesterIsPlayer || Settings.On(K.RecruitRightsAiRespects));

        /// <summary>
        /// Whether <paramref name="requester"/> may recruit there, and on which terms: the recruiting rights where they
        /// apply to this requester, and the owner's own closed fiefs (<see cref="FiefRecruiting"/>) always.
        /// </summary>
        public static RightsDecision Check(Hero requester, Settlement settlement, bool requesterIsPlayer)
        {
            if (Applies(requesterIsPlayer)) return Decide(requester, settlement, requesterIsPlayer);
            if (!FiefRecruiting.IsClosed(settlement)) return RightsDecision.Free();
            var decision = Decide(requester, settlement, requesterIsPlayer);
            return decision.Refusal == RightsRefusal.FiefClosed ? decision : RightsDecision.Free();
        }

        /// <summary>
        /// Recruiting rights of <paramref name="requester"/> at a town, castle or village. At the other human player's
        /// fief their in-game answer (this machine's copy of the answers table) comes before the partner policy.
        /// </summary>
        public static RightsDecision Decide(Hero requester, Settlement settlement, bool requesterIsPlayer)
        {
            if (requester == null || settlement == null) return RightsDecision.Free();
            if (!(settlement.IsTown || settlement.IsCastle || settlement.IsVillage)) return RightsDecision.Free();
            var ownerClan = settlement.OwnerClan;
            var owner = ownerClan?.Leader;
            var requesterFaction = requester.MapFaction;
            var settlementFaction = settlement.MapFaction;
            var ownerIsOtherPlayer = owner != null && owner != requester && PlayerHeroes.IsHumanPlayer(owner);
            var request = new RightsRequest
            {
                RequesterIsPlayer = requesterIsPlayer,
                RequesterClanTier = requester.Clan?.Tier ?? 0,
                RequesterClanOwnsSettlement = ownerClan != null && requester.Clan == ownerClan,
                HasOwner = owner != null && owner.IsAlive && owner != requester,
                AtWar = requesterFaction != null && settlementFaction != null && requesterFaction != settlementFaction
                        && FactionManager.IsAtWarAgainstFaction(requesterFaction, settlementFaction),
                OwnerIsOtherPlayer = ownerIsOtherPlayer,
                PartnerDecision = requesterIsPlayer && ownerIsOtherPlayer && Settings.On(K.RecruitRightsPartnerRequests)
                    ? PartnerRights.Lookup(owner, requester, settlement)
                    : PartnerDecision.None,
                Relation = owner != null && owner != requester ? owner.GetRelation(requester) : 0,
                ClosedByOwner = FiefRecruiting.IsClosed(settlement)
            };
            if (GameWorld.MiddleEarth)
            {
                var ruler = (settlementFaction as Kingdom)?.Leader;
                request.RulerRelation = ruler != null && ruler != requester && ruler != owner ? ruler.GetRelation(requester) : (int?)null;
                request.RequesterIsRealmMember = IsRealmMember(requester, settlementFaction, requesterIsPlayer);
                request.AllowedByOwner = FiefRecruiting.Allows(ownerClan, requester);
            }

            return RecruitingRights.Decide(request, CurrentRules());
        }

        /// <summary>
        /// Middle-earth (DECISIONS ME18): the requester's clan serves the settlement's realm as a vassal or its ruler. The
        /// user named mercenaries only for players: a player's clan in mercenary service doesn't count, an AI clan's does.
        /// </summary>
        public static bool IsRealmMember(Hero requester, IFaction settlementFaction, bool requesterIsPlayer)
        {
            var clan = requester?.Clan;
            var sameRealm = clan != null && settlementFaction is Kingdom kingdom && clan.Kingdom == kingdom;
            return RecruitingRights.IsRealmMember(sameRealm, clan != null && clan.IsUnderMercenaryService, requesterIsPlayer);
        }

        /// <summary>The settlement whose notables currently offer <paramref name="troop"/> to a hero standing there.</summary>
        public static Settlement FindOfferingSettlement(Hero buyer, CharacterObject troop)
        {
            var settlement = buyer?.PartyBelongedTo?.CurrentSettlement ?? buyer?.CurrentSettlement;
            if (settlement == null || troop == null) return null;
            foreach (var notable in settlement.Notables)
            {
                var slots = notable?.VolunteerTypes;
                if (slots == null) continue;
                for (var i = 0; i < slots.Length; i++)
                    if (slots[i] == troop) return settlement;
            }
            return null;
        }
    }

    /// <summary>
    /// Applies the recruit price rules (Core: <see cref="RecruitPricing"/>) to game objects: the own-fief price (spec
    /// 1.6), and in other lords' fiefs the premium (spec 1.7) and the rights fee. A deterministic function of
    /// synchronised state (ownership, clan, kingdom policies, relation, the partner answers) and the campaign's
    /// settings, so every machine prices a recruit the same.
    /// </summary>
    internal static class RecruitPrices
    {
        public static RecruitPriceRules CurrentRules() => new RecruitPriceRules
        {
            OwnFiefEnabled = Settings.On(K.RecruitOwnFief),
            OwnFiefPercent = Settings.Double(K.RecruitOwnFiefPricePercent),
            FreeByPolicy = Settings.On(K.RecruitOwnFiefFreeByPolicy),
            // Middle-earth's simpler rights have no premium (DECISIONS ME18).
            PremiumPercent = GameWorld.MiddleEarth ? 0 : Settings.Double(K.RecruitRightsPremiumPercent)
        };

        /// <summary>The own-fief price or the rights terms (premium, fee) can change a price at all.</summary>
        public static bool AnyOn => Settings.On(K.RecruitOwnFief) || Settings.On(K.RecruitRights);

        /// <summary>
        /// The price of one <paramref name="troop"/> for <paramref name="buyer"/> at a notable of
        /// <paramref name="settlement"/>, from <paramref name="basePrice"/> (the price of the models below the mod's).
        /// </summary>
        public static RecruitPrice Compute(CharacterObject troop, Hero buyer, int basePrice, Settlement settlement)
        {
            if (troop == null || troop.IsHero || buyer == null || settlement == null) return RecruitPrice.Unchanged(basePrice);
            if (!(settlement.IsTown || settlement.IsCastle || settlement.IsVillage)) return RecruitPrice.Unchanged(basePrice);
            var ownerClan = settlement.OwnerClan;
            var owner = ownerClan?.Leader;
            var ownFief = ownerClan != null && buyer.Clan == ownerClan;
            var isPlayer = PlayerHeroes.IsHumanPlayer(buyer);
            var rightsApply = !ownFief && RightsService.Applies(isPlayer);
            var facts = new RecruitPriceFacts
            {
                OwnFief = ownFief,
                TenantLevyPolicy = ownFief && HasTenantLevyPolicy(ownerClan),
                RightsApply = rightsApply,
                HasOwner = owner != null && owner.IsAlive && owner != buyer,
                Rights = rightsApply ? RightsService.Decide(buyer, settlement, isPlayer) : RightsDecision.Free()
            };
            return RecruitPricing.Compose(basePrice, facts, CurrentRules());
        }

        /// <summary>
        /// The clan's kingdom has one of the game's laws about lords raising troops from their tenants: Serfdom or Noble
        /// Retinues (the mod adds no laws of its own; these stand in for the "policies / laws" of spec 1.6).
        /// </summary>
        public static bool HasTenantLevyPolicy(Clan clan)
        {
            var policies = clan?.Kingdom?.ActivePolicies;
            if (policies == null) return false;
            return policies.Contains(DefaultPolicies.Serfdom) || policies.Contains(DefaultPolicies.NobleRetinues);
        }
    }

    /// <summary>
    /// Where a recruitment price is being asked, for the own-fief price, the premium and the rights fee.
    /// <list type="bullet">
    /// <item><see cref="Current"/>: the settlement an AI party recruits volunteers in, set around
    ///   RecruitmentCampaignBehavior.RecruitVolunteersFromNotable (the party's CurrentSettlement may not be set yet
    ///   when it recruits on arrival).</item>
    /// <item><see cref="Suppressed"/>: vanilla also uses the recruitment price as a yardstick (upgrade costs, ransom
    ///   values, garrison auto-recruitment); no own-fief price, premium or fee belongs in those.</item>
    /// </list>
    /// </summary>
    internal static class RecruitContext
    {
        [ThreadStatic] private static Settlement _settlement;
        [ThreadStatic] private static int _suppressDepth;

        public static Settlement Current => _settlement;

        public static bool Suppressed => _suppressDepth > 0;

        public static void Enter(Settlement settlement) => _settlement = settlement;

        public static void Exit() => _settlement = null;

        public static void Suppress() => _suppressDepth++;

        public static void Unsuppress()
        {
            if (_suppressDepth > 0) _suppressDepth--;
        }
    }
}
