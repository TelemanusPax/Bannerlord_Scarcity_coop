using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class ChargeFearTests
    {
        private static FearTuning Defaults() => new FearTuning
        {
            RecruitChance = 0.5f,
            VeteranChance = 0.05f,
            SideMult = 1.5f,
            RearMult = 2f,
            FormationMult = 0.4f,
            PushOnlyMult = 0.6f,
        };

        [Theory]
        [InlineData(0, 0.5f)]
        [InlineData(1, 0.5f)]
        [InlineData(3, 0.32f)]
        [InlineData(6, 0.05f)]
        [InlineData(7, 0.05f)]
        public void Recruits_break_far_more_often_than_veterans(int tier, float expected)
        {
            Assert.Equal(expected, ChargeFear.TierChance(tier, 0.5f, 0.05f), 4);
        }

        [Theory]
        [InlineData(1f, HitSide.Front)]
        [InlineData(0.5f, HitSide.Front)]
        [InlineData(0.49f, HitSide.Side)]
        [InlineData(0f, HitSide.Side)]
        [InlineData(-0.49f, HitSide.Side)]
        [InlineData(-0.5f, HitSide.Rear)]
        [InlineData(-1f, HitSide.Rear)]
        public void Side_of_the_hit_from_facing(float dot, HitSide expected)
        {
            Assert.Equal(expected, ChargeFear.SideOf(dot));
        }

        [Fact]
        public void Side_and_rear_hits_frighten_more()
        {
            var t = Defaults();
            var front = ChargeFear.Chance(3, HitSide.Front, false, true, in t);
            var side = ChargeFear.Chance(3, HitSide.Side, false, true, in t);
            var rear = ChargeFear.Chance(3, HitSide.Rear, false, true, in t);
            Assert.Equal(0.32f, front, 4);
            Assert.Equal(0.48f, side, 4);
            Assert.Equal(0.64f, rear, 4);
        }

        [Fact]
        public void Shield_walls_and_squares_hold_better_and_a_push_frightens_less_than_a_knockdown()
        {
            var t = Defaults();
            Assert.Equal(0.2f, ChargeFear.Chance(1, HitSide.Front, true, true, in t), 4);
            Assert.Equal(0.3f, ChargeFear.Chance(1, HitSide.Front, false, false, in t), 4);
            Assert.Equal(0.12f, ChargeFear.Chance(1, HitSide.Front, true, false, in t), 4);
        }

        [Fact]
        public void Chance_is_clamped_to_one()
        {
            var t = Defaults();
            t.RearMult = 5f;
            Assert.Equal(1f, ChargeFear.Chance(1, HitSide.Rear, false, true, in t));
            t.RecruitChance = -1f;
            Assert.Equal(0f, ChargeFear.Chance(1, HitSide.Front, false, true, in t));
        }

        [Theory]
        [InlineData(0f, 2f)]
        [InlineData(0.5f, 3.5f)]
        [InlineData(1f, 5f)]
        public void Duration_is_between_two_and_five_seconds(float random, float expected)
        {
            Assert.Equal(expected, ChargeFear.Duration(random, 2f, 5f), 4);
        }

        [Fact]
        public void Duration_handles_swapped_and_out_of_range_inputs()
        {
            Assert.Equal(3.5f, ChargeFear.Duration(0.5f, 5f, 2f), 4);
            Assert.Equal(5f, ChargeFear.Duration(7f, 2f, 5f), 4);
        }

        [Theory]
        [InlineData(true, false, false, false, true)] // a soldier on foot
        [InlineData(true, false, true, false, false)] // lords and companions never panic
        [InlineData(true, false, false, true, false)] // a player's own character never panics
        [InlineData(true, true, false, false, false)] // riders are not affected
        [InlineData(false, false, false, false, false)] // horses are not affected
        public void Who_can_panic(bool isHuman, bool isMounted, bool isHero, bool isPlayer, bool expected)
        {
            Assert.Equal(expected, ChargeFear.CanPanic(isHuman, isMounted, isHero, isPlayer));
        }
    }
}
