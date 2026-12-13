using ScarcityAndSteel.Core.Armour;
using Xunit;

namespace ScarcityAndSteel.Tests.Armour
{
    public class AutoResolveArmourTests
    {
        private static PartArmour Curve(PartArmour vanilla)
        {
            var c = ArmourCurve.Default;
            return new PartArmour(c.Apply(vanilla.Head, 1), c.Apply(vanilla.Body, 1), c.Apply(vanilla.Arms, 1), c.Apply(vanilla.Legs, 1));
        }

        [Fact]
        public void Unchanged_armour_keeps_full_damage()
        {
            var a = new PartArmour(20, 40, 10, 12);
            Assert.Equal(1, AutoResolveArmour.DamageFactor(a, a, 0.5));
        }

        [Fact]
        public void Clothing_is_not_affected_by_the_curve()
        {
            var shirt = new PartArmour(0, 3, 0, 1);
            Assert.Equal(1, AutoResolveArmour.DamageFactor(shirt, Curve(shirt), 0.5));
        }

        [Fact]
        public void Better_armour_gets_a_smaller_factor()
        {
            var light = new PartArmour(8, 14, 4, 6);
            var medium = new PartArmour(20, 25, 8, 10);
            var heavy = new PartArmour(40, 50, 16, 18);
            var fLight = AutoResolveArmour.DamageFactor(light, Curve(light), 0.5);
            var fMedium = AutoResolveArmour.DamageFactor(medium, Curve(medium), 0.5);
            var fHeavy = AutoResolveArmour.DamageFactor(heavy, Curve(heavy), 0.5);
            Assert.True(fLight <= 1 && fLight > fMedium && fMedium > fHeavy, fLight + " " + fMedium + " " + fHeavy);
            Assert.True(fHeavy >= AutoResolveArmour.MinimumFactor);
        }

        [Fact]
        public void Strength_scales_on_a_log_scale()
        {
            var heavy = new PartArmour(40, 50, 16, 18);
            var full = AutoResolveArmour.DamageFactor(heavy, Curve(heavy), 1);
            var half = AutoResolveArmour.DamageFactor(heavy, Curve(heavy), 0.5);
            var ratio = AutoResolveArmour.ExpectedHitDamage(Curve(heavy)) / AutoResolveArmour.ExpectedHitDamage(heavy);
            Assert.Equal(System.Math.Max(AutoResolveArmour.MinimumFactor, ratio), full, 6);
            Assert.Equal(System.Math.Sqrt(ratio), half, 6);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void No_strength_means_no_change(double strength)
        {
            var heavy = new PartArmour(40, 50, 16, 18);
            Assert.Equal(1, AutoResolveArmour.DamageFactor(heavy, Curve(heavy), strength));
        }

        [Fact]
        public void Factor_never_drops_below_the_minimum()
        {
            var vanilla = new PartArmour(10, 10, 10, 10);
            var plate = new PartArmour(200, 200, 200, 200);
            Assert.Equal(AutoResolveArmour.MinimumFactor, AutoResolveArmour.DamageFactor(vanilla, plate, 1.5));
        }

        [Fact]
        public void Weaker_armour_than_vanilla_never_raises_damage()
        {
            Assert.Equal(1, AutoResolveArmour.DamageFactor(new PartArmour(30, 40, 10, 10), new PartArmour(10, 20, 5, 5), 1));
        }

        [Fact]
        public void Default_weight_carries_the_whole_curve()
        {
            // AT34 (1.6.0): the user's "auto resolve battles should take into account the improved armor value ... in
            // terms of scaling and favoring the fights". The key was renamed (RE30) so the new default reaches saves.
            // Troop strength stays the game's (AT34): no setting for it.
            var defaults = ScarcityAndSteel.Core.Settings.SettingsValues.Defaults();
            Assert.Equal(1.0, defaults.Get(ScarcityAndSteel.Core.Settings.K.ArmourAutoResolveWeight), 9);
            Assert.Null(ScarcityAndSteel.Core.Settings.SettingsCatalog.Find("armour.autoresolve.strength"));
            Assert.Null(ScarcityAndSteel.Core.Settings.SettingsCatalog.Find("armour.autoresolve.power"));
        }
    }
}
