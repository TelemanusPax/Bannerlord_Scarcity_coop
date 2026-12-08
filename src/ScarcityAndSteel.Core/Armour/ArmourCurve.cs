using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Armour
{
    /// <summary>
    /// The "expensive armour" curve (spec section 4). Maps a vanilla armour value (head, body, arm or leg) to the new
    /// value along a monotone cubic (PCHIP, Fritsch-Carlson/Butland derivatives) through the spec's body-armour
    /// anchors:
    ///
    ///   Commoner Shirt 3 -> 3, Patched Gambeson 14 -> 17, Cured Studded Leather 18 -> 22, Mail Shirt 25 -> 35,
    ///   Mirrored Brigandine 36 -> 56, Heavy Scale over Mail Hauberk 57 -> 87.
    ///
    /// Values at or below the clothing anchor (3) are unchanged; between the anchors the curve is smooth and never
    /// overshoots; above the last anchor it continues in a straight line with the slope of the last anchor segment.
    /// With the default anchors the slope is at least 1 everywhere, so the bonus (new - vanilla) never shrinks as armour
    /// gets better ("the gap grows toward the top tiers").
    ///
    /// Pure arithmetic (+ - * /), no Math.Pow/Exp: identical results on every machine.
    /// </summary>
    public sealed class ArmourCurve
    {
        /// <summary>Clothing anchor: Commoner Shirt 3 -> 3. Everything at or below it is left alone.</summary>
        public const double ClothingAnchor = 3;

        private static readonly double[] VanillaAnchorValues = { 14, 18, 25, 36, 57 };
        private static readonly double[] DefaultTargetValues = { 17, 22, 35, 56, 87 };

        private readonly double[] _x;
        private readonly double[] _y;
        private readonly double[] _d;
        private readonly double _slopeAbove;

        /// <summary>
        /// Builds the curve. <paramref name="targets"/> are the new values for vanilla 14, 18, 25, 36 and 57 (in that
        /// order). Invalid entries fall back to the spec defaults; values are made non-decreasing and never below the
        /// clothing anchor, so a bad configuration can flatten the curve but never make it go backwards.
        /// </summary>
        public ArmourCurve(IReadOnlyList<double> targets)
        {
            var n = VanillaAnchorValues.Length + 1;
            _x = new double[n];
            _y = new double[n];
            _x[0] = ClothingAnchor;
            _y[0] = ClothingAnchor;
            for (var i = 1; i < n; i++)
            {
                _x[i] = VanillaAnchorValues[i - 1];
                var t = targets != null && targets.Count >= i ? targets[i - 1] : DefaultTargetValues[i - 1];
                if (double.IsNaN(t) || double.IsInfinity(t)) t = DefaultTargetValues[i - 1];
                _y[i] = t < _y[i - 1] ? _y[i - 1] : t;
            }

            var secants = new double[n - 1];
            for (var i = 0; i < n - 1; i++) secants[i] = (_y[i + 1] - _y[i]) / (_x[i + 1] - _x[i]);

            _d = new double[n];
            // Left end: continue the identity below the clothing anchor (slope 1) when that keeps the first segment
            // monotone (Fritsch-Carlson: derivative at most 3x the secant).
            _d[0] = secants[0] <= 0 ? 0 : Math.Min(1, 3 * secants[0]);
            for (var k = 1; k < n - 1; k++)
            {
                var a = secants[k - 1];
                var b = secants[k];
                if (a <= 0 || b <= 0)
                {
                    _d[k] = 0;
                    continue;
                }

                var hPrev = _x[k] - _x[k - 1];
                var hNext = _x[k + 1] - _x[k];
                var w1 = 2 * hNext + hPrev;
                var w2 = hNext + 2 * hPrev;
                _d[k] = (w1 + w2) / (w1 / a + w2 / b);
            }

            // Right end: the last secant, which is also the slope used beyond the last anchor (C1 continuation).
            _slopeAbove = secants[n - 2] < 0 ? 0 : secants[n - 2];
            _d[n - 1] = _slopeAbove;
        }

        /// <summary>The curve through the spec's anchors.</summary>
        public static ArmourCurve Default { get; } = new ArmourCurve(DefaultTargetValues);

        /// <summary>The vanilla values the five adjustable anchors sit at (14, 18, 25, 36, 57).</summary>
        public static IReadOnlyList<double> VanillaAnchors => VanillaAnchorValues;

        /// <summary>The spec's new values for those anchors (17, 22, 35, 56, 87).</summary>
        public static IReadOnlyList<double> DefaultTargets => DefaultTargetValues;

        /// <summary>Slope of the straight continuation above the last anchor.</summary>
        public double SlopeAboveLastAnchor => _slopeAbove;

        /// <summary>The curve itself (strength 1).</summary>
        public double Evaluate(double vanilla)
        {
            if (double.IsNaN(vanilla)) return 0;
            if (vanilla <= ClothingAnchor) return vanilla < 0 ? 0 : vanilla;
            var last = _x.Length - 1;
            if (vanilla >= _x[last]) return _y[last] + _slopeAbove * (vanilla - _x[last]);

            var k = 0;
            while (k < last - 1 && vanilla > _x[k + 1]) k++;
            var h = _x[k + 1] - _x[k];
            var t = (vanilla - _x[k]) / h;
            var t2 = t * t;
            var t3 = t2 * t;
            var h00 = 2 * t3 - 3 * t2 + 1;
            var h10 = t3 - 2 * t2 + t;
            var h01 = -2 * t3 + 3 * t2;
            var h11 = t3 - t2;
            return h00 * _y[k] + h10 * h * _d[k] + h01 * _y[k + 1] + h11 * h * _d[k + 1];
        }

        /// <summary>
        /// Vanilla value blended toward the curve: strength 0 = vanilla, 1 = the curve, above 1 exaggerates the bonus.
        /// Never negative.
        /// </summary>
        public double Apply(double vanilla, double strength)
        {
            if (double.IsNaN(strength) || strength < 0) strength = 0;
            var v = vanilla + strength * (Evaluate(vanilla) - vanilla);
            return v < 0 ? 0 : v;
        }

        /// <summary><see cref="Apply"/> rounded half away from zero, for the game's integer armour values.</summary>
        public int ApplyRounded(int vanilla, double strength)
        {
            if (vanilla <= ClothingAnchor) return vanilla;
            var v = Math.Round(Apply(vanilla, strength), MidpointRounding.AwayFromZero);
            if (v > int.MaxValue) return int.MaxValue;
            return (int)v;
        }
    }
}
