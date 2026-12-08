using ScarcityAndSteel.Core.Economy;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Economy
{
    /// <summary>Exact adjustments of an ExplainedNumber (Result = Base + Base * SumOfFactors; Add() adds to Base).</summary>
    internal static class ExplainedNumbers
    {
        /// <summary>Multiplies the result by exactly <paramref name="mult"/>, keeping every vanilla line in the tooltip.</summary>
        public static void Scale(ref ExplainedNumber number, float mult, TextObject description)
        {
            if (mult == 1f) return;
            number.Add(EconomyMath.ScaleAddend(number.BaseNumber, mult), description);
        }

        /// <summary>Adds <paramref name="amount"/> to the result itself (not to the base, which factors would scale).</summary>
        public static void AddToResult(ref ExplainedNumber number, float amount, TextObject description)
        {
            if (amount == 0f) return;
            var factor = 1f + number.SumOfFactors;
            number.Add(factor > 0.0001f ? amount / factor : amount, description);
        }
    }
}
