using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Towns;
using Xunit;

namespace ScarcityAndSteel.Tests.Towns
{
    public class TradeAdviceTests
    {
        private static MarketGood Good(string id, int price, int stock = 20, string name = null)
            => new MarketGood { ItemId = id, Name = name ?? id, BuyPrice = price, Stock = stock };

        private static RumouredPrice Heard(string id, string town, int sellPrice, double daysOld = 1)
            => new RumouredPrice { ItemId = id, TownId = town, TownName = town.ToUpperInvariant(), SellPrice = sellPrice, DaysOld = daysOld };

        [Theory]
        [InlineData(0, 0, 3)]
        [InlineData(24, 0, 3)]
        [InlineData(25, 1, 5)]
        [InlineData(60, 2, 7)]
        [InlineData(75, 3, 9)]
        [InlineData(100, 4, 11)]
        [InlineData(300, 4, 11)]
        public void Detail_adds_a_tier_and_two_rows_every_step(int skill, int tier, int rows)
        {
            var detail = TradeAdvice.Detail(skill, 25, 3);
            Assert.Equal(tier, detail.Tier);
            Assert.Equal(rows, detail.Rows);
        }

        [Fact]
        public void Detail_step_zero_shows_everything_and_rows_are_capped()
        {
            var all = TradeAdvice.Detail(0, 0, 3);
            Assert.Equal(TradeAdvice.MaxTier, all.Tier);
            Assert.True(all.ProfitEach && all.Quantity && all.SecondTown && all.AgeAndTravel);
            Assert.Equal(TradeAdvice.MaxRows, TradeAdvice.Detail(1000, 25, 12).Rows);
            Assert.Equal(1, TradeAdvice.Detail(0, 25, 0).Rows);
            var none = TradeAdvice.Detail(0, 25, 3);
            Assert.False(none.ProfitEach || none.Quantity || none.SecondTown || none.AgeAndTravel);
        }

        [Fact]
        public void Rank_uses_the_best_other_town_and_skips_goods_that_sell_for_less()
        {
            var goods = new[] { Good("grain", 10), Good("wine", 50), Good("velvet", 300) };
            var rumours = new[]
            {
                Heard("grain", "a", 25), Heard("grain", "b", 30),
                Heard("wine", "a", 45), // sells for less than here: no tip
                Heard("velvet", "here", 900), // this town's own price does not count
                Heard("velvet", "c", 320),
            };
            var tips = TradeAdvice.Rank(goods, rumours, "here", 100000, 10);
            Assert.Equal(new[] { "grain", "velvet" }, tips.Select(t => t.ItemId).OrderBy(x => x));
            var grain = tips.Single(t => t.ItemId == "grain");
            Assert.Equal("b", grain.Best.TownId);
            Assert.Equal(20, grain.ProfitEach);
            Assert.Equal("a", grain.Second.TownId);
            Assert.Equal(15, grain.SecondProfitEach);
            var velvet = tips.Single(t => t.ItemId == "velvet");
            Assert.Equal("c", velvet.Best.TownId);
            Assert.Null(velvet.Second);
        }

        [Fact]
        public void Rank_orders_by_profit_on_what_the_player_can_afford()
        {
            // 1000 gold: grain (cost 10, +20 each, 50 in stock) makes +1000 on 50; velvet (cost 300, +200 each) +600 on 3.
            var goods = new[] { Good("velvet", 300, 10), Good("grain", 10, 50) };
            var rumours = new[] { Heard("velvet", "a", 500), Heard("grain", "a", 30) };
            var tips = TradeAdvice.Rank(goods, rumours, "here", 1000, 10);
            Assert.Equal(new[] { "grain", "velvet" }, tips.Select(t => t.ItemId));
            Assert.Equal(50, tips[0].Affordable);
            Assert.Equal(1000, tips[0].Total);
            Assert.Equal(3, tips[1].Affordable);
            Assert.Equal(600, tips[1].Total);

            // Without money every total is 0: profit per item decides.
            var broke = TradeAdvice.Rank(goods, rumours, "here", 0, 10);
            Assert.Equal(new[] { "velvet", "grain" }, broke.Select(t => t.ItemId));
            Assert.All(broke, t => Assert.Equal(0, t.Affordable));
        }

        [Fact]
        public void Rank_takes_each_towns_newest_rumour_and_limits_the_rows()
        {
            var goods = Enumerable.Range(0, 8).Select(i => Good("g" + i, 10)).ToList();
            var rumours = new List<RumouredPrice>();
            for (var i = 0; i < 8; i++) rumours.Add(Heard("g" + i, "a", 20 + i));
            // An older, higher price from the same town is replaced by the newer one.
            rumours.Add(Heard("g0", "a", 999, daysOld: 5));
            rumours.Add(Heard("g0", "a", 11, daysOld: 0.5));
            var tips = TradeAdvice.Rank(goods, rumours, "here", 1000, 3);
            Assert.Equal(3, tips.Count);
            Assert.Equal(new[] { "g7", "g6", "g5" }, tips.Select(t => t.ItemId));
            var all = TradeAdvice.Rank(goods, rumours, "here", 1000, 12);
            Assert.Equal(1, all.Single(t => t.ItemId == "g0").ProfitEach);
        }

