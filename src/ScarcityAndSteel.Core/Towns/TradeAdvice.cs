using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ScarcityAndSteel.Core.Towns
{
    /// <summary>One good on sale in the town market the player is trading with (towns.trade_panel).</summary>
    public sealed class MarketGood
    {
        public string ItemId;
        public string Name;

        /// <summary>What one costs here now, as the trade screen shows it.</summary>
        public int BuyPrice;

        /// <summary>How many the market holds now.</summary>
        public int Stock;
    }

    /// <summary>
    /// One trade rumour the player has heard: what another town pays for a good, the line the game's own item tooltip
    /// shows under "Trade rumors".
    /// </summary>
    public sealed class RumouredPrice
    {
        public string ItemId;
        public string TownId;
        public string TownName;

        /// <summary>What that town pays for one.</summary>
        public int SellPrice;

        /// <summary>Days since the player heard it (a rumour lasts <see cref="TradeAdvice.RumourLifetimeDays"/> days).</summary>
        public double DaysOld;
    }

    /// <summary>How much the panel shows at the player's Trade skill (<see cref="TradeAdvice.Detail"/>).</summary>
    public struct TradeDetail
    {
        /// <summary>0 to <see cref="TradeAdvice.MaxTier"/>: one more kind of figure per tier.</summary>
        public int Tier;

        /// <summary>How many goods the panel lists at most.</summary>
        public int Rows;

        /// <summary>Tier 1: profit per item, with the buying and selling prices.</summary>
        public bool ProfitEach => Tier >= 1;

        /// <summary>Tier 2: how many the player can pay for, and the profit on all of them.</summary>
        public bool Quantity => Tier >= 2;

        /// <summary>Tier 3: the second-best town.</summary>
        public bool SecondTown => Tier >= 3;

        /// <summary>Tier 4: how old the price is and how far the town is.</summary>
        public bool AgeAndTravel => Tier >= 4;
    }

    /// <summary>One line of the panel: a good to buy here and the best town to sell it in.</summary>
    public sealed class TradeTip
    {
        public string ItemId;
        public string Name;
        public int BuyPrice;
        public int Stock;

        /// <summary>The town that pays most for it, by the rumours heard.</summary>
        public RumouredPrice Best;

        /// <summary>The next-best town that still pays more than the price here, or null.</summary>
        public RumouredPrice Second;

        public int ProfitEach;
        public int SecondProfitEach;

        /// <summary>How many the player can pay for now, up to the market's stock.</summary>
        public int Affordable;

        /// <summary><see cref="ProfitEach"/> times <see cref="Affordable"/>.</summary>
        public long Total;

        /// <summary>Hours of travel to <see cref="Best"/>'s town at the party's speed; negative when unknown or not asked for.</summary>
        public int TravelHours = -1;
    }

    /// <summary>
    /// Trade tips in a town market (towns.trade_panel): which goods on sale here sell for the most in another town. Only
    /// what the player already knows goes in: the prices on the trade screen and the trade rumours the game's item
    /// tooltips show (other towns' prices the player heard in the last 10 days). The panel adds no information, it only
    /// does the sums and sorts; the player's Trade skill decides how much of the working it shows (DECISIONS TW16). Pure.
    /// </summary>
    public static class TradeAdvice
    {
        /// <summary>The game's trade rumours last 10 days (TradeRumorsCampaignBehavior).</summary>
        public const double RumourLifetimeDays = 10;

        public const int MaxTier = 4;
        public const int RowsPerTier = 2;
        public const int MaxRows = 12;

        public const string PanelTitle = "Trade tips";
        public const string HideButton = "Hide";
        public const string ShowButton = "Show";

        /// <summary>
        /// The detail at <paramref name="tradeSkill"/>: one tier per <paramref name="skillStep"/> points of Trade (all of
        /// them when the step is 0 or less), and <paramref name="baseRows"/> goods plus <see cref="RowsPerTier"/> per tier.
        /// </summary>
        public static TradeDetail Detail(int tradeSkill, int skillStep, int baseRows)
        {
            var tier = skillStep <= 0 ? MaxTier : Math.Max(0, Math.Min(MaxTier, tradeSkill / skillStep));
            var rows = Math.Max(1, Math.Min(MaxRows, baseRows + RowsPerTier * tier));
            return new TradeDetail { Tier = tier, Rows = rows };
        }

        /// <summary>
        /// The goods worth carrying elsewhere, best first, at most <paramref name="rows"/>. A good counts when a town other
        /// than <paramref name="hereTownId"/> is rumoured to pay more than its price here; each town's newest rumour
        /// counts. Best first means the most profit on what the player can pay for (<paramref name="gold"/>, up to the
        /// stock), then the most profit per item, then the name.
        /// </summary>
        public static List<TradeTip> Rank(IEnumerable<MarketGood> goods, IEnumerable<RumouredPrice> rumours, string hereTownId, long gold, int rows)
        {
            var result = new List<TradeTip>();
            if (goods == null || rows <= 0) return result;
            var byItem = NewestByItemAndTown(rumours, hereTownId);
            if (byItem.Count == 0) return result;

            foreach (var good in Cheapest(goods))
            {
                if (!byItem.TryGetValue(good.ItemId, out var towns)) continue;
                var ordered = towns.Values
                    .OrderByDescending(r => r.SellPrice)
                    .ThenBy(r => r.DaysOld)
                    .ThenBy(r => r.TownName ?? r.TownId, StringComparer.Ordinal)
                    .ThenBy(r => r.TownId, StringComparer.Ordinal)
                    .ToList();
                var best = ordered[0];
                var profit = best.SellPrice - good.BuyPrice;
                if (profit <= 0) continue;
                var second = ordered.Skip(1).FirstOrDefault(r => r.SellPrice > good.BuyPrice);
                var affordable = gold <= 0 ? 0 : (int)Math.Min(good.Stock, gold / good.BuyPrice);
                result.Add(new TradeTip
                {
                    ItemId = good.ItemId,
                    Name = string.IsNullOrEmpty(good.Name) ? good.ItemId : good.Name,
                    BuyPrice = good.BuyPrice,
                    Stock = good.Stock,
                    Best = best,
                    Second = second,
                    ProfitEach = profit,
                    SecondProfitEach = second == null ? 0 : second.SellPrice - good.BuyPrice,
                    Affordable = affordable,
                    Total = (long)profit * affordable,
                });
            }

            return result
                .OrderByDescending(t => t.Total)
                .ThenByDescending(t => t.ProfitEach)
                .ThenBy(t => t.Name, StringComparer.Ordinal)
                .ThenBy(t => t.ItemId, StringComparer.Ordinal)
                .Take(rows)
                .ToList();
        }

        /// <summary>How many other towns the player has heard prices from (for the panel's summary).</summary>
        public static int TownsHeard(IEnumerable<RumouredPrice> rumours, string hereTownId)
        {
            var towns = new HashSet<string>(StringComparer.Ordinal);
            foreach (var rumour in rumours ?? Enumerable.Empty<RumouredPrice>())
            {
                if (Usable(rumour, hereTownId)) towns.Add(rumour.TownId);
            }

            return towns.Count;
        }

        private static bool Usable(RumouredPrice rumour, string hereTownId)
            => rumour != null && !string.IsNullOrEmpty(rumour.ItemId) && !string.IsNullOrEmpty(rumour.TownId) && rumour.SellPrice > 0
               && !string.Equals(rumour.TownId, hereTownId, StringComparison.Ordinal);

        private static Dictionary<string, Dictionary<string, RumouredPrice>> NewestByItemAndTown(IEnumerable<RumouredPrice> rumours, string hereTownId)
        {
            var byItem = new Dictionary<string, Dictionary<string, RumouredPrice>>(StringComparer.Ordinal);
            foreach (var rumour in rumours ?? Enumerable.Empty<RumouredPrice>())
            {
                if (!Usable(rumour, hereTownId)) continue;
                if (!byItem.TryGetValue(rumour.ItemId, out var towns))
                {
                    towns = new Dictionary<string, RumouredPrice>(StringComparer.Ordinal);
                    byItem[rumour.ItemId] = towns;
                }

                if (!towns.TryGetValue(rumour.TownId, out var known) || rumour.DaysOld < known.DaysOld) towns[rumour.TownId] = rumour;
            }

            return byItem;
        }

        /// <summary>One entry per good on sale (the cheapest when the market lists one twice), with a price and stock.</summary>
        private static IEnumerable<MarketGood> Cheapest(IEnumerable<MarketGood> goods)
        {
            var byId = new Dictionary<string, MarketGood>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var good in goods)
            {
                if (good == null || string.IsNullOrEmpty(good.ItemId) || good.BuyPrice <= 0 || good.Stock <= 0) continue;
                if (!byId.TryGetValue(good.ItemId, out var known))
                {
                    byId[good.ItemId] = good;
                    order.Add(good.ItemId);
                }
                else if (good.BuyPrice < known.BuyPrice)
                {
                    byId[good.ItemId] = good;
                }
            }

            return order.Select(id => byId[id]);
        }

        // ---- Wording ----

        /// <summary>The line under the title: the player's Trade and what the tips are made of.</summary>
        public static string Summary(int tradeSkill, int townsHeard, int tips)
        {
            var skill = "Trade " + tradeSkill.ToString(CultureInfo.InvariantCulture) + ". ";
            if (townsHeard <= 0)
                return skill + "You have heard no prices from other towns yet. Visit other towns: what you hear lasts "
                       + Number(RumourLifetimeDays) + " days.";
            var heard = townsHeard == 1 ? "1 other town" : Number(townsHeard) + " other towns";
            if (tips <= 0) return skill + "Nothing here sells for more in the " + heard + " you have heard prices from.";
            return skill + "Best buys here, by the prices you heard in " + heard + ".";
        }

        /// <summary>The title's tooltip: what each tier adds, at the skill it is reached.</summary>
        public static string Hint(TradeDetail detail, int skillStep, int baseRows)
        {
            var lines = new List<string>
            {
                "Sorts the goods on sale here by the profit you would make selling them in another town, using only what you already know: the prices on this screen and the trade rumours in the item tooltips.",
                string.Empty,
                "More Trade skill shows more of the working:",
                Tier(0, skillStep) + ": the best " + Number(Detail(0, skillStep, baseRows).Rows) + " goods and where to sell them",
                Tier(1, skillStep) + ": profit per item, with both prices",
                Tier(2, skillStep) + ": how many you can afford, and the profit on them",
                Tier(3, skillStep) + ": a second town",
                Tier(4, skillStep) + ": how old the price is and how far the town is",
                string.Empty,
                "Prices move as you buy and sell, so totals are estimates at today's prices.",
            };
            return string.Join("\n", lines);
        }

        private static string Tier(int tier, int skillStep)
            => tier == 0 || skillStep <= 0 ? (tier == 0 ? "Any skill" : "Always") : "Trade " + Number(tier * skillStep);

        /// <summary>The good and where to sell it: "Velvet: sell in Danustica".</summary>
        public static string RowName(TradeTip tip)
            => tip == null ? string.Empty : tip.Name + ": sell in " + TownName(tip.Best);

        /// <summary>Tier 0: "Sells for more there than it costs here."; from tier 1: "+45 each: buy for 120, sell for 165."</summary>
        public static string ProfitLine(TradeTip tip, TradeDetail detail)
        {
            if (tip == null) return string.Empty;
            if (!detail.ProfitEach) return "Sells for more there than it costs here.";
            return Signed(tip.ProfitEach) + " each: buy for " + Number(tip.BuyPrice) + ", sell for " + Number(tip.Best?.SellPrice ?? 0) + ".";
        }

        /// <summary>From tier 2: "You can afford 12 of 20: about +540 in all"; null below it.</summary>
        public static string QuantityLine(TradeTip tip, TradeDetail detail)
        {
            if (tip == null || !detail.Quantity) return null;
            if (tip.Affordable <= 0) return "You cannot afford one yet (" + Number(tip.Stock) + " on sale).";
            var of = tip.Affordable >= tip.Stock ? "all " + Number(tip.Stock) : Number(tip.Affordable) + " of " + Number(tip.Stock);
            return "You can afford " + of + ": about " + Signed(tip.Total) + " in all.";
        }

        /// <summary>From tier 3: "Also Lageta: +30 each." (or "No second town pays more."); null below it.</summary>
        public static string SecondLine(TradeTip tip, TradeDetail detail)
        {
            if (tip == null || !detail.SecondTown) return null;
            return tip.Second == null
                ? "No second town pays more."
                : "Also " + TownName(tip.Second) + ": " + Signed(tip.SecondProfitEach) + " each.";
        }

        /// <summary>Tier 4: "Heard 3 days ago, about 1.5 days away." (the first town's price and trip); null below it.</summary>
        public static string AgeLine(TradeTip tip, TradeDetail detail)
        {
            if (tip == null || !detail.AgeAndTravel || tip.Best == null) return null;
            var days = (int)Math.Floor(Math.Max(0, tip.Best.DaysOld));
            var heard = days <= 0 ? "Heard today" : days == 1 ? "Heard yesterday" : "Heard " + Number(days) + " days ago";
            var travel = ArenaList.TravelShort(tip.TravelHours);
            return travel == null ? heard + "." : heard + ", " + travel + " away.";
        }

        private static string TownName(RumouredPrice rumour)
            => rumour == null ? "?" : string.IsNullOrEmpty(rumour.TownName) ? rumour.TownId : rumour.TownName;

        private static string Number(double value) => value.ToString("0", CultureInfo.InvariantCulture);

        private static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        private static string Signed(long value) => (value >= 0 ? "+" : "-") + Number(Math.Abs(value));
    }
}
