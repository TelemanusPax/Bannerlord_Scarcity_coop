using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Food;
using Xunit;

namespace ScarcityAndSteel.Tests.Food
{
    public class FoodReliefTests
    {
        [Fact]
        public void FoodAfterAFamineCalmsTheTown()
        {
            var rules = new FoodRules { ReliefCalmDays = 3 };
            Assert.True(MarketFeed.Calms(0, 205, -33, rules));
            Assert.True(MarketFeed.Calms(20, 300, -33, rules));   // less than a day left
            Assert.False(MarketFeed.Calms(0, 1, -33, rules));     // a token gift
            Assert.False(MarketFeed.Calms(50, 300, -33, rules));  // no famine
            Assert.False(MarketFeed.Calms(0, 0, -33, rules));
            Assert.True(MarketFeed.Calms(0, 30, 2, rules));       // no longer shrinking
            Assert.False(MarketFeed.Calms(10, 30, 2, rules));
            Assert.False(MarketFeed.Calms(0, double.NaN, -33, rules));
            rules.ReliefCalmDays = 0;
            Assert.False(MarketFeed.Calms(0, 300, -33, rules));
        }

        private static FoodRules Rules(double perItem = 1) => new FoodRules
        {
            FoodPerItem = perItem, MarketFeedBelowDays = 10, MarketFeedKeepDays = 20, MarketFeedPrice = 0,
        };

        [Fact]
        public void NothingIsFetchedWhileTheStoresLast()
        {
            Assert.Equal(0, MarketFeed.Need(100, -10, 300, 30, Rules())); // ten days left
            Assert.Equal(0, MarketFeed.Need(100, 5, 300, 30, Rules()));   // growing
            Assert.Equal(0, MarketFeed.Need(300, -10, 300, 30, Rules())); // full
        }

        [Fact]
        public void ShrinkingStoresAreFilledForTheDaysToKeep()
        {
            Assert.Equal(150, MarketFeed.Need(50, -10, 300, 30, Rules()), 6);
            Assert.Equal(200, MarketFeed.Need(0, -10, 300, 30, Rules()), 6);
            Assert.Equal(50, MarketFeed.Need(50, -10, 100, 30, Rules()), 6); // no more than fits
        }

        [Fact]
        public void EmptyStoresGetADaysFoodEvenWhenTheyNoLongerShrink()
        {
            Assert.Equal(30, MarketFeed.Need(0, 0, 300, 30, Rules()), 6);
            Assert.Equal(1, MarketFeed.Need(0, 2, 300, 0, Rules()), 6);
            Assert.Equal(30, MarketFeed.Need(-5, 0, 300, 30, Rules()), 6);
        }

        [Fact]
        public void NonsenseNumbersFetchNothing()
        {
            Assert.Equal(0, MarketFeed.Need(double.NaN, -10, 300, 30, Rules()));
            Assert.Equal(0, MarketFeed.Need(0, double.NegativeInfinity, 300, 30, Rules()));
            Assert.All(MarketFeed.Take(double.NaN, new[] { 5 }, Rules()), taken => Assert.Equal(0, taken));
        }

        [Fact]
        public void GrainGoesBeforeFishAndNoMoreThanThereIs()
        {
            Assert.Equal(new[] { 30, 0 }, MarketFeed.Take(30, new[] { 100, 50 }, Rules()));
            Assert.Equal(new[] { 100, 20 }, MarketFeed.Take(119.5, new[] { 100, 50 }, Rules()));
            Assert.Equal(new[] { 100, 50 }, MarketFeed.Take(900, new[] { 100, 50 }, Rules()));
            Assert.Equal(new[] { 0, 5 }, MarketFeed.Take(5, new[] { -3, 50 }, Rules()));
            Assert.Equal(new[] { 15, 0 }, MarketFeed.Take(30, new[] { 100, 50 }, Rules(perItem: 2)));
        }

