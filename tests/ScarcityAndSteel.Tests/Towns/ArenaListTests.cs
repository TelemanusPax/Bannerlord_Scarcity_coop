using System.Linq;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Towns;
using Xunit;

namespace ScarcityAndSteel.Tests.Towns
{
    public class ArenaListTests
    {
        private static ArenaListing Town(string name, double distance, int hours = -1, bool here = false, bool tracked = false,
            string prize = "Vlandian Banded Mail")
            => new ArenaListing
            {
                TownId = "town_" + name,
                TownName = name,
                PrizeName = prize,
                Distance = distance,
                TravelHours = hours,
                IsHere = here,
                IsTracked = tracked,
                DaysLeft = 10,
                RunsFullLength = true,
            };

        [Theory]
        [InlineData(10, 4, 3)] // 2.5 hours, rounded up as the game's own texts do
        [InlineData(8, 4, 2)]
        [InlineData(0, 4, 0)]
        [InlineData(100, 1, 100)]
        public void Travel_hours_are_distance_over_speed_rounded_up(double distance, double speed, int expected)
            => Assert.Equal(expected, ArenaList.TravelHours(distance, speed));

        [Theory]
        [InlineData(10, 0)]
        [InlineData(10, -3)]
        [InlineData(double.NaN, 4)]
        [InlineData(10, double.NaN)]
        [InlineData(-1, 4)]
        [InlineData(double.PositiveInfinity, 4)]
        [InlineData(3e7, 4)] // the game's "no path" distance
        [InlineData(10, 0.0001)] // more than a year
        public void Travel_hours_are_unknown_for_bad_input(double distance, double speed)
            => Assert.Equal(-1, ArenaList.TravelHours(distance, speed));

        [Theory]
        [InlineData(-1, null)]
        [InlineData(0, "under an hour")]
        [InlineData(1, "1 hour")]
        [InlineData(5, "5 hours")]
        [InlineData(23, "23 hours")]
        [InlineData(24, "1 day")]
        [InlineData(25, "1 day 1 hour")]
        [InlineData(29, "1 day 5 hours")]
        [InlineData(48, "2 days")]
        [InlineData(50, "2 days 2 hours")]
        public void Exact_travel_time_in_words(int hours, string expected)
            => Assert.Equal(expected, ArenaList.TravelText(hours));

        [Theory]
        [InlineData(-1, null)]
        [InlineData(5, "5 hours")]
        [InlineData(24, "about 1 day")]
        [InlineData(29, "about 1 day")]
        [InlineData(30, "about 1.5 days")]
        [InlineData(41, "about 1.5 days")]
        [InlineData(42, "about 2 days")]
        [InlineData(180, "about 7.5 days")]
        public void Short_travel_time_rounds_to_half_days(int hours, string expected)
            => Assert.Equal(expected, ArenaList.TravelShort(hours));

        [Fact]
        public void Map_distance_is_the_fallback_when_the_speed_is_unknown()
        {
            Assert.Equal("152 map units", ArenaList.DistanceText(152.4));
            Assert.Null(ArenaList.DistanceText(double.NaN));
            Assert.Equal("152 map units away", ArenaList.Away(Town("Sargot", 152.4), true));
            Assert.Equal("5 hours away", ArenaList.Away(Town("Sargot", 20, 5), true));
            Assert.Equal("1 day 5 hours away", ArenaList.Away(Town("Sargot", 120, 29), false));
            Assert.Null(ArenaList.Away(Town("Sargot", double.NaN), true));
        }

        [Fact]
        public void The_players_town_comes_first_then_the_nearest()
        {
            var ordered = ArenaList.Order(new[]
            {
                Town("Sargot", 80),
                Town("Unknown", double.NaN),
                Town("Ocs Hall", 20),
                Town("Pravend", 0, 0, here: true),
                null,
                Town("Jaculan", 300),
            });
            Assert.Equal(new[] { "Pravend", "Ocs Hall", "Sargot", "Jaculan", "Unknown" }, ordered.Select(l => l.TownName));
        }

        [Fact]
        public void Equal_distances_order_by_name()
        {
            var ordered = ArenaList.Order(new[] { Town("b", 50), Town("C", 50), Town("a", 50) });
            Assert.Equal(new[] { "a", "b", "C" }, ordered.Select(l => l.TownName));
        }

