using System.Collections.Generic;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using Xunit;

namespace ScarcityAndSteel.Tests.Siege
{
    /// <summary>Defender ammunition by wall level (SG7) and hand-thrown stones (SG8).</summary>
    public class SiegeAmmoTests
    {
        [Theory]
        [InlineData("level_1 siege", 1)]
        [InlineData("level_2 siege", 2)]
        [InlineData("level_3 siege", 3)]
        [InlineData("level_3", 3)] // custom battle
        [InlineData("siege level_2", 2)]
        [InlineData("LEVEL_2 SIEGE", 2)]
        [InlineData("civilian level_1 siege level_3", 3)] // the highest named level counts
        [InlineData("siege", 0)]
        [InlineData("level_ siege", 0)]
        [InlineData("level_x", 0)]
        [InlineData("", 0)]
        [InlineData(null, 0)]
        public void The_wall_level_is_read_from_the_scene_levels(string levels, int expected)
        {
            Assert.Equal(expected, SiegeAmmo.WallLevel(levels));
        }

        [Theory]
        [InlineData(1, 4.0)]
        [InlineData(2, 6.0)]
        [InlineData(3, 8.0)]
        [InlineData(4, 8.0)] // above 3 counts as 3
        [InlineData(0, 4.0)] // unknown counts as level 1
        [InlineData(-1, 4.0)]
        public void The_multiplier_runs_from_level_1_to_level_3(int level, double expected)
        {
            Assert.Equal(expected, SiegeAmmo.Multiplier(level, 4, 8), 6);
        }

        [Fact]
        public void Multipliers_below_one_or_not_numbers_count_as_one()
        {
            Assert.Equal(1.0, SiegeAmmo.Multiplier(1, 0.5, 8), 6);
            Assert.Equal(1.0, SiegeAmmo.Multiplier(3, 4, double.NaN), 6);
            Assert.Equal(SiegeAmmo.MaxMultiplier, SiegeAmmo.Multiplier(3, 4, 1e9), 6);
            Assert.Equal(1.0, SiegeAmmo.Multiplier(3, 4, double.PositiveInfinity), 6);
            Assert.Equal(5.0, SiegeAmmo.Multiplier(2, 8, 2), 6); // a lower level 3 setting is allowed: halfway is still halfway
        }

        [Theory]
        [InlineData(12, 4.0, 48)]
        [InlineData(12, 6.0, 72)]
        [InlineData(10, 8.0, 80)]
        [InlineData(5, 1.5, 8)] // 7.5 rounds up
        [InlineData(12, 1.0, 12)]
        [InlineData(12, 0.5, 12)] // never less
        [InlineData(300, 8.0, SiegeAmmo.MaxMachineAmmo)]
        [InlineData(0, 8.0, 0)]
        [InlineData(-3, 8.0, -3)]
        public void Machines_get_the_multiplier_worth_of_ammunition(int start, double mult, int expected)
        {
            Assert.Equal(expected, SiegeAmmo.MachineAmmo(start, mult));
        }

        [Fact]
        public void A_pile_already_above_the_cap_keeps_what_it_has()
        {
            Assert.Equal(1200, SiegeAmmo.MachineAmmo(1200, 4));
        }

        [Theory]
        [InlineData(30, 6.0, 150)]
        [InlineData(30, 4.0, 90)]
        [InlineData(3, 8.0, 21)]
        [InlineData(1, 5.0, 4)]
        [InlineData(30, 1.0, 0)]
        [InlineData(0, 6.0, 0)]
        public void Each_stack_gets_the_rest_of_the_multiplier_as_extra_supply(int max, double mult, int expected)
        {
            Assert.Equal(expected, SiegeAmmo.ExtraSupply(max, mult));
        }

        [Theory]
        [InlineData(30, 10)]
        [InlineData(24, 8)]
        [InlineData(5, 1)]
        [InlineData(3, 1)]
        [InlineData(2, 1)]
        [InlineData(1, 0)]
        [InlineData(0, 0)]
        public void A_stack_is_topped_up_at_a_third_or_less(int max, int below)
        {
            Assert.Equal(below, SiegeAmmo.TopUpBelow(max));
        }

