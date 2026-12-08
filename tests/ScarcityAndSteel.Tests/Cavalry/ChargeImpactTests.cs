using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class ChargeImpactTests
    {
        private const float Factor = 1.08f;
        private const float MinSpeed = 4f;
        private const float GallopSpeed = 7f;

        [Fact]
        public void Default_factor_at_a_gallop_gives_about_17_percent_more_impact()
        {
            var mult = ChargeImpact.MagnitudeMultiplier(10f, Factor, MinSpeed, GallopSpeed);
            Assert.Equal(1.1664f, mult, 4);
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(2f)]
        [InlineData(4f)]
        public void Slow_contacts_are_unchanged(float speed)
        {
            Assert.Equal(1f, ChargeImpact.MagnitudeMultiplier(speed, Factor, MinSpeed, GallopSpeed));
        }

        [Fact]
        public void Factor_ramps_in_linearly_between_min_and_gallop_speed()
        {
            Assert.Equal(1.04f, ChargeImpact.SpeedFactorAt(5.5f, Factor, MinSpeed, GallopSpeed), 4);
            Assert.Equal(1.04f * 1.04f, ChargeImpact.MagnitudeMultiplier(5.5f, Factor, MinSpeed, GallopSpeed), 4);
            Assert.Equal(Factor, ChargeImpact.SpeedFactorAt(GallopSpeed, Factor, MinSpeed, GallopSpeed), 5);
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(0.8f)]
        public void Factor_of_one_or_less_changes_nothing(float factor)
        {
            Assert.Equal(1f, ChargeImpact.MagnitudeMultiplier(12f, factor, MinSpeed, GallopSpeed));
        }

        [Fact]
        public void Multiplier_grows_with_speed()
        {
            var previous = 0f;
            for (var speed = 0f; speed <= 12f; speed += 0.5f)
            {
                var m = ChargeImpact.MagnitudeMultiplier(speed, Factor, MinSpeed, GallopSpeed);
                Assert.True(m >= previous);
                previous = m;
            }
        }
    }
}
