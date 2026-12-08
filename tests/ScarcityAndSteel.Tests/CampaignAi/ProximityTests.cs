using ScarcityAndSteel.Core.CampaignAi;
using Xunit;

namespace ScarcityAndSteel.Tests.CampaignAi
{
    public class ProximityTests
    {
        // Groups: 0 = us, 1 = enemy, 2 = neutral. war[a * 3 + b].
        private static readonly bool[] War =
        {
            false, true, false,
            true, false, false,
            false, false, false
        };

        [Fact]
        public void Days_convert_to_map_distance_with_the_vanilla_formula()
        {
            Assert.Equal(80.64f, Proximity.DaysToDistance(1f, 3.36f, 24), 3);
            Assert.Equal(40.32f, Proximity.DaysToDistance(0.5f, 3.36f, 24), 3);
            Assert.Equal(0f, Proximity.DaysToDistance(0f, 3.36f, 24));
            Assert.Equal(0f, Proximity.DaysToDistance(1f, 0f, 24));
            Assert.Equal(0f, Proximity.DaysToDistance(-1f, 3.36f, 24));
        }

        [Fact]
        public void Point_set_grows_and_keeps_its_points()
        {
            var s = new PointSet(1);
            for (var i = 0; i < 100; i++) s.Add(i, -i, i * 2, i % 3, i % 2 == 0 ? PointSet.FlagArmy : 0);
            Assert.Equal(100, s.Count);
            Assert.Equal(57f, s.X[57]);
            Assert.Equal(-57f, s.Y[57]);
            Assert.Equal(57f, s.DestX[57]);
            Assert.Equal(114, s.Weight[57]);
            Assert.Equal(0, s.Group[57]);
            Assert.True(s.HasFlag(56, PointSet.FlagArmy));
            Assert.False(s.HasFlag(57, PointSet.FlagArmy));
            s.Clear();
            Assert.Equal(0, s.Count);
        }

        [Fact]
        public void Friends_are_summed_by_group_radius_and_destination()
        {
            var s = new PointSet();
            s.Add(0, 0, 100, 0, 0);             // 0: us, at the place
            s.Add(30, 0, 50, 0, 0);             // 1: us, 30 away
            s.Add(90, 0, 0, 0, 40, 0, 0);       // 2: us, far away but heading to the place
            s.Add(10, 0, 500, 1, 0);            // 3: enemy at the place
            s.Add(5, 0, 70, -1, 0);             // 4: no faction

            Assert.Equal(150, Proximity.SumWeightInGroup(s, 0, 0, 0, 40, false, -1));
            Assert.Equal(190, Proximity.SumWeightInGroup(s, 0, 0, 0, 40, true, -1));
            Assert.Equal(90, Proximity.SumWeightInGroup(s, 0, 0, 0, 40, true, 0)); // skip self
            Assert.Equal(0, Proximity.SumWeightInGroup(s, 0, 0, 0, 0, true, -1));
            Assert.Equal(0, Proximity.SumWeightInGroup(s, -1, 0, 0, 40, true, -1));
        }

        [Fact]
        public void Enemies_are_summed_through_the_war_matrix_by_position_only()
        {
            var s = new PointSet();
            s.Add(10, 0, 500, 1, 0);           // enemy near
            s.Add(200, 0, 0, 0, 300, 1, 0);    // enemy far, heading here: not counted (only where enemies are)
            s.Add(5, 0, 80, 2, 0);             // neutral near
            s.Add(0, 0, 60, 0, 0);             // our own
            s.Add(3, 0, 999, -1, 0);           // no faction

            Assert.Equal(500, Proximity.SumWeightInRelation(s, War, 3, 0, 0, 0, 50, -1));
            Assert.Equal(60, Proximity.SumWeightInRelation(s, War, 3, 1, 0, 0, 50, -1)); // seen from the enemy side
            Assert.Equal(0, Proximity.SumWeightInRelation(s, War, 3, 2, 0, 0, 50, -1));  // neutral: no enemies
            Assert.Equal(0, Proximity.SumWeightInRelation(s, War, 3, 0, 0, 0, 50, 0));   // skipped
            Assert.Equal(0, Proximity.SumWeightInRelation(s, War, 3, 5, 0, 0, 50, -1));  // bad row
        }

