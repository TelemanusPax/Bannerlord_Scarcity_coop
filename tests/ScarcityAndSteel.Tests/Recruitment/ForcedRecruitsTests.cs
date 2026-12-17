using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    /// <summary>
    /// Forced recruits come back over a year (DECISIONS RE46), with the user's example: a village that gave 24 gives about
    /// 2 ten days later, and all 24 only when left alone for a year (84 days).
    /// </summary>
    public class ForcedRecruitsTests
    {
        private const double Year = 84;

        [Theory]
        [InlineData(10, 2)]
        [InlineData(7, 2)]
        [InlineData(21, 6)]
        [InlineData(42, 12)]
        [InlineData(83, 23)]
        [InlineData(84, 24)]
        [InlineData(200, 24)]
        [InlineData(0, 0)]
        public void A_village_gives_its_share_of_the_year_since_it_last_gave(double days, int expected)
            => Assert.Equal(expected, ForcedRecruits.Allowed(24, days, Year));

        [Fact]
        public void A_village_that_never_gave_gives_the_games_number()
        {
            Assert.Equal(24, ForcedRecruits.Allowed(24, null, Year));
            Assert.Equal(0, ForcedRecruits.Allowed(0, null, Year));
            Assert.Equal(0, ForcedRecruits.Allowed(-3, 50, Year));
        }

        [Fact]
        public void Forcing_often_never_gives_more_than_waiting()
        {
            // Every 10 days for a year (the game's own wait between hostile actions) against once after a year.
            var often = 0;
            for (var day = 10; day <= 84; day += 10) often += ForcedRecruits.Allowed(24, 10, Year);
            Assert.True(often <= 24, often.ToString());
        }

        [Fact]
        public void The_menu_can_say_when_recruits_are_back()
        {
            Assert.Equal(3.5, ForcedRecruits.DaysUntil(24, 1, 0, Year), 6);
            Assert.Equal(84, ForcedRecruits.DaysUntil(24, 24, 0, Year), 6);
            Assert.Equal(74, ForcedRecruits.DaysUntil(24, 24, 10, Year), 6);
            Assert.Equal(0, ForcedRecruits.DaysUntil(24, 2, 10, Year), 6);
            Assert.Equal(0, ForcedRecruits.DaysUntil(24, 24, null, Year), 6);
        }

        [Fact]
        public void The_ledger_keeps_the_last_day_and_forgets_after_a_year()
        {
            var ledger = new ForcedRecruitLedger();
            Assert.Null(ledger.DaysSince("village_1", 100));
            Assert.True(ledger.Record("village_1", 100.25));
            Assert.True(ledger.Record("village|odd;", 30));
            Assert.False(ledger.Record("", 1));
            Assert.Equal(10, ledger.DaysSince("village_1", 110.25).Value, 6);

            var read = new ForcedRecruitLedger();
            read.Load(ledger.Serialize(), out var problem);
            Assert.Null(problem);
            Assert.Equal(ledger.Serialize(), read.Serialize());
            Assert.Equal(100.25, read.LastDay("village_1").Value, 9);

            Assert.Equal(1, read.Prune(today: 120, refillDays: Year)); // day 30 is a full year back
            Assert.Null(read.LastDay("village|odd;"));
            Assert.Equal(1, read.Count);
        }

        [Fact]
        public void The_hosts_answer_round_trips()
        {
            Assert.Equal("never", ForcedRecruitLedger.FormatDay(null));
            Assert.True(ForcedRecruitLedger.TryParseDay("never", out var none));
            Assert.Null(none);
            Assert.True(ForcedRecruitLedger.TryParseDay(ForcedRecruitLedger.FormatDay(512.75), out var day));
            Assert.Equal(512.75, day.Value, 9);
            Assert.False(ForcedRecruitLedger.TryParseDay("soon", out _));
        }
    }
}
