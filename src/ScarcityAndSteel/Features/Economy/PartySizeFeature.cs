using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Economy
{
    /// <summary>
    /// Spec 8, party size by clan tier up to 3,250 (see <see cref="PartySizeCurve"/>). Decorates the clan-tier effect
    /// of PartySizeLimitModel, which vanilla adds to every lord party's limit (players and AI) through the model chain,
    /// so the party screen tooltip, AI recruiting limits and the assumed lord-party size all follow. Garrisons,
    /// caravans and villagers have their own limits and are unchanged; so are battle size and reinforcements.
    /// Vanilla values are kept while a new campaign is created, so starting armies stay vanilla-sized.
    /// Model: every machine, deterministic.
    /// </summary>
    public sealed class PartySizeFeature : Feature
    {
        internal const string FeatureId = "party.size";

        public override string Id => FeatureId;
        public override string ToggleKey => K.PartySize;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsPartySizeModel());
            starter.AddModel(new SnsAiGarrisonTakeModel());
        }

        public override string Describe()
        {
            var maxTier = SnsPartySizeModel.MaxClanTier();
            var top = Settings.Int(K.PartySizeTopTier);
            var sizes = new List<string>();
            for (var tier = 0; tier <= maxTier; tier++) sizes.Add(PartySizeCurve.LeaderBaseSize(tier, maxTier, top).ToString());
            return "leader base size by tier: " + string.Join(", ", sizes) + "; AI lords judge strength by vanilla size: "
                   + (Settings.On(K.PartySizeAiVanillaJudgement) ? "on" : "off");
        }
    }

    public sealed class SnsPartySizeModel : PartySizeLimitModel
    {
        /// <summary>The model added for the running campaign (each campaign start adds a new one).</summary>
        private static SnsPartySizeModel _active;

        /// <summary>Set while <see cref="LimitOf"/> asks the models for the limit without this mod's clan tiers.</summary>
        [ThreadStatic] private static bool _leftOut;

        public SnsPartySizeModel()
        {
            _active = this;
        }

        /// <summary>
        /// How much the mod's clan-tier curve adds to <paramref name="hero"/>'s party limit over the model below it
        /// (vanilla): the effective model chain's tier effect minus the base model's. 0 when the feature is off, the
        /// campaign is still being created, or the hero has no clan.
        /// </summary>
        internal static int ExtraOverVanilla(Hero hero)
        {
            var model = _active;
            if (model == null || !Applies(hero)) return 0;
            var effective = Campaign.Current?.Models?.PartySizeLimitModel;
            var withMod = effective != null ? effective.GetClanTierPartySizeEffectForHero(hero) : Effect(hero, hero.Clan.Tier);
            return withMod - model.BaseModel.GetClanTierPartySizeEffectForHero(hero);
        }

        /// <summary>The party's limit by the whole chain of models, with or without this mod's clan tiers, lines and all.</summary>
        internal static int LimitOf(MobileParty party, bool withMod)
        {
            var model = Campaign.Current?.Models?.PartySizeLimitModel;
            if (model == null || party?.Party == null) return 0;
            _leftOut = !withMod;
            try
            {
                return (int)model.GetPartyMemberSizeLimit(party.Party, party.IsCurrentlyAtSea, true).ResultNumber;
            }
            finally
            {
                _leftOut = false;
            }
        }

        /// <summary>The party's limit as the game works it out now; <see cref="PartyBase.PartySizeLimit"/> may be an older one.</summary>
        internal static int RealLimitOf(MobileParty party)
        {
            var model = Campaign.Current?.Models?.PartySizeLimitModel;
            return model == null || party?.Party == null ? 0 : (int)model.GetPartyMemberSizeLimit(party.Party, party.IsCurrentlyAtSea, false).ResultNumber;
        }

        public override int MinimumNumberOfVillagersAtVillagerParty => BaseModel.MinimumNumberOfVillagersAtVillagerParty;

        public override ExplainedNumber GetPartyMemberSizeLimit(PartyBase party, bool isCurrentlyAtSea, bool includeDescriptions = false)
            => BaseModel.GetPartyMemberSizeLimit(party, isCurrentlyAtSea, includeDescriptions);

        public override ExplainedNumber GetPartyPrisonerSizeLimit(PartyBase party, bool includeDescriptions = false)
            => BaseModel.GetPartyPrisonerSizeLimit(party, includeDescriptions);

        public override ExplainedNumber CalculateGarrisonPartySizeLimit(Settlement settlement, bool includeDescriptions = false)
            => BaseModel.CalculateGarrisonPartySizeLimit(settlement, includeDescriptions);

        public override int GetAssumedPartySizeForLordParty(Hero leaderHero, IFaction partyMapFaction, Clan actualClan)
            => BaseModel.GetAssumedPartySizeForLordParty(leaderHero, partyMapFaction, actualClan);

        public override int GetIdealVillagerPartySize(Village village) => BaseModel.GetIdealVillagerPartySize(village);

        public override TroopRoster FindAppropriateInitialRosterForMobileParty(MobileParty party, PartyTemplateObject partyTemplate)
            => BaseModel.FindAppropriateInitialRosterForMobileParty(party, partyTemplate);

        public override List<Ship> FindAppropriateInitialShipsForMobileParty(MobileParty party, PartyTemplateObject partyTemplate)
            => BaseModel.FindAppropriateInitialShipsForMobileParty(party, partyTemplate);

        public override int GetClanTierPartySizeEffectForHero(Hero hero)
        {
            var vanilla = BaseModel.GetClanTierPartySizeEffectForHero(hero);
            try
            {
                if (Applies(hero)) return Effect(hero, hero.Clan.Tier);
            }
            catch (Exception ex)
            {
                Log.Error(PartySizeFeature.FeatureId, ex, "GetClanTierPartySizeEffectForHero");
            }
            return vanilla;
        }

        public override int GetNextClanTierPartySizeEffectChangeForHero(Hero hero)
        {
            var vanilla = BaseModel.GetNextClanTierPartySizeEffectChangeForHero(hero);
            try
            {
                if (Applies(hero)) return Effect(hero, hero.Clan.Tier + 1) - Effect(hero, hero.Clan.Tier);
            }
            catch (Exception ex)
            {
                Log.Error(PartySizeFeature.FeatureId, ex, "GetNextClanTierPartySizeEffectChangeForHero");
            }
            return vanilla;
        }

        internal static int MaxClanTier()
        {
            var model = Campaign.Current?.Models?.ClanTierModel;
            return model != null ? model.MaxClanTier : 6;
        }

        /// <summary>
        /// Not while a campaign is created, and in Middle-earth not for AI lords during its first two days
        /// (<see cref="CampaignState.Opening"/>): TAOM gives its orc lords far more men than they may lead and cuts every
        /// party down to its limit within a day. With this mod's limit the orcs alone would keep them all (DECISIONS ME6).
        /// </summary>
        private static bool Applies(Hero hero)
            => !_leftOut && hero?.Clan != null && Settings.On(K.PartySize) && CampaignState.Started &&
               (!CampaignState.Opening || PlayerHeroes.IsPlayersClan(hero.Clan));

        /// <summary>
        /// A clan leader's effect for the clan leader and for every human player's hero: a co-op player who joined the other
        /// player's clan (Coop's "join clan") keeps commanding a party of a leader's size, not a member's share (DECISIONS
        /// CO20). The same on every machine: Coop's player registry, or the main hero in single-player.
        /// </summary>
        private static int Effect(Hero hero, int tier)
            => PartySizeCurve.TierEffect(tier, MaxClanTier(), Settings.Int(K.PartySizeTopTier),
                hero.Clan.Leader == hero || Recruitment.PlayerHeroes.IsHumanPlayer(hero), Settings.Double(K.PartySizeMemberShare));
    }
}
