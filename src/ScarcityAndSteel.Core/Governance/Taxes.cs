using System;
using System.Globalization;

namespace ScarcityAndSteel.Core.Governance
{
    /// <summary>Fief tax rates: percent of the game's own tax, in steps.</summary>
    public static class TaxRates
    {
        /// <summary>The nearest allowed rate: a multiple of <paramref name="step"/> within [0, max].</summary>
        public static int Normalize(double value, int max, int step)
        {
            if (step < 1) step = 1;
            if (max < 0) max = 0;
            if (double.IsNaN(value) || double.IsInfinity(value)) value = 100;
            var stepped = Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
            if (stepped < 0) stepped = 0;
            if (stepped > max) stepped = max - max % step;
            return (int)stepped;
        }

        /// <summary>Reads a rate sent by a player ("120"); false when it isn't a number.</summary>
        public static bool TryParse(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            return double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                   && !double.IsNaN(value) && !double.IsInfinity(value);
        }

        public static double Multiplier(int percent) => Math.Max(0, percent) / 100.0;
    }

    public sealed class AiTaxParams
    {
        public double LowApproval = 35;
        public double HighApproval = 70;
        public int LowRate = 60;
        public int HighRate = 130;
        public int Normal = 100;
        public int Step = 10;
        public int Max = 200;
    }

    /// <summary>
    /// How AI lords set their fiefs' rates, one step a day on the authority: down toward the relief rate while approval
    /// is low or food short, up toward the high rate while approval is high and food plenty, otherwise back up to
    /// normal when below it (a raised rate is kept: no see-saw around the high mark).
    /// </summary>
    public static class AiTax
    {
        public static int Desired(int current, double approval, bool foodShort, AiTaxParams p)
        {
            if (foodShort || approval < p.LowApproval) return p.LowRate;
            if (approval > p.HighApproval) return p.HighRate;
            return current < p.Normal ? p.Normal : current;
        }

        public static int Next(int current, double approval, bool foodShort, AiTaxParams p)
        {
            if (p == null) throw new ArgumentNullException(nameof(p));
            var step = Math.Max(1, p.Step);
            var max = Math.Max(0, p.Max);
            var target = TaxRates.Normalize(Desired(current, approval, foodShort, p), max, step);
            var now = TaxRates.Normalize(current, max, step);
            if (now < target) return Math.Min(target, now + step);
            if (now > target) return Math.Max(target, now - step);
            return now;
        }
    }

    /// <summary>Village tax rates change hearth growth a little (never a shrinking village's decline).</summary>
    public static class HearthTax
    {
        /// <param name="highShare">Share of growth lost per 100 points above 100%.</param>
        /// <param name="lowShare">Share of growth gained at 0% (in proportion between 0% and 100%).</param>
        public static double Delta(int ratePercent, double growth, double highShare, double lowShare)
        {
            if (double.IsNaN(growth) || growth <= 0) return 0;
            var r = Math.Max(0, ratePercent) / 100.0;
            if (r > 1) return -growth * Math.Min(1, Math.Max(0, highShare) * (r - 1));
            if (r < 1) return growth * Math.Max(0, lowShare) * (1 - r);
            return 0;
        }
    }

    /// <summary>The ruler's tax on vassal clans.</summary>
    public static class NobleTax
    {
        /// <summary>What a vassal clan pays today: the rate's share of its positive daily income, rounded down.</summary>
        public static int Charge(int ratePercent, double dailyChange)
        {
            if (ratePercent <= 0 || double.IsNaN(dailyChange) || dailyChange <= 0) return 0;
            var due = Math.Floor(dailyChange * ratePercent / 100.0);
            if (due <= 0) return 0;
            return due >= int.MaxValue ? int.MaxValue : (int)due;
        }

        public static int Normalize(double value, int max)
        {
            if (max < 0) max = 0;
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0;
            var rounded = Math.Round(value, MidpointRounding.AwayFromZero);
            if (rounded < 0) return 0;
            return rounded > max ? max : (int)rounded;
        }
    }

    /// <summary>Days a town's approval stayed at or below the rebellion line (counted by the authority once a day).</summary>
    public static class RebellionClock
    {
        public const int MaxDays = 100000;

        public static int Next(int days, double approval, double rebellionLine)
            => !(approval > rebellionLine) ? Math.Min(MaxDays, Math.Max(0, days) + 1) : 0;

        public static bool Allows(int days, int requiredDays) => days >= Math.Max(0, requiredDays);

        public static int DaysLeft(int days, int requiredDays) => Math.Max(0, requiredDays - Math.Max(0, days));
    }
}