        [Fact]
        public void ATownKeepsItsOwnShareBeforeItFeedsACastle()
        {
            Assert.Equal(100, MarketFeed.Spare(100, 0, 1, Rules()));    // needs nothing itself
            Assert.Equal(0, MarketFeed.Spare(100, 0, -10, Rules()));    // needs 200
            Assert.Equal(50, MarketFeed.Spare(100, 150, -10, Rules())); // has 150 of the 200 in store
            Assert.Equal(0, MarketFeed.Spare(0, 500, 5, Rules()));
        }

        [Fact]
        public void TheMarketIsPaidOnlyWhenAsked()
        {
            var rules = Rules();
            Assert.Equal(0, MarketFeed.Price(1000, rules));
            rules.MarketFeedPrice = 0.5;
            Assert.Equal(500, MarketFeed.Price(1000, rules));
            Assert.Equal(0, MarketFeed.Price(-10, rules));
        }

        [Fact]
        public void OnlyWhatFitsIsTaken()
        {
            Assert.Equal(200, FoodDonation.Room(100, 300, Rules()));
            Assert.Equal(1, FoodDonation.Room(299.5, 300, Rules()));
            Assert.Equal(0, FoodDonation.Room(300, 300, Rules()));
            Assert.Equal(0, FoodDonation.Room(400, 300, Rules()));
            Assert.Equal(100, FoodDonation.Room(100, 300, Rules(perItem: 2)));
        }

        [Fact]
        public void AWishIsCutToWhatThePartyCarriesAndWhatFits()
        {
            int Carried(string id) => id == "grain" ? 50 : id == "fish" ? 10 : 0;
            var wish = new[] { new FoodGift("grain", 40), new FoodGift("grain", 40), new FoodGift("cheese", 5), new FoodGift("fish", 10) };
            var given = FoodDonation.Accept(wish, Carried, 55);
            Assert.Equal(new[] { "grain", "grain", "fish" }, given.Select(each => each.ItemId));
            Assert.Equal(new[] { 40, 10, 5 }, given.Select(each => each.Count));
            Assert.Empty(FoodDonation.Accept(wish, Carried, 0));
            Assert.Empty(FoodDonation.Accept(null, Carried, 10));
        }

        [Fact]
        public void TheBiggestHeapsGiveFirst()
        {
            Assert.Equal(new[] { 10, 5 }, FoodDonation.Fill(new[] { 10, 5 }, 100));
            var give = FoodDonation.Fill(new[] { 100, 10, 0 }, 50);
            Assert.Equal(new[] { 50, 0, 0 }, give);
            give = FoodDonation.Fill(new[] { 100, 90, 5 }, 101);
            Assert.Equal(101, give.Sum());
            Assert.Equal(0, give[2]);
            Assert.InRange(100 - give[0] - (90 - give[1]), -1, 1);
            Assert.Equal(new[] { 0, 0 }, FoodDonation.Fill(new[] { 10, 5 }, 0));
        }

        [Fact]
        public void EveryFillAddsUpToWhatFits()
        {
            for (var room = 0; room <= 40; room++)
            {
                var carried = new[] { 7, 0, 13, 13, 1 };
                var give = FoodDonation.Fill(carried, room);
                Assert.Equal(System.Math.Min(room, 34), give.Sum());
                for (var i = 0; i < give.Length; i++) Assert.InRange(give[i], 0, carried[i]);
            }
        }

        [Fact]
        public void RequestsSurviveTheTripAndStayShort()
        {
            var gifts = Enumerable.Range(0, 30).Select(i => new FoodGift("some_kind_of_food_" + i, i + 1)).ToList();
            var bodies = FoodDonation.Write(gifts);
            Assert.True(bodies.Count > 1);
            Assert.All(bodies, body => Assert.True(body.Length <= 120));
            var read = new List<FoodGift>();
            foreach (var body in bodies) read.AddRange(FoodDonation.Read(body));
            Assert.Equal(gifts, read);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("grain")]
        [InlineData("=5")]
        [InlineData("grain=-5;fish=0;meat=x;oil=99999999999")]
        public void UnreadableRequestsGiveNothing(string body) => Assert.Empty(FoodDonation.Read(body));
    }
}