        [Fact]
        public void Rank_ignores_bad_entries_and_merges_a_good_listed_twice()
        {
            var goods = new[] { Good("grain", 12), Good("grain", 10, 5), Good("free", 0), Good("gone", 10, 0), null };
            var rumours = new[]
            {
                Heard("grain", "a", 30), Heard("free", "a", 30), Heard("gone", "a", 30), null,
                new RumouredPrice { ItemId = "grain", TownId = "", SellPrice = 99 },
                new RumouredPrice { ItemId = "grain", TownId = "b", SellPrice = 0 },
            };
            var tips = TradeAdvice.Rank(goods, rumours, "here", 1000, 10);
            var grain = Assert.Single(tips);
            Assert.Equal(10, grain.BuyPrice);
            Assert.Equal(5, grain.Stock);
            Assert.Equal(20, grain.ProfitEach);
            Assert.Empty(TradeAdvice.Rank(goods, null, "here", 1000, 10));
            Assert.Empty(TradeAdvice.Rank(null, rumours, "here", 1000, 10));
        }

        [Fact]
        public void TownsHeard_counts_other_towns_once()
        {
            var rumours = new[] { Heard("a", "x", 5), Heard("b", "x", 5), Heard("a", "y", 5), Heard("a", "here", 5) };
            Assert.Equal(2, TradeAdvice.TownsHeard(rumours, "here"));
            Assert.Equal(0, TradeAdvice.TownsHeard(null, "here"));
        }

        [Fact]
        public void Lines_show_more_with_each_tier()
        {
            var tip = new TradeTip
            {
                ItemId = "velvet", Name = "Velvet", BuyPrice = 120, Stock = 20,
                Best = Heard("velvet", "danustica", 165, 3.4), ProfitEach = 45,
                Second = Heard("velvet", "lageta", 150), SecondProfitEach = 30,
                Affordable = 12, Total = 540, TravelHours = 36,
            };
            Assert.Equal("Velvet: sell in DANUSTICA", TradeAdvice.RowName(tip));

            var t0 = TradeAdvice.Detail(0, 25, 3);
            Assert.Equal("Sells for more there than it costs here.", TradeAdvice.ProfitLine(tip, t0));
            Assert.Null(TradeAdvice.QuantityLine(tip, t0));
            Assert.Null(TradeAdvice.SecondLine(tip, t0));
            Assert.Null(TradeAdvice.AgeLine(tip, t0));

            var t4 = TradeAdvice.Detail(100, 25, 3);
            Assert.Equal("+45 each: buy for 120, sell for 165.", TradeAdvice.ProfitLine(tip, t4));
            Assert.Equal("You can afford 12 of 20: about +540 in all.", TradeAdvice.QuantityLine(tip, t4));
            Assert.Equal("Also LAGETA: +30 each.", TradeAdvice.SecondLine(tip, t4));
            Assert.Equal("Heard 3 days ago, about 1.5 days away.", TradeAdvice.AgeLine(tip, t4));

            tip.Affordable = 20;
            Assert.Equal("You can afford all 20: about +540 in all.", TradeAdvice.QuantityLine(tip, t4));
            tip.Affordable = 0;
            Assert.Equal("You cannot afford one yet (20 on sale).", TradeAdvice.QuantityLine(tip, t4));
            tip.Second = null;
            Assert.Equal("No second town pays more.", TradeAdvice.SecondLine(tip, t4));
            tip.TravelHours = -1;
            tip.Best.DaysOld = 0.2;
            Assert.Equal("Heard today.", TradeAdvice.AgeLine(tip, t4));
        }

        [Fact]
        public void Big_numbers_get_thousands_separators()
        {
            var tip = new TradeTip { Name = "Jewelry", BuyPrice = 1200, Stock = 4, Best = Heard("j", "a", 2450), ProfitEach = 1250, Affordable = 4, Total = 5000 };
            var all = TradeAdvice.Detail(0, 0, 3);
            Assert.Equal("+1,250 each: buy for 1,200, sell for 2,450.", TradeAdvice.ProfitLine(tip, all));
            Assert.Equal("You can afford all 4: about +5,000 in all.", TradeAdvice.QuantityLine(tip, all));
        }

        [Fact]
        public void Summary_says_what_the_tips_are_made_of()
        {
            Assert.StartsWith("Trade 40. You have heard no prices from other towns yet.", TradeAdvice.Summary(40, 0, 0));
            Assert.Equal("Trade 40. Nothing here sells for more in the 1 other town you have heard prices from.", TradeAdvice.Summary(40, 1, 0));
            Assert.Equal("Trade 40. Best buys here, by the prices you heard in 3 other towns.", TradeAdvice.Summary(40, 3, 5));
            var hint = TradeAdvice.Hint(TradeAdvice.Detail(40, 25, 3), 25, 3);
            Assert.Contains("Trade 50: how many you can afford", hint);
            Assert.Contains("Any skill: the best 3 goods", hint);
        }
    }
}
