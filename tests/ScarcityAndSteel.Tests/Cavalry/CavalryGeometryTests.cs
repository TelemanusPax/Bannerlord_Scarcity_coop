using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class CavalryGeometryTests
    {
        private static void Near(V2 expected, V2 actual)
        {
            Assert.Equal(expected.X, actual.X, 3);
            Assert.Equal(expected.Y, actual.Y, 3);
        }

        [Fact]
        public void Reform_point_is_beyond_the_enemy_rear()
        {
            // Enemy 20 m deep centred at the origin, charged northwards: re-form 80 m beyond its rear (y = 10).
            Near(new V2(0f, 90f), CavalryGeometry.ReformPoint(V2.Zero, new V2(0f, 1f), 20f, 80f));
            // The axis need not be normalised.
            Near(new V2(90f, 0f), CavalryGeometry.ReformPoint(V2.Zero, new V2(5f, 0f), 20f, 80f));
            Near(new V2(10f, 10f), CavalryGeometry.ReformPoint(new V2(10f, 10f), new V2(0f, 1f), -5f, -1f));
        }

        [Theory]
        [InlineData(30, 15, 15)]
        [InlineData(5, 15, 5)]
        [InlineData(0, 15, 1)]
        [InlineData(10, 0, 1)]
        public void Files_in_a_line(int riders, int maxFiles, int expected)
        {
            Assert.Equal(expected, CavalryGeometry.Files(riders, maxFiles));
        }

        [Fact]
        public void Reform_slots_spread_across_the_axis_and_stack_away_from_the_enemy()
        {
            var reform = new V2(0f, 90f);
            var north = new V2(0f, 1f);
            // Three files, 3 m apart: centred on the re-form point; right of a northward axis is east.
            Near(new V2(-3f, 90f), CavalryGeometry.ReformSlot(reform, north, 0, 0, 3, 3f, 5f));
            Near(new V2(0f, 90f), CavalryGeometry.ReformSlot(reform, north, 1, 0, 3, 3f, 5f));
            Near(new V2(3f, 90f), CavalryGeometry.ReformSlot(reform, north, 2, 0, 3, 3f, 5f));
            Near(new V2(3f, 95f), CavalryGeometry.ReformSlot(reform, north, 2, 1, 3, 3f, 5f));
        }

        [Fact]
        public void Follow_slots_are_right_behind_the_leader()
        {
            var north = new V2(0f, 1f);
            Near(new V2(0f, -6f), CavalryGeometry.FollowSlot(V2.Zero, north, V2.Zero, 0, 0, 1, 2.5f, 4f, 6f));
            Near(new V2(0f, -10f), CavalryGeometry.FollowSlot(V2.Zero, north, V2.Zero, 0, 1, 1, 2.5f, 4f, 6f));
            Near(new V2(1.25f, -6f), CavalryGeometry.FollowSlot(V2.Zero, north, V2.Zero, 1, 0, 2, 2.5f, 4f, 6f));
            // A galloping leader: the slot is led by his velocity × lead time.
            Near(new V2(0f, 1.2f), CavalryGeometry.FollowSlot(V2.Zero, north, new V2(0f, 7.2f), 0, 0, 1, 2.5f, 4f, 6f));
        }

        [Fact]
        public void Along_and_lateral_offsets()
        {
            var north = new V2(0f, 2f);
            Assert.Equal(-30f, CavalryGeometry.Along(new V2(4f, -30f), V2.Zero, north), 4);
            Assert.Equal(4f, CavalryGeometry.Lateral(new V2(4f, -30f), V2.Zero, north), 4);
            Assert.Equal(-4f, CavalryGeometry.Lateral(new V2(-4f, 10f), V2.Zero, north), 4);
        }
    }

    public class GallopAndRidingRulesTests
    {
        [Fact]
        public void Front_gap_subtracts_half_depths()
        {
            Assert.Equal(85f, GallopGate.FrontGap(100f, 20f, 10f), 4);
            Assert.Equal(0f, GallopGate.FrontGap(10f, 20f, 10f), 4);
        }

        [Fact]
        public void Gallop_starts_within_seventy_metres_and_does_not_flicker()
        {
            Assert.True(GallopGate.Update(false, 70f, 70f, 10f));
            Assert.False(GallopGate.Update(false, 71f, 70f, 10f));
            Assert.True(GallopGate.Update(true, 79f, 70f, 10f));
            Assert.False(GallopGate.Update(true, 81f, 70f, 10f));
            Assert.False(GallopGate.Update(true, 71f, 70f, -5f));
        }

        [Fact]
        public void Follow_me_speed_rules()
        {
            Assert.True(FollowMe.LeaderMoving(1.5f, 1f));
            Assert.False(FollowMe.LeaderMoving(0.5f, 1f));
            Assert.True(FollowMe.Spur(13f, 12f));
            Assert.False(FollowMe.Spur(12f, 12f));
            Assert.True(FollowMe.FullSpeed(true, 0f, 12f));
            Assert.True(FollowMe.FullSpeed(false, 30f, 12f));
            Assert.False(FollowMe.FullSpeed(false, 5f, 12f));
        }

        [Theory]
        [InlineData(2f, 3, true)]
        [InlineData(2f, 5, true)]
        [InlineData(4f, 5, false)] // still moving fast enough
        [InlineData(2f, 2, false)] // not enough men around him
        public void Hemmed_in_by_foot_soldiers(float speed, int footNear, bool expected)
        {
            Assert.Equal(expected, PushThrough.HemmedIn(speed, footNear, 3f, 3));
        }

        [Fact]
        public void Crowd_count_below_one_counts_as_one()
        {
            Assert.True(PushThrough.HemmedIn(1f, 1, 3f, 0));
            Assert.False(PushThrough.HemmedIn(1f, 0, 3f, 0));
        }
    }
}
