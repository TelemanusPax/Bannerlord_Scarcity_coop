using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class TargetSpreadTests
    {
        private static readonly V2 North = new V2(0f, 1f);

        private static int[] Assign(V2[] riders, V2[] enemies, int cap, int[] load = null, float maxLateral = 12f)
        {
            var result = new int[riders.Length];
            load = load ?? new int[enemies.Length];
            var keys = new float[riders.Length];
            var order = new int[riders.Length];
            TargetSpread.Assign(riders, riders.Length, enemies, enemies.Length, North, cap, 0.25f, maxLateral, result, load, keys, order);
            return result;
        }

        [Fact]
        public void Cost_prefers_the_man_straight_ahead()
        {
            Assert.Equal(0f + 0.25f * 20f, TargetSpread.Cost(V2.Zero, new V2(0f, 20f), North, 0.25f, 12f), 4);
            Assert.Equal(5f + 0.25f * 20f, TargetSpread.Cost(V2.Zero, new V2(-5f, 20f), North, 0.25f, 12f), 4);
            Assert.True(float.IsPositiveInfinity(TargetSpread.Cost(V2.Zero, new V2(0f, -1f), North, 0.25f, 12f)));
            Assert.True(float.IsPositiveInfinity(TargetSpread.Cost(V2.Zero, new V2(13f, 20f), North, 0.25f, 12f)));
        }

        [Fact]
        public void Each_rider_goes_for_the_enemy_in_front_of_him()
        {
            var riders = new[] { new V2(-6f, 0f), new V2(0f, 0f), new V2(6f, 0f) };
            var enemies = new[] { new V2(6f, 30f), new V2(-6f, 30f), new V2(0f, 30f) };
            Assert.Equal(new[] { 1, 2, 0 }, Assign(riders, enemies, 1));
        }

        [Fact]
        public void No_pile_up_on_one_man()
        {
            // Three riders, one enemy right in front of the middle rider and two to the sides.
            var riders = new[] { new V2(-1f, 0f), new V2(0f, 0f), new V2(1f, 0f) };
            var enemies = new[] { new V2(0f, 20f), new V2(-4f, 21f), new V2(4f, 21f) };
            var result = Assign(riders, enemies, 1);
            Assert.Equal(1, result[0]);
            Assert.Equal(0, result[1]);
            Assert.Equal(2, result[2]);
        }

        [Fact]
        public void Capacity_per_target_is_respected()
        {
            var riders = new[] { new V2(-1f, 0f), new V2(0f, 0f), new V2(1f, 0f) };
            var lone = new[] { new V2(0f, 20f) };
            var one = Assign(riders, lone, 1);
            Assert.Equal(1, CountOf(one, 0));
            Assert.Equal(2, CountOf(one, -1));

            var two = Assign(riders, lone, 2);
            Assert.Equal(2, CountOf(two, 0));
        }

        [Fact]
        public void Enemies_behind_or_far_to_the_side_are_not_targets()
        {
            var riders = new[] { V2.Zero };
            Assert.Equal(-1, Assign(riders, new[] { new V2(0f, -10f) }, 1)[0]);
            Assert.Equal(-1, Assign(riders, new[] { new V2(20f, 10f) }, 1, maxLateral: 12f)[0]);
        }

        [Fact]
        public void Existing_load_counts_against_capacity()
        {
            var riders = new[] { V2.Zero };
            var enemies = new[] { new V2(0f, 20f), new V2(3f, 20f) };
            var load = new[] { 1, 0 };
            Assert.Equal(1, Assign(riders, enemies, 1, load)[0]);
            Assert.Equal(new[] { 1, 1 }, load);
        }

        [Fact]
        public void Clearest_riders_choose_first()
        {
            // Rider 1 is straight behind the only enemy; rider 0 is off to the side and must not take it from him.
            var riders = new[] { new V2(-5f, 0f), new V2(0f, 0f) };
            var enemies = new[] { new V2(0f, 20f) };
            Assert.Equal(new[] { -1, 0 }, Assign(riders, enemies, 1));
        }

        private static int CountOf(int[] values, int value)
        {
            var n = 0;
            foreach (var v in values)
            {
                if (v == value) n++;
            }

            return n;
        }
    }

    public class SlotAssignmentTests
    {
        [Fact]
        public void Ranks_by_depth_and_files_left_to_right()
        {
            var lateral = new[] { 5f, -5f, 5f, -5f };
            var depth = new[] { 0f, 1f, 2f, 3f };
            var file = new int[4];
            var rank = new int[4];
            SlotAssignment.Assign(lateral, depth, 4, 2, file, rank, new float[4], new int[4]);
            Assert.Equal(new[] { 0, 0, 1, 1 }, rank);
            Assert.Equal(new[] { 1, 0, 1, 0 }, file);
        }

        [Fact]
        public void Short_last_rank_is_centred()
        {
            var lateral = new[] { -3f, 0f, 3f, 0f };
            var depth = new[] { 0f, 0f, 0f, 9f };
            var file = new int[4];
            var rank = new int[4];
            SlotAssignment.Assign(lateral, depth, 4, 3, file, rank, new float[4], new int[4]);
            Assert.Equal(new[] { 0, 1, 2, 1 }, file);
            Assert.Equal(new[] { 0, 0, 0, 1 }, rank);
        }

        [Fact]
        public void Riders_do_not_cross_within_a_rank()
        {
            var lateral = new[] { 9f, -9f, 0f, 4f, -4f };
            var depth = new float[5];
            var file = new int[5];
            var rank = new int[5];
            SlotAssignment.Assign(lateral, depth, 5, 5, file, rank, new float[5], new int[5]);
            Assert.Equal(new[] { 4, 0, 2, 3, 1 }, file);
        }

        [Fact]
        public void Nothing_to_assign_is_fine()
        {
            SlotAssignment.Assign(new float[0], new float[0], 0, 3, new int[0], new int[0], new float[0], new int[0]);
        }
    }
}
