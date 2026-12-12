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
        public void A_row_shows_the_town_how_far_it_is_and_the_prize()
        {
            Assert.Equal("Sargot, 5 hours away", ArenaList.RowName(Town("Sargot", 20, 5)));
            Assert.Equal("Sargot, about 1.5 days away", ArenaList.RowName(Town("Sargot", 140, 34, tracked: true)));
            Assert.Equal("Prize: Vlandian Banded Mail", ArenaList.PrizeLine(Town("Sargot", 20, 5)));
        }

        [Fact]
        public void The_players_town_says_you_are_here()
        {
            Assert.Equal("Pravend (you are here)", ArenaList.RowName(Town("Pravend", 0, 0, here: true)));
            Assert.Equal("Pravend (you are here)", ArenaList.RowName(Town("Pravend", 0, 0, here: true, tracked: true)));
        }

        [Fact]
        public void A_missing_prize_or_distance_still_makes_a_row()
        {
            Assert.Equal("Sargot", ArenaList.RowName(Town("Sargot", double.NaN, prize: null)));
            Assert.Equal("Prize: not announced yet", ArenaList.PrizeLine(Town("Sargot", double.NaN, prize: null)));
            var unnamed = new ArenaListing { TownId = "town_x", TravelHours = 2, PrizeName = " Sword " };
            Assert.Equal("town_x, 2 hours away", ArenaList.RowName(unnamed));
            Assert.Equal("Prize: Sword", ArenaList.PrizeLine(unnamed));
            var three = new ArenaListing { TownId = "town_x", PrizeName = "Mail, Sword and Banner", PrizeCount = 3 };
            Assert.Equal("Prizes: Mail, Sword and Banner", ArenaList.PrizeLine(three));
            Assert.Equal("Sargot, 152 map units away", ArenaList.RowName(Town("Sargot", 151.6)));
            Assert.Equal(string.Empty, ArenaList.RowName(null));
        }

        [Fact]
        public void A_rows_button_tracks_or_untracks()
        {
            Assert.Equal("Track", ArenaList.TrackLabel(false));
            Assert.Equal("Untrack", ArenaList.TrackLabel(true));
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
        public void The_tooltip_has_the_exact_time_the_end_the_realm_and_what_the_button_does()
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
                "Track marks it on the map; you can track several towns at once.",
            }, hint);

            var tracked = ArenaList.Hint(Town("Ocs Hall", 20, 4, tracked: true));
            Assert.EndsWith("Tracked on the map: Untrack stops tracking it.", tracked);

            var here = ArenaList.Hint(Town("Pravend", 0, 0, here: true));
            Assert.Contains("You are in Pravend.", here);
            Assert.DoesNotContain("Track", here);
            Assert.EndsWith("Tracked on the map: Untrack stops tracking it.", ArenaList.Hint(Town("Pravend", 0, 0, here: true, tracked: true)));
        }

        [Fact]
        public void The_panels_summary_counts_the_other_towns_and_the_tracked_ones()
        {
            Assert.Equal("3 other towns are holding a tournament, nearest first.", ArenaList.Summary(3, true, 0));
            Assert.Equal("3 other towns are holding a tournament, nearest first. 2 tracked on the map.", ArenaList.Summary(3, true, 2));
            Assert.Equal("No tournament here right now. 1 other town is holding a tournament.", ArenaList.Summary(1, false, 0));
            Assert.Equal(ArenaList.NoneElsewhere, ArenaList.Summary(0, true, 0));
            Assert.Equal("No tournament here right now. " + ArenaList.NoneElsewhere, ArenaList.Summary(0, false, 0));
        }

        [Fact]
        public void The_arena_option_shows_or_hides_the_list()
        {
            Assert.StartsWith("Shows or hides the list of towns holding a tournament", ArenaList.OptionTooltip(4));
            Assert.EndsWith(" 4 other towns are holding a tournament.", ArenaList.OptionTooltip(4));
            Assert.EndsWith(" 1 other town is holding a tournament.", ArenaList.OptionTooltip(1));
            Assert.EndsWith(" " + ArenaList.NoneElsewhere, ArenaList.OptionTooltip(0));
            Assert.Contains("\"Tournaments elsewhere\"", ArenaList.HideHint);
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
        public void The_settings_are_on_by_default_in_the_towns_area()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.TownsArenaInfo));
            Assert.True(defaults.GetBool(K.TownsArenaInfoShow));
            Assert.Equal("towns.arena_info.enabled", K.TownsArenaInfo);
            // 1.2.0's key, kept so a choice already made carries over (DECISIONS TW11).
            Assert.Equal("towns.arena_info.popup_on_enter", K.TownsArenaInfoShow);
            Assert.Equal(SettingsCatalog.AreaNames.Towns, SettingsCatalog.Get(K.TownsArenaInfo).Area);
            Assert.Equal(SettingsCatalog.AreaNames.Towns, SettingsCatalog.Get(K.TownsArenaInfoShow).Area);
            Assert.Equal(SettingKind.Bool, SettingsCatalog.Get(K.TownsArenaInfoShow).Kind);
            Assert.Equal("Show the list in the arena's menu", SettingsCatalog.Get(K.TownsArenaInfoShow).Label);
        }
    }
}
