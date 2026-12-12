using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Economy
{
    public class CompanionLimitTests
    {
        [Theory]
        // Vanilla: clan tier + 3 (no perks).
        [InlineData(3, 15)] // tier 0
        [InlineData(4, 20)] // tier 1
        [InlineData(9, 45)] // tier 6
        [InlineData(11, 55)] // tier 6 with both perks (+2)
        public void Five_times_vanilla_at_every_tier(int vanilla, int expected)
        {
            var mult = SettingsValues.Defaults().Get(K.PartyCompanionsMult);
            Assert.Equal(5.0, mult);
            Assert.Equal(expected, CompanionLimit.Scaled(vanilla, mult));
        }

        [Fact]
        public void Every_clan_tier_adds_five()
        {
            for (var tier = 0; tier < 6; tier++)
                Assert.Equal(5, CompanionLimit.Scaled(tier + 4, 5) - CompanionLimit.Scaled(tier + 3, 5));
        }

        [Theory]
        [InlineData(1.0)]
        [InlineData(0.5)]
        [InlineData(0)]
        [InlineData(-2)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void Multipliers_below_one_or_invalid_keep_vanilla(double mult)
        {
            Assert.Equal(4, CompanionLimit.Scaled(4, mult));
        }

        [Fact]
        public void Fractions_round_and_never_go_below_vanilla()
        {
            Assert.Equal(6, CompanionLimit.Scaled(4, 1.5));
            Assert.Equal(5, CompanionLimit.Scaled(3, 1.5)); // 4.5 rounds up
            Assert.Equal(4, CompanionLimit.Scaled(4, 1.1)); // 4.4 rounds to 4: vanilla
        }

        [Fact]
        public void An_empty_limit_stays_empty()
        {
            Assert.Equal(0, CompanionLimit.Scaled(0, 5));
        }
    }
}
