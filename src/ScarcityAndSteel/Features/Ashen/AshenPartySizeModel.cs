using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// The Host's lords may lead what they landed with: without it the game sends home every day part of the men over the
    /// usual limit, and the Host would melt away on its own.
    /// </summary>
    internal sealed class AshenPartySizeModel : PartySizeLimitModel
    {
        private static readonly TextObject Reason = new TextObject("{=!}The Ashen Host");

        public override ExplainedNumber GetPartyMemberSizeLimit(PartyBase party, bool isCurrentlyAtSea, bool includeDescriptions = false)
        {
            var limit = BaseModel.GetPartyMemberSizeLimit(party, isCurrentlyAtSea, includeDescriptions);
            try
            {
                if (party?.MobileParty == null || !party.MobileParty.IsLordParty || !AshenRealm.IsHost(party.MapFaction)) return limit;
                var state = AshenClient.Now;
                var lord = state?.LordOf(party.LeaderHero?.StringId);
                if (lord == null) return limit;
                var missing = state.Landed * AshenPlan.Share(lord.Rank, AshenRealm.Captains, AshenRealm.Seconds) * 1.25 - limit.ResultNumber;
                if (missing > 0) limit.Add((float)missing, Reason);
            }
            catch (Exception ex)
            {
                Log.Debug("[" + AshenFeature.FeatureId + "] party size: " + ex.Message);
            }

            return limit;
        }

        public override int MinimumNumberOfVillagersAtVillagerParty => BaseModel.MinimumNumberOfVillagersAtVillagerParty;

        public override ExplainedNumber GetPartyPrisonerSizeLimit(PartyBase party, bool includeDescriptions = false) => BaseModel.GetPartyPrisonerSizeLimit(party, includeDescriptions);

        public override ExplainedNumber CalculateGarrisonPartySizeLimit(Settlement settlement, bool includeDescriptions = false) => BaseModel.CalculateGarrisonPartySizeLimit(settlement, includeDescriptions);

        public override int GetClanTierPartySizeEffectForHero(Hero hero) => BaseModel.GetClanTierPartySizeEffectForHero(hero);

        public override int GetNextClanTierPartySizeEffectChangeForHero(Hero hero) => BaseModel.GetNextClanTierPartySizeEffectChangeForHero(hero);

        public override int GetAssumedPartySizeForLordParty(Hero leaderHero, IFaction partyMapFaction, Clan actualClan) => BaseModel.GetAssumedPartySizeForLordParty(leaderHero, partyMapFaction, actualClan);

        public override int GetIdealVillagerPartySize(Village village) => BaseModel.GetIdealVillagerPartySize(village);

        public override TroopRoster FindAppropriateInitialRosterForMobileParty(MobileParty party, PartyTemplateObject partyTemplate) => BaseModel.FindAppropriateInitialRosterForMobileParty(party, partyTemplate);

        public override List<Ship> FindAppropriateInitialShipsForMobileParty(MobileParty party, PartyTemplateObject partyTemplate) => BaseModel.FindAppropriateInitialShipsForMobileParty(party, partyTemplate);
    }
}
