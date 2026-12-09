using System;
using ScarcityAndSteel.Core.Culture;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>"The penalty fades day by day" (spec section 9): the settlement loyalty model, decorated.</summary>
    public sealed class CultureLoyaltyFeature : Feature
    {
        public override string Id => "culture.loyalty";

        public override string ToggleKey => K.CultureLoyalty;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsSettlementLoyaltyModel());
        }
    }

    /// <summary>
    /// Replaces the game's owner-culture loyalty penalty (full penalty whenever the owner clan's birth culture differs
    /// from the settlement's culture) with one that follows the realm: the full penalty times the part of the
    /// settlement not yet of the realm's culture. A fresh conquest pays the full penalty; it falls a little each day
    /// as the realm's share grows and does not jump when the leading culture flips. Everything else is delegated.
    /// Deterministic (reads only synchronised state and the replayed mixture), so it gives the same on every machine.
    /// </summary>
    internal sealed class SnsSettlementLoyaltyModel : SettlementLoyaltyModel
    {
        // Same text (and id) as the game's own line, so both add up into one "Owner Culture" line in the tooltip.
        private static readonly TextObject CultureText = new TextObject("{=YjoXyFDX}Owner Culture");

        public override int SettlementLoyaltyChangeDueToSecurityThreshold => BaseModel.SettlementLoyaltyChangeDueToSecurityThreshold;
        public override int MaximumLoyaltyInSettlement => BaseModel.MaximumLoyaltyInSettlement;
        public override int LoyaltyDriftMedium => BaseModel.LoyaltyDriftMedium;
        public override float HighLoyaltyProsperityEffect => BaseModel.HighLoyaltyProsperityEffect;
        public override int LowLoyaltyProsperityEffect => BaseModel.LowLoyaltyProsperityEffect;
        public override int MilitiaBoostPercentage => BaseModel.MilitiaBoostPercentage;
        public override float HighSecurityLoyaltyEffect => BaseModel.HighSecurityLoyaltyEffect;
        public override float LowSecurityLoyaltyEffect => BaseModel.LowSecurityLoyaltyEffect;
        public override float SettlementOwnerDifferentCultureLoyaltyEffect => BaseModel.SettlementOwnerDifferentCultureLoyaltyEffect;
        public override int ThresholdForTaxBoost => BaseModel.ThresholdForTaxBoost;
        public override int RebellionStartLoyaltyThreshold => BaseModel.RebellionStartLoyaltyThreshold;
        public override int ThresholdForTaxCorruption => BaseModel.ThresholdForTaxCorruption;
        public override int ThresholdForHigherTaxCorruption => BaseModel.ThresholdForHigherTaxCorruption;
        public override int ThresholdForProsperityBoost => BaseModel.ThresholdForProsperityBoost;
        public override int ThresholdForProsperityPenalty => BaseModel.ThresholdForProsperityPenalty;
        public override int AdditionalStarvationPenaltyStartDay => BaseModel.AdditionalStarvationPenaltyStartDay;
        public override int AdditionalStarvationLoyaltyEffect => BaseModel.AdditionalStarvationLoyaltyEffect;
        public override int RebelliousStateStartLoyaltyThreshold => BaseModel.RebelliousStateStartLoyaltyThreshold;
        public override int LoyaltyBoostAfterRebellionStartValue => BaseModel.LoyaltyBoostAfterRebellionStartValue;
        public override float ThresholdForNotableRelationBonus => BaseModel.ThresholdForNotableRelationBonus;
        public override int DailyNotableRelationBonus => BaseModel.DailyNotableRelationBonus;

        public override ExplainedNumber CalculateLoyaltyChange(Town town, bool includeDescriptions = false)
        {
            var result = BaseModel.CalculateLoyaltyChange(town, includeDescriptions);
            // Approval (Features/Governance) folds the culture effect into its target as "Foreign rule".
            if (Settings.On(K.GovApproval)) return result;
            if (!Settings.On(K.CultureLoyalty) || !Settings.On(K.CultureMixture)) return result;
            try
            {
                var delta = CultureDelta(town);
                if (delta != 0f) result.Add(delta, CultureText);
            }
            catch (Exception ex)
            {
                Log.Error("culture.loyalty", ex, "CalculateLoyaltyChange");
            }

            return result;
        }

        public override void CalculateGoldGainDueToHighLoyalty(Town town, ref ExplainedNumber explainedNumber)
            => BaseModel.CalculateGoldGainDueToHighLoyalty(town, ref explainedNumber);

        public override void CalculateGoldCutDueToLowLoyalty(Town town, ref ExplainedNumber explainedNumber)
            => BaseModel.CalculateGoldCutDueToLowLoyalty(town, ref explainedNumber);

        /// <summary>Our culture effect minus the one the game already added.</summary>
        private float CultureDelta(Town town)
        {
            var settlement = town?.Settlement;
            var owner = settlement?.OwnerClan;
            if (settlement == null || owner == null) return 0f;
            var entry = CultureMixtureBehavior.Instance?.EntryOf(settlement);
            var realm = CultureCommon.MainCultureId(settlement.MapFaction?.Culture);
            if (entry == null || realm == null) return 0f;

            var full = BaseModel.SettlementOwnerDifferentCultureLoyaltyEffect;
            var vanilla = owner.Culture != settlement.Culture ? full : 0f;
            var ours = CultureLoyalty.Penalty(full, entry.Share(realm), Settings.Double(K.CultureLoyaltyPenaltyMult));
            return (float)(ours - vanilla);
        }
    }
}
