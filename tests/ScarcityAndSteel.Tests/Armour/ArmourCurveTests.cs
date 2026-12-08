using System;
using ScarcityAndSteel.Core.Armour;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Armour
{
    public class ArmourCurveTests
    {
        [Theory]
        [InlineData(3, 3)] // Commoner Shirt
        [InlineData(14, 17)] // Patched Gambeson
        [InlineData(18, 22)] // Cured Studded Leather Armor
        [InlineData(25, 35)] // Mail Shirt
        [InlineData(36, 56)] // Mirrored Brigandine Armor
        [InlineData(57, 87)] // Heavy Scale Armor over Mail Hauberk
        public void Curve_hits_all_six_spec_anchors_within_one_point(int vanilla, int expected)
        {
            var curve = ArmourCurve.Default;
            Assert.InRange(curve.Evaluate(vanilla), expected - 1, expected + 1);
            Assert.InRange(curve.ApplyRounded(vanilla, 1), expected - 1, expected + 1);
        }

        [Fact]
        public void Curve_built_from_the_setting_defaults_equals_the_spec_curve()
        {
            var d = SettingsValues.Defaults();
            var curve = new ArmourCurve(new[]
            {
                d.Get(K.ArmourAnchor14), d.Get(K.ArmourAnchor18), d.Get(K.ArmourAnchor25), d.Get(K.ArmourAnchor36),
                d.Get(K.ArmourAnchor57)
            });
            for (var v = 0; v <= 120; v++) Assert.Equal(ArmourCurve.Default.Evaluate(v), curve.Evaluate(v), 9);
            Assert.Equal(1.0, d.Get(K.ArmourStrength), 9);
        }

        [Fact]
        public void Clothing_is_unchanged()
        {
            for (var v = 0; v <= 3; v++)
            {
                Assert.Equal(v, ArmourCurve.Default.ApplyRounded(v, 1));
                Assert.Equal(v, ArmourCurve.Default.ApplyRounded(v, 3));
            }
        }

        [Fact]
        public void Low_tier_armour_gains_only_a_little()
        {
            for (var v = 4; v <= 12; v++)
            {
                var gain = ArmourCurve.Default.ApplyRounded(v, 1) - v;
                Assert.InRange(gain, 0, 3);
            }
        }

        [Fact]
        public void Curve_is_monotone_and_the_gap_grows_toward_the_top()
        {
            var curve = ArmourCurve.Default;
            var previous = curve.Evaluate(0);
            var previousGap = 0d;
            for (var i = 1; i <= 600; i++)
            {
                var v = i * 0.25;
                var y = curve.Evaluate(v);
                Assert.True(y >= previous - 1e-9, "not monotone at " + v);
                var gap = y - v;
                Assert.True(gap >= previousGap - 1e-9, "gap shrinks at " + v);
                previous = y;
                previousGap = gap;
            }

            // The gap really does grow: clothing 0, gambeson +3, mail +10, brigandine +20, heavy scale +30.
            Assert.True(curve.Evaluate(57) - 57 > curve.Evaluate(36) - 36);
            Assert.True(curve.Evaluate(36) - 36 > curve.Evaluate(25) - 25);
            Assert.True(curve.Evaluate(25) - 25 > curve.Evaluate(14) - 14);
        }

        [Fact]
        public void Curve_rises_lightly_exponentially_in_relative_terms()
        {
            // The relative increase climbs from 0 % (clothing) toward ~50 % at the top tier.
            var c = ArmourCurve.Default;
            var r14 = c.Evaluate(14) / 14;
            var r25 = c.Evaluate(25) / 25;
            var r57 = c.Evaluate(57) / 57;
            Assert.True(r14 < r25 && r25 < r57);
            Assert.InRange(r57, 1.45, 1.6);
        }

        [Fact]
        public void Above_the_last_anchor_the_curve_continues_with_the_last_slope()
        {
            var c = ArmourCurve.Default;
            var slope = (87.0 - 56.0) / (57.0 - 36.0);
            Assert.Equal(slope, c.SlopeAboveLastAnchor, 9);
            Assert.Equal(87 + slope * 13, c.Evaluate(70), 9);
            Assert.Equal(87 + slope * 43, c.Evaluate(100), 9);
        }

        [Fact]
        public void Strength_zero_is_vanilla_and_strength_blends_linearly()
        {
            var c = ArmourCurve.Default;
            for (var v = 0; v <= 150; v++) Assert.Equal(v, c.ApplyRounded(v, 0));
            Assert.Equal(57 + 0.5 * 30, c.Apply(57, 0.5), 9);
            Assert.Equal(57 + 2 * 30, c.Apply(57, 2), 9);
            Assert.Equal(57, c.Apply(57, -1), 9); // negative strength is treated as 0
        }

        [Fact]
        public void Custom_anchors_are_hit_and_identity_anchors_give_vanilla()
        {
            var custom = new ArmourCurve(new double[] { 20, 30, 45, 70, 110 });
            Assert.Equal(20, custom.Evaluate(14), 9);
            Assert.Equal(110, custom.Evaluate(57), 9);

            var identity = new ArmourCurve(new double[] { 14, 18, 25, 36, 57 });
            for (var v = 0; v <= 100; v++) Assert.Equal(v, identity.ApplyRounded(v, 1));
        }

        [Fact]
        public void Bad_anchor_settings_cannot_make_armour_go_backwards()
        {
            var bad = new ArmourCurve(new[] { 40, 10, double.NaN, 5, 30 });
            var previous = bad.Evaluate(0);
            for (var i = 1; i <= 400; i++)
            {
                var y = bad.Evaluate(i * 0.25);
                Assert.True(y >= previous - 1e-9);
                Assert.False(double.IsNaN(y));
                previous = y;
            }

            Assert.Equal(40, bad.Evaluate(18), 9); // 10 is raised to the previous anchor
        }

        [Fact]
        public void Rounding_is_half_away_from_zero_and_deterministic()
        {
            var c = ArmourCurve.Default;
            for (var v = 0; v <= 120; v++)
            {
                var expected = (int)Math.Round(c.Apply(v, 1), MidpointRounding.AwayFromZero);
                if (v <= 3) expected = v;
                Assert.Equal(expected, c.ApplyRounded(v, 1));
                Assert.Equal(c.ApplyRounded(v, 1), new ArmourCurve(ArmourCurve.DefaultTargets).ApplyRounded(v, 1));
            }
        }
    }
}
