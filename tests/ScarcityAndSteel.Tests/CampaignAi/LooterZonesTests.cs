using ScarcityAndSteel.Core.CampaignAi;
using Xunit;

namespace ScarcityAndSteel.Tests.CampaignAi
{
    public class LooterZonesTests
    {
        private static LooterZones Map() =>
            new LooterZones(new[] { (100f, 100f) }, new[] { (130f, 100f), (100f, 160f) }, 20, 10);

        [Fact]
        public void Towns_are_closed_to_every_looter()
        {
            var z = Map();
            Assert.True(z.InZone(110, 100, false));
            Assert.True(z.InZone(110, 100, true));
            Assert.False(z.InZone(100, 125, true));
        }

        [Fact]
        public void Villages_are_closed_to_small_looters_only()
        {
            var z = Map();
            Assert.True(z.InZone(135, 100, false));
            Assert.False(z.InZone(135, 100, true));
            Assert.False(z.InZone(100, 175, false));
        }

        [Fact]
        public void Clearance_is_the_distance_to_the_nearest_zone_edge()
        {
            var z = Map();
            Assert.Equal(5, z.Clearance(100, 75, true), 6);    // 25 from the town, radius 20
            Assert.Equal(-10, z.Clearance(100, 90, true), 6);  // inside the town zone
            Assert.Equal(2, z.Clearance(142, 100, false), 6);  // 12 from the village (radius 10); the town's edge is 22 away
            Assert.Equal(22, z.Clearance(142, 100, true), 6);  // large: the town only (42 - 20)
        }

        [Fact]
        public void Margin_grows_the_zone()
        {
            var z = Map();
            Assert.False(z.InZone(100, 75, true));
            Assert.True(z.InZone(100, 75, true, 6));
        }

        [Fact]
        public void Nearest_zone_reports_its_centre_and_radius()
        {
            var z = Map();
            Assert.True(z.NearestZone(131, 112, false, out var cx, out var cy, out var r));
            Assert.Equal(130, cx);
            Assert.Equal(100, cy);
            Assert.Equal(10, r);
            Assert.True(z.NearestZone(131, 112, true, out cx, out cy, out r));
            Assert.Equal(100, cx);
            Assert.Equal(20, r);
        }

        [Fact]
        public void Large_means_at_least_the_threshold()
        {
            Assert.True(LooterZones.IsLarge(50, 50));
            Assert.False(LooterZones.IsLarge(49, 50));
            Assert.False(LooterZones.IsLarge(500, 0));
        }

        [Fact]
        public void Zero_or_bad_radii_close_nothing()
        {
            var z = new LooterZones(new[] { (0f, 0f) }, new[] { (5f, 5f) }, 0, double.NaN);
            Assert.False(z.InZone(0, 0, false));
            Assert.True(double.IsPositiveInfinity(z.Clearance(0, 0, false)));
            Assert.False(z.NearestZone(0, 0, false, out _, out _, out _));
        }
    }
}
