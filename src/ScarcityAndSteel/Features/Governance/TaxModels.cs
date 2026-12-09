using System;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>Exact adjustments of an ExplainedNumber (Result = Base + Base * SumOfFactors; Add adds to Base).</summary>
    internal static class GovNumbers
    {
        /// <summary>Adds <paramref name="amount"/> to the result itself (not to the base, which factors would scale).</summary>
        public static void AddToResult(ref ExplainedNumber number, float amount, TextObject description)
        {
            if (amount == 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            var factor = 1f + number.SumOfFactors;
            number.Add(factor > 0.0001f ? amount / factor : amount, description);
        }

        /// <summary>"Tax rate 120%" (a tooltip line).</summary>
        public static TextObject RateText(int rate)
        {
            var text = new TextObject("{=sns_gov_tax_rate_line}Tax rate {RATE}");
            text.SetTextVariable("RATE", Gov.Percent(rate));
            return text;
        }
    }

    /// <summary>
    /// Fief tax rates. A town's or castle's daily tax (CalculateTownTax: what its owner and the ruler's share collect)
    /// is scaled by the fief's rate; a village's tax ratio (the share of sales to it, and of its villagers' income,
    /// that its owner collects: GetVillageTaxRatio, which the game's CalculateVillageTaxFromIncome also reads through
    /// the current model) is scaled by the village's rate. Market tariffs of towns (GetTownTaxRatio) are unchanged.
    /// Runs on every machine (rates are saved and answered by "gov.state"); gold moves only on the authority.
    /// </summary>
    internal sealed class SnsSettlementTaxModel : SettlementTaxModel
    {
        private static bool _errorLogged;

        public override float SettlementCommissionRateTown => BaseModel.SettlementCommissionRateTown;
        public override float SettlementCommissionRateVillage => BaseModel.SettlementCommissionRateVillage;
        public override int SettlementCommissionDecreaseSecurityThreshold => BaseModel.SettlementCommissionDecreaseSecurityThreshold;
        public override int MaximumDecreaseBasedOnSecuritySecurity => BaseModel.MaximumDecreaseBasedOnSecuritySecurity;

        public override float GetTownTaxRatio(Town town) => BaseModel.GetTownTaxRatio(town);

        public override float GetVillageTaxRatio(Village village)
        {
            var ratio = BaseModel.GetVillageTaxRatio(village);
            try
            {
                if (!Settings.On(K.GovTax) || village?.Settlement == null) return ratio;
                var rate = Gov.TaxRate(village.Settlement);
                return rate == 100 ? ratio : ratio * (float)TaxRates.Multiplier(rate);
            }
            catch (Exception ex)
            {
                LogOnce(ex, "village tax ratio");
                return ratio;
            }
        }

        public override float GetTownCommissionChangeBasedOnSecurity(Town town, float commission)
            => BaseModel.GetTownCommissionChangeBasedOnSecurity(town, commission);

        public override ExplainedNumber CalculateTownTax(Town town, bool includeDescriptions = false)
        {
            var result = BaseModel.CalculateTownTax(town, includeDescriptions);
            try
            {
                if (!Settings.On(K.GovTax) || town?.Settlement == null) return result;
                var rate = Gov.TaxRate(town.Settlement);
                if (rate == 100) return result;
                var extra = result.ResultNumber * ((float)TaxRates.Multiplier(rate) - 1f);
                GovNumbers.AddToResult(ref result, extra, includeDescriptions ? GovNumbers.RateText(rate) : null);
            }
            catch (Exception ex)
            {
                LogOnce(ex, "town tax");
            }

            return result;
        }

        public override int CalculateVillageTaxFromIncome(Village village, int marketIncome)
            => BaseModel.CalculateVillageTaxFromIncome(village, marketIncome);

        private static void LogOnce(Exception ex, string where)
        {
            if (_errorLogged) return;
            _errorLogged = true;
            Log.Error(TaxFeature.FeatureId, ex, where);
        }
    }

    /// <summary>
    /// Village tax rates change hearth growth a little: above 100% a growing village grows slower, below 100% a little
    /// faster (Core <see cref="HearthTax"/>); a shrinking village is left alone. Every machine.
    /// </summary>
    internal sealed class SnsHearthProsperityModel : SettlementProsperityModel
    {
        private static bool _errorLogged;

        public override ExplainedNumber CalculateProsperityChange(Town fortification, bool includeDescriptions = false)
            => BaseModel.CalculateProsperityChange(fortification, includeDescriptions);

        public override ExplainedNumber CalculateHearthChange(Village village, bool includeDescriptions = false)
        {
            var result = BaseModel.CalculateHearthChange(village, includeDescriptions);
            try
            {
                if (!Settings.On(K.GovTax) || village?.Settlement == null) return result;
                var rate = Gov.TaxRate(village.Settlement);
                if (rate == 100) return result;
                var delta = HearthTax.Delta(rate, result.ResultNumber, Settings.Double(K.GovTaxHearthHigh), Settings.Double(K.GovTaxHearthLow));
                if (Math.Abs(delta) < 1e-6) return result;
                GovNumbers.AddToResult(ref result, (float)delta, includeDescriptions ? GovNumbers.RateText(rate) : null);
            }
            catch (Exception ex)
            {
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Log.Error(TaxFeature.FeatureId, ex, "hearth change");
                }
            }

            return result;
        }
    }
}
