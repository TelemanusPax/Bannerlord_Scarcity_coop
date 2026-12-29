using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Food
{
    /// <summary>
    /// The players' own towns and castles take grain and fish from the market before they starve (DECISIONS FD7). Pure:
    /// how much food is needed, and which goods cover it.
    /// </summary>
    public static class MarketFeed
    {
        /// <summary>
        /// Food to fetch from the market today: nothing while the stocks last <see cref="FoodRules.MarketFeedBelowDays"/>
        /// days or grow; else enough to last <see cref="FoodRules.MarketFeedKeepDays"/> days. Empty stores that no longer
        /// shrink get one day's eating, so the settlement stops starving. Never more than fits in the stores.
        /// </summary>
        public static double Need(double stocks, double change, double limit, double dailyEating, FoodRules r)
        {
            if (!Finite(stocks) || !Finite(change) || !Finite(limit)) return 0;
            stocks = Math.Max(0, stocks);
            double target;
            if (change < 0)
            {
                if (stocks > 0 && FoodMath.DaysLeft(stocks, change) >= r.MarketFeedBelowDays) return 0;
                target = -change * Math.Max(Math.Max(1, r.MarketFeedKeepDays), r.MarketFeedBelowDays);
            }
            else
            {
                if (stocks > 0) return 0;
                target = Finite(dailyEating) ? Math.Max(1, dailyEating) : 1;
            }

            return Math.Max(0, Math.Min(target, limit) - stocks);
        }

        /// <summary>
        /// What a town's market can spare for one of its clan's castles: everything, once the town itself doesn't need it.
        /// The town's own need for its <see cref="FoodRules.MarketFeedKeepDays"/> days is kept back.
        /// </summary>
        public static int Spare(int goods, double townStocks, double townChange, FoodRules r)
        {
            if (goods <= 0) return 0;
            if (townChange >= 0 || !Finite(townChange)) return goods;
            var keep = Math.Max(0, -townChange * r.MarketFeedKeepDays - Math.Max(0, townStocks));
            return Math.Max(0, goods - (int)Math.Ceiling(Math.Min(int.MaxValue / 2, keep / PerItem(r))));
        }

        /// <summary>
        /// How many of each stack to take for <paramref name="need"/> food, in the order given (grain before fish), rounded
        /// up to whole goods.
        /// </summary>
        public static int[] Take(double need, IReadOnlyList<int> stacks, FoodRules r)
        {
            var taken = new int[stacks?.Count ?? 0];
            if (!Finite(need) || need <= 0) return taken;
            var left = (int)Math.Min(int.MaxValue / 2, Math.Ceiling(need / PerItem(r) - 1e-6));
            for (var i = 0; i < taken.Length && left > 0; i++)
            {
                taken[i] = Math.Min(left, Math.Max(0, stacks[i]));
                left -= taken[i];
            }

            return taken;
        }

        /// <summary>
        /// Whether food that came in ends a famine in the eyes of the townspeople: the stores were as good as empty (less than a
        /// day) and now last <see cref="FoodRules.ReliefCalmDays"/> days, or no longer shrink.
        /// </summary>
        public static bool Calms(double before, double after, double change, FoodRules r)
        {
            if (r.ReliefCalmDays <= 0 || !Finite(before) || !Finite(after) || !Finite(change) || after <= 0 || after <= before) return false;
            if (change >= 0) return before <= 0;
            return (before <= 0 || FoodMath.DaysLeft(before, change) < 1) && FoodMath.DaysLeft(after, change) >= r.ReliefCalmDays;
        }

        /// <summary>What the owner pays the market for goods worth <paramref name="value"/>.</summary>
        public static int Price(double value, FoodRules r)
            => !Finite(value) || value <= 0 || r.MarketFeedPrice <= 0 ? 0 : (int)Math.Min(int.MaxValue / 2, Math.Round(value * r.MarketFeedPrice));

        internal static double PerItem(FoodRules r) => Math.Max(0.01, r.FoodPerItem);

        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>One kind of food in a party's baggage and how much of it to give.</summary>
    public struct FoodGift
    {
        public string ItemId;
        public int Count;

        public FoodGift(string itemId, int count)
        {
            ItemId = itemId;
            Count = count;
        }
    }

    /// <summary>Food a player gives from the party's baggage to a town's or castle's stores (DECISIONS FD6). Pure.</summary>
    public static class FoodDonation
    {
        /// <summary>Whole goods that still fit in the stores; what doesn't fit stays with the party.</summary>
        public static int Room(double stocks, double limit, FoodRules r)
        {
            if (!MarketFeed.Finite(stocks) || !MarketFeed.Finite(limit)) return 0;
            var free = limit - Math.Max(0, stocks);
            return free <= 0 ? 0 : (int)Math.Min(int.MaxValue / 2, Math.Ceiling(free / MarketFeed.PerItem(r) - 1e-6));
        }

        /// <summary>Cuts a wish down to what the party has and what fits, kind by kind in the order given.</summary>
        public static List<FoodGift> Accept(IEnumerable<FoodGift> wish, Func<string, int> carried, int room)
        {
            var result = new List<FoodGift>();
            var used = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var gift in wish ?? Array.Empty<FoodGift>())
            {
                if (room <= 0) break;
                if (string.IsNullOrEmpty(gift.ItemId) || gift.Count <= 0) continue;
                used.TryGetValue(gift.ItemId, out var already);
                var count = Math.Min(room, Math.Min(gift.Count, Math.Max(0, carried(gift.ItemId) - already)));
                if (count <= 0) continue;
                used[gift.ItemId] = already + count;
                room -= count;
                result.Add(new FoodGift(gift.ItemId, count));
            }

            return result;
        }

        /// <summary>
        /// The most even way to fill <paramref name="room"/>: the party keeps some of every kind (variety keeps its morale
        /// up), so the biggest heaps give first.
        /// </summary>
        public static int[] Fill(IReadOnlyList<int> carried, int room)
        {
            var give = new int[carried?.Count ?? 0];
            if (room <= 0 || give.Length == 0) return give;
            long total = 0;
            var top = 0;
            foreach (var count in carried)
            {
                total += Math.Max(0, count);
                top = Math.Max(top, count);
            }

            if (total <= room)
            {
                for (var i = 0; i < give.Length; i++) give[i] = Math.Max(0, carried[i]);
                return give;
            }

            // The lowest level every heap can be cut down to without giving more than fits.
            int low = 0, high = top;
            while (low < high)
            {
                var middle = low + (high - low) / 2;
                long over = 0;
                foreach (var count in carried) over += Math.Max(0, count - middle);
                if (over <= room) high = middle;
                else low = middle + 1;
            }

            var left = room;
            for (var i = 0; i < give.Length; i++)
            {
                give[i] = Math.Max(0, carried[i] - low);
                left -= give[i];
            }

            for (var i = 0; i < give.Length && left > 0; i++)
            {
                if (carried[i] - give[i] <= 0 || carried[i] < low) continue;
                give[i]++;
                left--;
            }

            return give;
        }

        /// <summary>
        /// The request bodies "grain=120;fish=4", each at most <paramref name="maxLength"/> characters (a request must fit
        /// in one chat line).
        /// </summary>
        public static List<string> Write(IEnumerable<FoodGift> gifts, int maxLength = 120)
        {
            var bodies = new List<string>();
            var text = new StringBuilder();
            foreach (var gift in gifts ?? Array.Empty<FoodGift>())
            {
                if (string.IsNullOrEmpty(gift.ItemId) || gift.Count <= 0 || gift.ItemId.IndexOfAny(new[] { '=', ';' }) >= 0) continue;
                var part = gift.ItemId + "=" + gift.Count.ToString(CultureInfo.InvariantCulture);
                if (text.Length > 0 && text.Length + 1 + part.Length > maxLength)
                {
                    bodies.Add(text.ToString());
                    text.Clear();
                }

                if (text.Length > 0) text.Append(';');
                text.Append(part);
            }

            if (text.Length > 0) bodies.Add(text.ToString());
            return bodies;
        }

        /// <summary>Reads a request body; parts that make no sense are left out.</summary>
        public static List<FoodGift> Read(string body)
        {
            var gifts = new List<FoodGift>();
            foreach (var part in (body ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var at = part.IndexOf('=');
                if (at <= 0) continue;
                if (!int.TryParse(part.Substring(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count <= 0) continue;
                gifts.Add(new FoodGift(part.Substring(0, at), count));
            }

            return gifts;
        }
    }
}
