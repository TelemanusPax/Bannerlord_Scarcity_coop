using System.Linq;
using ScarcityAndSteel.Core.Guild;
using Xunit;

namespace ScarcityAndSteel.Tests.Guild
{
    public class GuildRouteTests
    {
        private static readonly GuildRoute Round = new GuildRoute(new[] { 100.0, 200, 50 }, 3, 100); // 3+1, 3+2, 3+0.5 days

        [Fact]
        public void TheRoundIsTheUsersSixteenTowns()
        {
            Assert.Equal(16, GuildRoute.Towns.Count);
            Assert.Equal(16, GuildRoute.Towns.Distinct().Count());
            Assert.Equal("town_A2", GuildRoute.Towns[0]);
            Assert.Equal("town_ES5", GuildRoute.Towns[15]);
        }

        [Fact]
        public void ItRestsThenTravelsThenRests()
        {
            Assert.Equal(12.5, Round.RoundDays, 6);
            var place = Round.At(1);
            Assert.True(place.Resting);
            Assert.Equal(0, place.Stop);
            Assert.Equal(2, place.DaysLeft, 6);
            place = Round.At(3.25);
            Assert.False(place.Resting);
            Assert.Equal(0, place.Stop);
            Assert.Equal(25, place.Along, 6);
            Assert.Equal(0.75, place.DaysLeft, 6);
            place = Round.At(4.5);
            Assert.True(place.Resting);
            Assert.Equal(1, place.Stop);
        }

        [Fact]
        public void TheRoundIsALoop()
        {
            foreach (var day in new[] { 0.0, 2.9, 3.4, 8.8, 12.4 })
            {
                var first = Round.At(day);
                var later = Round.At(day + 40 * Round.RoundDays);
                Assert.Equal(first.Stop, later.Stop);
                Assert.Equal(first.Resting, later.Resting);
                Assert.Equal(first.Along, later.Along, 4);
            }

            Assert.False(Round.At(12.4).Resting);
            Assert.Equal(2, Round.At(12.4).Stop);
        }

        [Fact]
        public void ItNeverJumps()
        {
            // From one look to the next it is where it was, a little further on, or at the next stop.
            var before = Round.At(0);
            for (var day = 0.01; day < 30; day += 0.01)
            {
                var now = Round.At(day);
                if (now.Stop == before.Stop && !before.Resting) Assert.InRange(now.Along - before.Along, 0, 1.01);
                else if (now.Stop != before.Stop) Assert.Equal((before.Stop + 1) % 3, now.Stop);
                before = now;
            }
        }

        [Fact]
        public void HowLongUntilItIsBack()
        {
            Assert.Equal(0, Round.DaysUntil(1, 0), 6);
            Assert.Equal(3, Round.DaysUntil(1, 1), 6);
            Assert.Equal(8, Round.DaysUntil(1, 2), 6);
            Assert.Equal(0.5, Round.DaysUntil(3.5, 1), 6);
            Assert.Equal(9, Round.DaysUntil(3.5, 0), 6);
        }

        [Fact]
        public void BrokenNumbersDontStopIt()
        {
            var route = new GuildRoute(new[] { double.NaN, 0, -5 }, double.NaN, 0);
            Assert.True(route.RoundDays > 0);
            Assert.True(route.At(double.NaN).Resting);
            Assert.True(route.At(-3.7).Stop >= 0);
        }
    }
}