        [Fact]
        public void The_players_town_comes_first_even_at_an_unknown_distance()
        {
            var ordered = ArenaList.Order(new[] { Town("Sargot", 10), Town("Pravend", double.NaN, here: true) });
            Assert.Equal("Pravend", ordered[0].TownName);
        }

        [Fact]
        public void Elsewhere_counts_every_town_but_the_players()
        {
            Assert.Equal(2, ArenaList.CountElsewhere(new[] { Town("Pravend", 0, here: true), Town("Sargot", 10), Town("Ocs Hall", 20), null }));
            Assert.Equal(0, ArenaList.CountElsewhere(new[] { Town("Pravend", 0, here: true) }));
            Assert.Equal(0, ArenaList.CountElsewhere(null));
        }

        [Fact]
        public void A_line_shows_the_town_how_far_it_is_and_the_prize()
        {
            Assert.Equal("Sargot, 5 hours away\nPrize: Vlandian Banded Mail", ArenaList.Title(Town("Sargot", 20, 5)));
            Assert.Equal("Sargot, about 1.5 days away (tracked)\nPrize: Vlandian Banded Mail",
                ArenaList.Title(Town("Sargot", 140, 34, tracked: true)));
        }

        [Fact]
        public void The_players_town_says_you_are_here()
        {
            Assert.Equal("Pravend (you are here)\nPrize: Vlandian Banded Mail", ArenaList.Title(Town("Pravend", 0, 0, here: true)));
            Assert.Equal("Pravend (you are here, tracked)\nPrize: Vlandian Banded Mail",
                ArenaList.Title(Town("Pravend", 0, 0, here: true, tracked: true)));
        }

        [Fact]
        public void A_missing_prize_or_distance_still_makes_a_line()
        {
            Assert.Equal("Sargot\nPrize: not announced yet", ArenaList.Title(Town("Sargot", double.NaN, prize: null)));
            Assert.Equal("town_x, 2 hours away\nPrize: Sword", ArenaList.Title(new ArenaListing { TownId = "town_x", TravelHours = 2, PrizeName = " Sword " }));
        }

        [Theory]
        [InlineData(0, 15, 15)]
        [InlineData(3.5, 15, 11.5)]
        [InlineData(15, 15, 0)]
        [InlineData(17, 15, 0)]
        [InlineData(-2, 15, 15)]
        public void Days_left_are_the_length_less_the_days_run(double elapsed, int length, double expected)
            => Assert.Equal(expected, ArenaList.DaysLeft(elapsed, length), 6);

        [Fact]
        public void Days_left_are_unknown_without_a_length_or_a_start()
        {
            Assert.Equal(-1, ArenaList.DaysLeft(double.NaN, 15));
            Assert.Equal(-1, ArenaList.DaysLeft(3, 0));
        }

        [Fact]
        public void End_text_says_when_the_tournament_ends()
        {
            Assert.Equal("The tournament ends in about 12 days.", ArenaList.EndText(11.6, true));
            Assert.Equal("The tournament ends in about a day.", ArenaList.EndText(1.2, true));
            Assert.Equal("The tournament ends within a day.", ArenaList.EndText(0.4, true));
            Assert.Equal("The tournament ends within 12 days, perhaps sooner.", ArenaList.EndText(11.6, false));
            Assert.Null(ArenaList.EndText(-1, true));
            Assert.Null(ArenaList.EndText(double.NaN, true));
        }

        [Fact]
        public void A_tournament_that_ends_before_the_party_arrives_is_flagged()
        {
            var far = Town("Jaculan", 400, 60);
            far.DaysLeft = 2;
            Assert.True(ArenaList.MayEndFirst(far));
            Assert.Contains("It may be over before you get there.", ArenaList.Hint(far));

            var near = Town("Sargot", 40, 10);
            near.DaysLeft = 2;
            Assert.False(ArenaList.MayEndFirst(near));
            Assert.False(ArenaList.MayEndFirst(Town("Pravend", 0, 0, here: true)));
        }

