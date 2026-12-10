using ScarcityAndSteel.Core.Cavalry;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class HorseCrashTests
    {
        private static readonly CrashTuning T = CrashTuning.Defaults;

        // A typical horse: 13 m/s top speed, charge damage property 0.2 (a charge rating of 20).
        private const float Top = 13f;
        private const float Charge = 0.2f;

        [Fact]
        public void Worst_case_at_full_gallop_takes_the_full_charge_damage_and_is_almost_sure_to_throw()
        {
            var full = HorseCrash.FullGallopSpeed(Top, in T);
            var p = HorseCrash.Protection(1, 0, 20, in T);
            Assert.Equal(0f, p);

            var charge = HorseCrash.ChargeDamage(full, Charge);
            Assert.Equal(full * full * Charge, charge, 4);
            Assert.Equal(charge, HorseCrash.HorseDamage(charge, p, T.DamageMult), 4);
            Assert.Equal(0.95f, HorseCrash.ThrowChance(HorseCrash.Severity(full, full), p, T.MaxThrowChance), 4);
        }

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(0, 1, 24)]
        [InlineData(1, 1, 25)]
        public void Tier_0_or_1_horse_and_saddle_with_a_poor_rider_give_no_protection(int horseTier, int saddleTier, int riding)
        {
            Assert.Equal(0f, HorseCrash.Protection(horseTier, saddleTier, riding, in T));
        }

        [Theory]
        [InlineData(201)]
        [InlineData(330)]
        public void Tier_6_horse_and_saddle_with_a_master_rider_take_no_damage_and_are_never_thrown(int riding)
        {
            var full = HorseCrash.FullGallopSpeed(Top, in T);
            var p = HorseCrash.Protection(6, 6, riding, in T);
            Assert.Equal(1f, p);
            Assert.Equal(0f, HorseCrash.HorseDamage(HorseCrash.ChargeDamage(full * 1.2f, Charge), p, T.DamageMult));
            Assert.Equal(0f, HorseCrash.ThrowChance(1f, p, T.MaxThrowChance));
        }

        [Fact]
        public void Better_horse_saddle_or_rider_means_less_damage_and_fewer_throws()
        {
            var full = HorseCrash.FullGallopSpeed(Top, in T);
            var charge = HorseCrash.ChargeDamage(full, Charge);
            float lastDamage = float.MaxValue, lastChance = float.MaxValue;
            foreach (var (horse, saddle, riding) in new[] { (1, 1, 25), (2, 1, 25), (2, 2, 25), (2, 2, 80), (4, 3, 120), (5, 5, 180), (6, 6, 200) })
            {
                var p = HorseCrash.Protection(horse, saddle, riding, in T);
                var damage = HorseCrash.HorseDamage(charge, p, 1f);
                var chance = HorseCrash.ThrowChance(1f, p, T.MaxThrowChance);
                Assert.True(damage < lastDamage, "damage should fall at " + horse + "/" + saddle + "/" + riding);
                Assert.True(chance < lastChance, "throw chance should fall at " + horse + "/" + saddle + "/" + riding);
                lastDamage = damage;
                lastChance = chance;
            }

            Assert.Equal(0f, lastDamage);
            Assert.Equal(0f, lastChance);
        }

        [Fact]
        public void The_three_parts_weigh_the_same()
        {
            var horseOnly = HorseCrash.Protection(6, 0, 0, in T);
            var saddleOnly = HorseCrash.Protection(0, 6, 0, in T);
            var riderOnly = HorseCrash.Protection(0, 0, 200, in T);
            Assert.Equal(1f / 3f, horseOnly, 5);
            Assert.Equal(horseOnly, saddleOnly, 5);
            Assert.Equal(horseOnly, riderOnly, 5);
        }

        [Theory]
        [InlineData(0, 0f)]
        [InlineData(1, 0f)]
        [InlineData(2, 0.2f)]
        [InlineData(4, 0.6f)]
        [InlineData(6, 1f)]
        [InlineData(7, 1f)]
        [InlineData(-1, 0f)]
        public void Tier_score_runs_from_tier_1_to_tier_6(int tier, float expected)
        {
            Assert.Equal(expected, HorseCrash.TierScore(tier), 5);
        }

        [Theory]
        [InlineData(0f, 0f)]
        [InlineData(25f, 0f)]
        [InlineData(112.5f, 0.5f)]
        [InlineData(200f, 1f)]
        [InlineData(400f, 1f)]
        public void Riding_score_runs_from_the_low_to_the_high_skill(float riding, float expected)
        {
            Assert.Equal(expected, HorseCrash.RidingScore(riding, 25f, 200f), 5);
        }

        [Fact]
        public void Riding_score_with_equal_bounds_is_a_step()
        {
            Assert.Equal(0f, HorseCrash.RidingScore(100f, 100f, 100f));
            Assert.Equal(1f, HorseCrash.RidingScore(101f, 100f, 100f));
        }

        [Fact]
        public void Slower_crashes_throw_less_often_and_hurt_less()
        {
            var full = HorseCrash.FullGallopSpeed(Top, in T);
            Assert.Equal(1f, HorseCrash.Severity(full, full));
            Assert.Equal(1f, HorseCrash.Severity(full * 1.3f, full));
            Assert.Equal(0.25f, HorseCrash.Severity(full / 2f, full), 5);
            Assert.Equal(0.25f, HorseCrash.ChargeDamage(full / 2f, Charge) / HorseCrash.ChargeDamage(full, Charge), 5);
            Assert.Equal(0.95f * 0.25f, HorseCrash.ThrowChance(HorseCrash.Severity(full / 2f, full), 0f, T.MaxThrowChance), 5);
        }

        [Fact]
        public void Gallop_and_full_gallop_follow_the_horse_top_speed()
        {
            Assert.Equal(13f * 0.6f, HorseCrash.GallopSpeed(13f, in T), 5);
            Assert.Equal(13f * 0.9f, HorseCrash.FullGallopSpeed(13f, in T), 5);
            Assert.Equal(HorseCrash.MinGallopSpeed, HorseCrash.GallopSpeed(6f, in T));
            Assert.True(HorseCrash.FullGallopSpeed(6f, in T) >= HorseCrash.GallopSpeed(6f, in T));
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(-3f)]
        [InlineData(float.NaN)]
        public void An_unknown_top_speed_uses_the_fallback(float top)
        {
            Assert.Equal(HorseCrash.FallbackTopSpeed * 0.6f, HorseCrash.GallopSpeed(top, in T), 5);
        }

        [Theory]
        [InlineData(0.2f, 0.5f, true)]
        [InlineData(0.5f, 1.5f, true)]
        [InlineData(0.6f, 0.5f, false)]
        [InlineData(0.2f, 2f, false)]
        [InlineData(-0.1f, 0.5f, false)]
        public void A_dead_stop_is_quick_and_slow_enough(float seconds, float speed, bool expected)
        {
            Assert.Equal(expected, HorseCrash.IsDeadStop(seconds, speed, in T));
        }

        [Fact]
        public void Cause_prefers_a_point_then_an_obstacle_and_counts_men_only_when_asked()
        {
            Assert.Equal(CrashCause.PolearmPoint, HorseCrash.Cause(true, true, true, true));
            Assert.Equal(CrashCause.Obstacle, HorseCrash.Cause(false, true, true, true));
            Assert.Equal(CrashCause.MenOrHorses, HorseCrash.Cause(false, false, true, true));
            Assert.Equal(CrashCause.None, HorseCrash.Cause(false, false, true, false));
            Assert.Equal(CrashCause.None, HorseCrash.Cause(false, false, false, true));
        }

        [Fact]
        public void Damage_factor_scales_and_never_goes_negative()
        {
            Assert.Equal(20f, HorseCrash.HorseDamage(10f, 0f, 2f), 5);
            Assert.Equal(5f, HorseCrash.HorseDamage(10f, 0.5f, 1f), 5);
            Assert.Equal(0f, HorseCrash.HorseDamage(10f, 0f, -1f));
            Assert.Equal(0f, HorseCrash.HorseDamage(-10f, 0f, 1f));
            Assert.Equal(0f, HorseCrash.ChargeDamage(0f, Charge));
            Assert.Equal(0f, HorseCrash.ChargeDamage(10f, 0f));
        }

        [Fact]
        public void Tuning_defaults_are_the_catalogue_defaults()
        {
            var d = SettingsValues.Defaults();
            Assert.True(d.GetBool(K.CavCrash));
            Assert.Equal(T.GallopShare, (float)d.Get(K.CavCrashGallopShare), 5);
            Assert.Equal(T.FullShare, (float)d.Get(K.CavCrashFullShare), 5);
            Assert.Equal(T.StopSpeed, (float)d.Get(K.CavCrashStopSpeed), 5);
            Assert.Equal(T.StopTime, (float)d.Get(K.CavCrashStopTime), 5);
            Assert.Equal(T.MaxThrowChance, (float)d.Get(K.CavCrashThrowChance), 5);
            Assert.Equal(T.DamageMult, (float)d.Get(K.CavCrashDamageMult), 5);
            Assert.Equal(T.RidingLow, (float)d.Get(K.CavCrashRidingLow), 5);
            Assert.Equal(T.RidingHigh, (float)d.Get(K.CavCrashRidingHigh), 5);
            Assert.Equal(T.CountMen, d.GetBool(K.CavCrashMen));
        }
    }
}
