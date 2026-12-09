using System.Collections.Generic;
using ScarcityAndSteel.Core.Diplomacy;
using Xunit;

namespace ScarcityAndSteel.Tests.Diplomacy
{
    public class ClaimPickerTests
    {
        private static readonly List<MapPlace> Own = new List<MapPlace>
        {
            new MapPlace("castle_own", 0, 0),
            new MapPlace("town_own", 100, 0),
        };

        private static readonly List<MapPlace> Enemy = new List<MapPlace>
        {
            new MapPlace("town_far", 500, 500),
            new MapPlace("town_border_b", 130, 0),
            new MapPlace("town_border_a", 0, 40),
            new MapPlace("town_mid", 300, 0),
        };

        [Fact]
        public void Picks_the_enemy_towns_nearest_the_claimants_land()
        {
            var picked = ClaimPicker.NearestTowns(Enemy, Own, 2);
            Assert.Equal(new[] { "town_border_b", "town_border_a" }, picked);
        }

        [Fact]
        public void Never_picks_more_than_there_are()
        {
            Assert.Equal(4, ClaimPicker.NearestTowns(Enemy, Own, 10).Count);
            Assert.Empty(ClaimPicker.NearestTowns(Enemy, Own, 0));
            Assert.Empty(ClaimPicker.NearestTowns(new List<MapPlace>(), Own, 2));
        }

        [Fact]
        public void A_realm_without_land_claims_nothing()
        {
            Assert.Empty(ClaimPicker.NearestTowns(Enemy, new List<MapPlace>(), 2));
            Assert.Empty(ClaimPicker.NearestTowns(Enemy, null, 2));
            Assert.Empty(ClaimPicker.NearestTowns(null, Own, 2));
        }

        [Fact]
        public void Ties_go_to_the_lower_id_whatever_the_input_order()
        {
            var tied = new List<MapPlace> { new MapPlace("town_z", 0, 50), new MapPlace("town_a", 50, 0) };
            var own = new List<MapPlace> { new MapPlace("o", 0, 0) };
            Assert.Equal(new[] { "town_a" }, ClaimPicker.NearestTowns(tied, own, 1));
            tied.Reverse();
            Assert.Equal(new[] { "town_a" }, ClaimPicker.NearestTowns(tied, own, 1));
        }

        [Fact]
        public void Duplicate_and_empty_ids_are_ignored()
        {
            var towns = new List<MapPlace> { new MapPlace("t1", 1, 0), new MapPlace("t1", 2, 0), new MapPlace("", 0, 0), new MapPlace("t2", 3, 0) };
            var own = new List<MapPlace> { new MapPlace("o", 0, 0) };
            Assert.Equal(new[] { "t1", "t2" }, ClaimPicker.NearestTowns(towns, own, 2));
        }

        [Theory]
        [InlineData("empire", true)]
        [InlineData("empire_w", true)]
        [InlineData("empire_s", true)]
        [InlineData("vlandia", false)]
        [InlineData("Empire", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void The_three_empire_kingdoms_are_the_claimants(string id, bool expected)
        {
            Assert.Equal(expected, Empire.IsClaimant(id));
        }

        [Fact]
        public void An_imperial_pair_is_two_different_claimants()
        {
            Assert.True(Empire.IsImperialPair("empire", "empire_s"));
            Assert.False(Empire.IsImperialPair("empire", "empire"));
            Assert.False(Empire.IsImperialPair("empire", "vlandia"));
        }

        [Fact]
        public void Claimants_claim_every_empire_built_town_they_do_not_hold()
        {
            Assert.True(Empire.Claims("empire_w", "empire", "empire_s"));
            Assert.True(Empire.Claims("empire_w", "empire", "aserai"));
            Assert.False(Empire.Claims("empire_w", "empire", "empire_w"));
            Assert.False(Empire.Claims("empire_w", "vlandia", "empire_s"));
            Assert.False(Empire.Claims("vlandia", "empire", "empire_s"));
            Assert.False(Empire.Claims("empire_w", null, "empire_s"));
        }
    }
}