        [Fact]
        public void The_tooltip_has_the_exact_time_the_end_the_realm_and_what_picking_does()
        {
            var sargot = Town("Sargot", 120, 29);
            sargot.FactionName = "Vlandia";
            sargot.AtWar = true;
            var hint = ArenaList.Hint(sargot).Split('\n');
            Assert.Equal(new[]
            {
                "Prize: Vlandian Banded Mail.",
                "1 day 5 hours away at your party's current speed.",
                "The tournament ends in about 10 days.",
                "Sargot belongs to Vlandia, which is at war with you.",
                "Pick it to track it on the map.",
            }, hint);

            var tracked = ArenaList.Hint(Town("Ocs Hall", 20, 4, tracked: true));
            Assert.EndsWith("Tracked on the map: pick it to stop tracking it.", tracked);

            var here = ArenaList.Hint(Town("Pravend", 0, 0, here: true));
            Assert.Contains("You are in Pravend.", here);
            Assert.DoesNotContain("Pick it", here);
        }

        [Fact]
        public void The_popup_text_counts_the_other_towns()
        {
            Assert.Equal("3 other towns are holding a tournament, nearest first. Pick a town to track it on the map, or a tracked town to stop tracking it.",
                ArenaList.Description(3, true));
            Assert.StartsWith("There is no tournament here right now. 1 other town is holding a tournament", ArenaList.Description(1, false));
            Assert.Equal(ArenaList.NoneElsewhere, ArenaList.Description(0, true));
            Assert.Equal(ArenaList.NoneElsewhere, ArenaList.OptionTooltip(0));
            Assert.StartsWith("4 other towns are holding a tournament", ArenaList.OptionTooltip(4));
            Assert.StartsWith("1 other town is holding a tournament", ArenaList.OptionTooltip(1));
        }

        [Fact]
        public void Tracking_messages_say_what_was_tracked()
        {
            Assert.Equal("Tracking Sargot on the map: 1 day 5 hours away, prize Vlandian Banded Mail.",
                ArenaList.TrackedMessage("Sargot", Town("Sargot", 120, 29)));
            Assert.Equal("Tracking Pravend on the map: prize Vlandian Banded Mail.",
                ArenaList.TrackedMessage("Pravend", Town("Pravend", 0, 0, here: true)));
            Assert.Equal("Tracking Sargot on the map. Its tournament has just ended.", ArenaList.TrackedMessage("Sargot", null));
            Assert.Equal("Stopped tracking Sargot on the map.", ArenaList.UntrackedMessage("Sargot"));
            Assert.Equal("Stopped tracking Sargot. It stays marked on the map because something else, such as a quest, tracks it too.",
                ArenaList.UntrackedMessage("Sargot", true));
        }

        [Fact]
        public void The_list_pops_up_once_per_visit_to_the_arena()
        {
            var gate = new ArenaVisitGate();
            Assert.True(gate.TryEnter("town_V1")); // Go to the arena
            Assert.False(gate.TryEnter("town_V1")); // anything raising it again while still at the arena
            gate.Leave(); // back to the town centre
            Assert.True(gate.TryEnter("town_V1")); // Go to the arena again: a new visit
            Assert.True(gate.TryEnter("town_V2")); // another town's arena is another visit
            Assert.Equal("town_V2", gate.Visiting);
            Assert.False(gate.TryEnter(null));
            Assert.False(gate.TryEnter(string.Empty));
        }

        [Fact]
        public void The_settings_are_on_by_default_in_the_towns_area()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.TownsArenaInfo));
            Assert.True(defaults.GetBool(K.TownsArenaInfoPopup));
            Assert.Equal("towns.arena_info.enabled", K.TownsArenaInfo);
            Assert.Equal("towns.arena_info.popup_on_enter", K.TownsArenaInfoPopup);
            Assert.Equal(SettingsCatalog.AreaNames.Towns, SettingsCatalog.Get(K.TownsArenaInfo).Area);
            Assert.Equal(SettingsCatalog.AreaNames.Towns, SettingsCatalog.Get(K.TownsArenaInfoPopup).Area);
            Assert.Equal(SettingKind.Bool, SettingsCatalog.Get(K.TownsArenaInfoPopup).Kind);
        }
    }
}