        [Fact]
        public void Any_in_group_respects_minimum_weight()
        {
            var s = new PointSet();
            s.Add(0, 0, 30, 0, 0);
            s.Add(100, 0, 0, 0, 80, 0, 0); // heading here

            Assert.True(Proximity.AnyInGroup(s, 0, 50, 0, 0, 10, true, -1));
            Assert.False(Proximity.AnyInGroup(s, 0, 50, 0, 0, 10, false, -1));
            Assert.False(Proximity.AnyInGroup(s, 0, 100, 0, 0, 10, true, -1));
            Assert.True(Proximity.AnyInGroup(s, 0, 1, 0, 0, 10, false, -1));
            Assert.False(Proximity.AnyInGroup(s, 0, 1, 0, 0, 10, false, 0));
        }

        [Fact]
        public void Nearest_finds_the_closest_point()
        {
            var s = new PointSet();
            Assert.Equal(-1, Proximity.Nearest(s, 0, 0));
            s.Add(10, 10, 0, 0, 0);
            s.Add(-3, 1, 0, 1, 0);
            s.Add(50, 50, 0, 2, 0);
            Assert.Equal(1, Proximity.Nearest(s, 0, 0));
            Assert.Equal(2, Proximity.Nearest(s, 40, 45));
        }

        [Fact]
        public void Front_distance_is_the_distance_to_the_nearest_enemy_settlement()
        {
            var s = new PointSet();
            s.Add(0, 0, 0, 0, 0);    // ours
            s.Add(30, 40, 0, 1, 0);  // enemy, 50 away
            s.Add(100, 0, 0, 1, 0);  // enemy, 100 away
            s.Add(5, 0, 0, 2, 0);    // neutral, ignored
            s.Add(1, 1, 0, -1, 0);   // no faction, ignored

            Assert.Equal(50f, Proximity.NearestRelatedDistance(s, War, 3, 0), 3);
            Assert.Equal(50f, Proximity.NearestRelatedDistance(s, War, 3, 1), 3); // from the enemy's side
            Assert.True(float.IsPositiveInfinity(Proximity.NearestRelatedDistance(s, War, 3, 3)));
            Assert.True(float.IsPositiveInfinity(Proximity.NearestRelatedDistance(s, War, 3, 4)));
        }

        [Fact]
        public void Best_to_follow_prefers_big_groups_close_by()
        {
            var s = new PointSet();
            var both = PointSet.FlagArmy | PointSet.FlagFollowable;
            s.Add(10, 0, 60, 0, PointSet.FlagFollowable);   // 0: small lord, close
            s.Add(60, 0, 600, 0, both);                      // 1: army, a bit further
            s.Add(5, 0, 900, 1, both);                       // 2: enemy army
            s.Add(20, 0, 400, 0, PointSet.FlagArmy);         // 3: army that may not be followed
            s.Add(500, 0, 5000, 0, both);                    // 4: huge army out of range

            Assert.Equal(1, Proximity.BestToFollow(s, 0, both, 1, 0, 0, 200, 40, -1));
            Assert.Equal(1, Proximity.BestToFollow(s, 0, PointSet.FlagFollowable, 1, 0, 0, 200, 40, -1));
            Assert.Equal(0, Proximity.BestToFollow(s, 0, PointSet.FlagFollowable, 1, 0, 0, 200, 40, 1)); // skip the army
            Assert.Equal(-1, Proximity.BestToFollow(s, 0, both, 1000, 0, 0, 200, 40, -1));
            Assert.Equal(-1, Proximity.BestToFollow(s, 0, both, 1, 0, 0, 0, 40, -1));
            Assert.Equal(4, Proximity.BestToFollow(s, 0, both, 1, 0, 0, 1000, 40, -1));
        }

        [Fact]
        public void Best_to_follow_ties_keep_the_first_point()
        {
            var s = new PointSet();
            s.Add(10, 0, 100, 0, PointSet.FlagFollowable);
            s.Add(-10, 0, 100, 0, PointSet.FlagFollowable);
            Assert.Equal(0, Proximity.BestToFollow(s, 0, PointSet.FlagFollowable, 1, 0, 0, 100, 0, -1));
        }
    }
}
