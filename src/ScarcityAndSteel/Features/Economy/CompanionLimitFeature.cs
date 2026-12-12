using System;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Economy
{
    /// <summary>
    /// More companions for the players' clans (1.5.0, DECISIONS RE41): decorates ClanTierModel.GetCompanionLimit, the only
    /// source of Clan.CompanionLimit, which the hiring dialogs and the clan screen read. A human player's clan (the main
    /// hero's in single-player, either player's in co-op, Coop's "join clan" included) gets the vanilla limit times the
    /// setting; AI clans keep vanilla. Model: every machine, deterministic.
    /// </summary>
    public sealed class CompanionLimitFeature : Feature
    {
        internal const string FeatureId = "party.companions";

        public override string Id => FeatureId;

        public override string ToggleKey => K.PartyCompanions;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter) => starter.AddModel(new SnsClanTierModel());

        public override string Describe()
        {
            var clan = Clan.PlayerClan;
            var limit = clan != null ? " (your clan: " + clan.CompanionLimit + " at tier " + clan.Tier + ")" : string.Empty;
            return "companion limit x" + Settings.Double(K.PartyCompanionsMult).ToString("0.##") + " for players' clans" + limit;
        }
    }

    public sealed class SnsClanTierModel : ClanTierModel
    {
        public override int GetCompanionLimit(Clan clan)
        {
            var vanilla = BaseModel.GetCompanionLimit(clan);
            try
            {
                if (clan == null || !Settings.On(K.PartyCompanions)) return vanilla;
                if (!Recruitment.PlayerHeroes.IsHumanPlayer(clan.Leader)) return vanilla;
                return CompanionLimit.Scaled(vanilla, Settings.Double(K.PartyCompanionsMult));
            }
            catch (Exception ex)
            {
                Log.Error(CompanionLimitFeature.FeatureId, ex, "GetCompanionLimit");
                return vanilla;
            }
        }

        public override int MinClanTier => BaseModel.MinClanTier;
        public override int MaxClanTier => BaseModel.MaxClanTier;
        public override int MercenaryEligibleTier => BaseModel.MercenaryEligibleTier;
        public override int VassalEligibleTier => BaseModel.VassalEligibleTier;
        public override int BannerEligibleTier => BaseModel.BannerEligibleTier;
        public override int RebelClanStartingTier => BaseModel.RebelClanStartingTier;
        public override int CompanionToLordClanStartingTier => BaseModel.CompanionToLordClanStartingTier;
        public override int CalculateInitialRenown(Clan clan) => BaseModel.CalculateInitialRenown(clan);
        public override int CalculateInitialInfluence(Clan clan) => BaseModel.CalculateInitialInfluence(clan);
        public override int CalculateTier(Clan clan) => BaseModel.CalculateTier(clan);

        public override (ExplainedNumber, bool) HasUpcomingTier(Clan clan, out TextObject extraExplanation, bool includeDescriptions = false)
            => BaseModel.HasUpcomingTier(clan, out extraExplanation, includeDescriptions);

        public override int GetRequiredRenownForTier(int tier) => BaseModel.GetRequiredRenownForTier(tier);
        public override int GetPartyLimitForTier(Clan clan, int clanTierToCheck) => BaseModel.GetPartyLimitForTier(clan, clanTierToCheck);
    }
}
