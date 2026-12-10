using System;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// Refill window (playtest 1.1 and Imp: "at least a year up to a year and a half"): every empty volunteer slot
    /// refills no sooner than <c>min_days</c> and no later than <c>max_days</c> after it was emptied, on a uniformly
    /// random whole day of that window. The game's own modifiers of the daily volunteer chance still apply, relatively:
    /// the window is divided by the factor <c>k</c> they apply to an empty slot's chance (the Cantons policy, +20%:
    /// about 70 to 105 days; the "recruit shortage" campaign option, −90%: ×10).
    /// <para>Pure maths; <see cref="RefillSchedule"/> keeps the due days per notable.</para>
    /// </summary>
    public static class RefillWindow
    {
        public const int DefaultMinDays = 84;
        public const int DefaultMaxDays = 126;

        /// <summary>The modifier factor is kept within these bounds (a broken model can't stop or flood refills).</summary>
        public const double MinFactor = 0.05;
        public const double MaxFactor = 20;

        /// <summary>
        /// The factor the game's own modifiers apply to an empty slot's daily chance: the chance the game's model gives
        /// (<paramref name="baseChance"/>) divided by the plain vanilla chance of the same vanilla slot
        /// (<see cref="VolunteerRefill.VanillaSlotProbability"/>). 1 when either is 0 or not a number; otherwise kept
        /// within <see cref="MinFactor"/>..<see cref="MaxFactor"/>.
        /// </summary>
        public static double ModifierFactor(double baseChance, double plainChance)
        {
            if (!(baseChance > 0) || !(plainChance > 0) || double.IsInfinity(baseChance) || double.IsInfinity(plainChance))
                return 1.0;
            var k = baseChance / plainChance;
            if (double.IsNaN(k) || double.IsInfinity(k)) return 1.0;
            return k < MinFactor ? MinFactor : k > MaxFactor ? MaxFactor : k;
        }

        /// <summary>
        /// The window in whole days for the settings and the modifier factor: the settings' days (at least 1; a maximum
        /// below the minimum counts as the minimum) divided by <paramref name="factor"/> and rounded, never below 1 day.
        /// </summary>
        public static void Bounds(int minDays, int maxDays, double factor, out int lowDays, out int highDays)
        {
            var min = minDays < 1 ? 1 : minDays;
            var max = maxDays < min ? min : maxDays;
            var k = double.IsNaN(factor) || factor <= 0 ? 1.0 : factor < MinFactor ? MinFactor : factor > MaxFactor ? MaxFactor : factor;
            lowDays = RoundDays(min / k);
            highDays = RoundDays(max / k);
            if (highDays < lowDays) highDays = lowDays;
        }

        /// <summary>
        /// Days from today until a slot noticed empty today refills: a whole day in <paramref name="lowDays"/> ..
        /// <paramref name="highDays"/>, every day equally likely, from a uniform random number <paramref name="u"/> in
        /// [0, 1).
        /// </summary>
        public static int DrawDelay(int lowDays, int highDays, double u)
        {
            if (lowDays < 1) lowDays = 1;
            if (highDays < lowDays) highDays = lowDays;
            if (double.IsNaN(u) || u < 0) u = 0;
            var span = (long)highDays - lowDays + 1;
            var offset = (long)Math.Floor(u * span);
            if (offset >= span) offset = span - 1;
            return (int)(lowDays + offset);
        }

        /// <summary>The window's middle in days (for the fallback when the daily update can't be patched).</summary>
        public static double MiddleDays(int minDays, int maxDays)
        {
            var min = minDays < 1 ? 1 : minDays;
            var max = maxDays < min ? min : maxDays;
            return (min + max) / 2.0;
        }

        private static int RoundDays(double days)
        {
            if (double.IsNaN(days) || days < 1) return 1;
            if (days >= int.MaxValue / 2.0) return int.MaxValue / 2;
            return (int)Math.Round(days, MidpointRounding.AwayFromZero);
        }
    }
}