        [Theory]
        [InlineData(11, 30, 150, 0)] // above a third: not yet
        [InlineData(10, 30, 150, 20)] // at a third: filled up
        [InlineData(0, 30, 150, 30)]
        [InlineData(4, 30, 7, 7)] // only what is left of the supply
        [InlineData(4, 30, 0, 0)]
        [InlineData(1, 3, 21, 2)] // javelins: one left, two put back
        [InlineData(2, 3, 21, 0)]
        [InlineData(0, 1, 4, 1)] // a stack of one is refilled when empty
        [InlineData(-1, 30, 150, 0)]
        public void Top_up_fills_a_low_stack_from_the_supply(int amount, int max, int supply, int expected)
        {
            Assert.Equal(expected, SiegeAmmo.TopUp(amount, max, supply));
        }

        [Fact]
        public void A_soldier_ends_with_the_multiplier_worth_of_arrows()
        {
            // An archer with one quiver of 30 at x6 shoots one arrow at a time; top-ups come whenever he is at a third.
            const int max = 30;
            var supply = SiegeAmmo.ExtraSupply(max, 6);
            var amount = max;
            var shot = 0;
            while (amount > 0 || supply > 0)
            {
                var add = SiegeAmmo.TopUp(amount, max, supply);
                amount += add;
                supply -= add;
                if (amount == 0) break;
                amount--;
                shot++;
            }

            Assert.Equal(180, shot);
        }

        [Theory]
        [InlineData(2, true, 1)]
        [InlineData(2, false, 2)]
        [InlineData(1, true, 0)]
        [InlineData(1, false, 1)]
        [InlineData(0, false, 1)] // at least one man
        [InlineData(5, true, 4)]
        public void A_hand_stone_hurts_at_most_the_limit_the_direct_hit_included(int maxHurt, bool direct, int expected)
        {
            Assert.Equal(expected, HandStones.SplashVictims(maxHurt, direct));
        }

        [Fact]
        public void The_closest_men_are_kept_in_order_of_distance()
        {
            var men = new List<string> { "far", "near", "middle", "nearest", "tie-a", "tie-b" };
            var distance = new Dictionary<string, float>
            {
                ["far"] = 9f, ["near"] = 1f, ["middle"] = 4f, ["nearest"] = 0.25f, ["tie-a"] = 4f, ["tie-b"] = 4f
            };
            var removed = HandStones.KeepClosest(men, m => distance[m], 3);
            Assert.Equal(3, removed);
            Assert.Equal(new[] { "nearest", "near", "middle" }, men);
        }

        [Fact]
        public void Keeping_more_than_the_list_holds_changes_nothing()
        {
            var men = new List<int> { 3, 1, 2 };
            Assert.Equal(0, HandStones.KeepClosest(men, m => m, 3));
            Assert.Equal(0, HandStones.KeepClosest(men, m => m, 5));
            Assert.Equal(new[] { 3, 1, 2 }, men);
            Assert.Equal(3, HandStones.KeepClosest(men, m => m, 0));
            Assert.Empty(men);
        }

        [Theory]
        [InlineData(K.SiegeAmmo, 1.0)]
        [InlineData(K.SiegeAmmoLevel1, 4.0)]
        [InlineData(K.SiegeAmmoLevel3, 8.0)]
        [InlineData(K.SiegeHandStones, 1.0)]
        [InlineData(K.SiegeHandStonesMaxHurt, 2.0)]
        [InlineData(K.TacticsCohesionSieges, 0.0)] // veterans keep together in field battles only
        [InlineData(K.CoopStraySpawns, 1.0)]
        public void The_new_settings_have_the_agreed_defaults(string key, double expected)
        {
            Assert.Equal(expected, SettingsValues.Defaults().Get(key), 6);
        }
    }
}
