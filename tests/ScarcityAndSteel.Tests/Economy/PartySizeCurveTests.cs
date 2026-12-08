using ScarcityAndSteel.Core.Economy;
using Xunit;

namespace ScarcityAndSteel.Tests.Economy
{
    public class PartySizeCurveTests
    {
        [Fact]
        public void Default_curve_reaches_the_top_tier_limit_exactly()
        {
            int[] expected = { 20, 47, 109, 255, 596, 1391, 3250 };
            for (var tier = 0; tier <= 6; tier++)
                Assert.Equal(expected[tier], PartySizeCurve.LeaderBaseSize(tier, 6, 3250));
        }

        [Theory]
        [InlineData(3250, 6)]
        [InlineData(100, 6)]
        [InlineData(10000, 6)]
        [InlineData(3250, 8)]
        public void Size_grows_at_every_tier(int top, int maxTier)
        {
            for (var tier = 1; tier <= maxTier; tier++)
                Assert.True(PartySizeCurve.LeaderBaseSize(tier, maxTier, top) > PartySizeCurve.LeaderBaseSize(tier - 1, maxTier, top));
            Assert.Equal(top, PartySizeCurve.LeaderBaseSize(maxTier, maxTier, top));
        }

        [Fact]
        public void Default_curve_is_never_below_vanilla()
        {
            for (var tier = 0; tier <= 6; tier++)
            {
                Assert.True(PartySizeCurve.TierEffect(tier, 6, 3250, true, 0.6) >= PartySizeCurve.VanillaTierEffect(tier, true));
                Assert.True(PartySizeCurve.TierEffect(tier, 6, 3250, false, 0.6) >= PartySizeCurve.VanillaTierEffect(tier, false));
            }
        }

        [Fact]
        public void Members_get_a_share_and_tiers_beyond_the_top_are_capped()
        {
            Assert.Equal(3230, PartySizeCurve.TierEffect(6, 6, 3250, true, 0.6));
            Assert.Equal(1938, PartySizeCurve.TierEffect(6, 6, 3250, false, 0.6));
            Assert.Equal(0, PartySizeCurve.TierEffect(6, 6, 3250, false, 0));
            Assert.Equal(3230, PartySizeCurve.TierEffect(9, 6, 3250, true, 0.6));
            Assert.Equal(0, PartySizeCurve.TierEffect(0, 6, 3250, true, 0.6));
            Assert.Equal(0, PartySizeCurve.TierEffect(-1, 6, 3250, true, 0.6));
            // Next-tier change at the top is zero.
            Assert.Equal(0, PartySizeCurve.TierEffect(7, 6, 3250, true, 0.6) - PartySizeCurve.TierEffect(6, 6, 3250, true, 0.6));
        }
    }
}
