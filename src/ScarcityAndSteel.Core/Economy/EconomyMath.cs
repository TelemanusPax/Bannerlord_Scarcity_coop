using System;

namespace ScarcityAndSteel.Core.Economy
{
    /// <summary>Multiplier maths for wages, upgrade costs, ransom and workshop income (spec 2 and 8).</summary>
    public static class EconomyMath
    {
        /// <summary>
        /// Bannerlord's ExplainedNumber computes <c>Result = Base + Base * SumOfFactors</c> and <c>Add(x)</c> adds to
        /// Base. Adding <c>Base * (mult - 1)</c> therefore multiplies the result by exactly <paramref name="mult"/>
        /// whatever factors are already present (an AddFactor would only add to the other percentages).
        /// </summary>
        public static float ScaleAddend(float baseNumber, float mult) => baseNumber * (mult - 1f);

        /// <summary>The result an ExplainedNumber gives (without limits): base * (1 + sum of factors).</summary>
        public static float ExplainedResult(float baseNumber, float sumOfFactors) => baseNumber + baseNumber * sumOfFactors;

        /// <summary>An integer value multiplied and rounded, saturating at the int range.</summary>
        public static int ScaleInt(int value, double mult)
        {
            var scaled = Math.Round(value * mult, MidpointRounding.AwayFromZero);
            if (scaled >= int.MaxValue) return int.MaxValue;
            if (scaled <= int.MinValue) return int.MinValue;
            return (int)scaled;
        }

        /// <summary>
        /// Extra income paid to a workshop's owner. Vanilla pays <c>max(0, capital - initial capital) /
        /// RevenueSmoothenFraction</c> a day and withdraws the same amount from the workshop. The mod keeps the withdrawal
        /// vanilla (so workshops don't go bankrupt) and pays the owner <c>(mult - 1)</c> times that amount on top.
        /// </summary>
        public static int WorkshopBonus(int vanillaIncome, double mult)
            => vanillaIncome <= 0 ? 0 : ScaleInt(vanillaIncome, mult - 1.0);
    }

    /// <summary>
    /// Prisoner escape (spec 2). Vanilla rolls a captured hero's escape once a day with chance p, so the expected time
    /// in captivity is 1 / p days. Letting the vanilla roll happen only with probability 1 / mult gives a daily chance
    /// of p / mult and multiplies the expected time by exactly <c>mult</c>.
    /// </summary>
    public static class EscapeMath
    {
        public static double PassProbability(double timeMult) => timeMult <= 1 ? 1.0 : 1.0 / timeMult;

        public static double ScaledDailyChance(double vanillaChance, double timeMult)
            => Math.Max(0, vanillaChance) * PassProbability(timeMult);

        public static double ExpectedDays(double dailyChance) => dailyChance > 0 ? 1.0 / Math.Min(1.0, dailyChance) : double.PositiveInfinity;

        /// <summary>Vanilla base daily chance from PrisonerReleaseCampaignBehavior.DailyHeroTick (v1.5.7 IL).</summary>
        public const double VanillaBaseDailyChance = 0.04;
    }
}
