using System;
using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class VolunteerRefillTests
    {
        [Fact]
        public void Vanilla_baseline_matches_the_IL_formula()
        {
            // Large realm (score >= 46): num = 0.7; p(i) = 0.75 * 0.7^(i+1).
            Assert.Equal(0.7, VolunteerRefill.RealmNum(60, true), 9);
            Assert.Equal(0.525, VolunteerRefill.VanillaSlotProbability(0.7, 0), 9);
            Assert.Equal(0.75 * Math.Pow(0.7, 6), VolunteerRefill.VanillaSlotProbability(0.7, 5), 9);
            Assert.InRange(VolunteerRefill.MeanExpectedRefillDays(0.7), 5.55, 5.56);

            // Empty realm: num = 0.9, about two days.
            Assert.Equal(0.9, VolunteerRefill.RealmNum(0, true), 9);
            Assert.InRange(VolunteerRefill.MeanExpectedRefillDays(0.9), 1.95, 1.97);

            // The small-realm bonus needs the notable to be in a settlement.
            Assert.Equal(0.7, VolunteerRefill.RealmNum(0, false), 9);
            Assert.Equal(0.7 + (1 - Math.Pow(23.0 / 46, 2)) * 0.2, VolunteerRefill.RealmNum(23, true), 9);
        }

        [Fact]
        public void Realm_score_bands_follow_vanilla()
        {
            Assert.Equal(1 + 2, VolunteerRefill.TownScore(2999f, 2));
            Assert.Equal(2 + 3, VolunteerRefill.TownScore(3000f, 3));
            Assert.Equal(3 + 1, VolunteerRefill.TownScore(6000f, 1));
            Assert.Equal(2, VolunteerRefill.CastleScore(2));
        }

        [Theory]
        [InlineData(0.7, 63)]
        [InlineData(0.9, 63)]
        [InlineData(0.8, 84)]
        [InlineData(0.7, 30)]
        public void Scaled_mean_refill_time_equals_the_setting(double num, double target)
        {
            var factor = VolunteerRefill.FillFactor(num, target);
            Assert.True(factor > 0 && factor < 1);
            Assert.Equal(target, VolunteerRefill.MeanExpectedRefillDaysScaled(num, factor), 6);
        }

        [Fact]
        public void Default_setting_is_months_not_days()
        {
            var factor = VolunteerRefill.FillFactor(0.7, 63);
            Assert.InRange(factor, 0.0881, 0.0883);
            // The fastest slot of a large realm now takes about three weeks, the slowest about four months.
            Assert.InRange(1 / (VolunteerRefill.VanillaSlotProbability(0.7, 0) * factor), 20, 23);
            Assert.InRange(1 / (VolunteerRefill.VanillaSlotProbability(0.7, 5) * factor), 120, 135);
        }

        [Fact]
        public void Scaling_keeps_probabilities_valid()
        {
            Assert.Equal(0.05f, VolunteerRefill.ScaleFillProbability(0.5f, 0.1), 6);
            Assert.Equal(1f, VolunteerRefill.ScaleFillProbability(0.8f, 5));
            Assert.Equal(0f, VolunteerRefill.ScaleFillProbability(-0.2f, 1));
            Assert.Equal(1.0, VolunteerRefill.FillFactor(0.7, 0));
            // A target shorter than vanilla speeds refilling up.
            Assert.True(VolunteerRefill.FillFactor(0.7, 1) > 1);
        }
    }
}
