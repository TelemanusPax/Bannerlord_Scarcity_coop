using System;
using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>
    /// Step sizes for the -/+ buttons: about 1/100 of the setting's range, rounded down to 1, 2 or 5 times a power
    /// of ten (whole numbers for Int settings). Results are rounded to the step's precision so floats stay clean
    /// (0.35, not 0.35000000000000003).
    /// </summary>
    internal static class SettingStep
    {
        public static double For(SettingDef def)
        {
            var range = def.Max - def.Min;
            if (range <= 0) return def.Kind == SettingKind.Float ? 0.01 : 1;
            var step = Nice(range / 100.0);
            if (def.Kind == SettingKind.Int) step = Math.Max(1, Math.Round(step));
            return step;
        }

        /// <summary>The Ctrl step: a tenth of the normal step (at least 1 for whole numbers).</summary>
        public static double Fine(SettingDef def, double step)
        {
            var fine = Nice(step / 10.0);
            return def.Kind == SettingKind.Int ? Math.Max(1, Math.Round(fine)) : Math.Max(fine, 0.001);
        }

        public static double Apply(SettingDef def, double current, double delta)
        {
            var precision = Math.Abs(delta);
            var value = current + delta;
            if (precision > 0) value = Math.Round(value, DecimalsOf(precision), MidpointRounding.AwayFromZero);
            return def.Normalize(value);
        }

        private static double Nice(double raw)
        {
            if (raw <= 0 || double.IsNaN(raw) || double.IsInfinity(raw)) return 1;
            var exponent = Math.Floor(Math.Log10(raw));
            var magnitude = Math.Pow(10, exponent);
            var fraction = raw / magnitude;
            double nice = fraction >= 5 ? 5 : fraction >= 2 ? 2 : 1;
            return nice * magnitude;
        }

        private static int DecimalsOf(double step)
        {
            var decimals = 0;
            while (decimals < 6 && Math.Abs(step * Math.Pow(10, decimals) - Math.Round(step * Math.Pow(10, decimals))) > 1e-9) decimals++;
            return decimals;
        }
    }
}
