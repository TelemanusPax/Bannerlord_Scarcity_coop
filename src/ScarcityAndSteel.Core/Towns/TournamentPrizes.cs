using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Towns
{
    /// <summary>The kinds of tournament prize: the three a tournament awards, and everything else in the game's pool.</summary>
    public enum PrizeClass
    {
        Other = 0,
        Armour = 1,
        Weapon = 2,
        Standard = 3
    }

    /// <summary>One item of the game's tournament prize pool.</summary>
    public struct PrizeCandidate
    {
        public string Id;
        public int Value;
        public PrizeClass Class;

        public PrizeCandidate(string id, int value, PrizeClass prizeClass)
        {
            Id = id;
            Value = value;
            Class = prizeClass;
        }
    }

    /// <summary>
    /// Three prizes per tournament (DECISIONS TW14): an armour piece, a weapon and a standard, all from the pool the game
    /// drew its own prize from. The game picks its prize from that pool sorted by value, in a window that rises with
    /// the number of lords taking part; the prize's position in the sorted pool (<see cref="Percentile"/>) carries that
    /// over, and each class gets the item at about the same position in its own sorted list (<see cref="Pick"/>), in a
    /// window a quarter of the list wide as the game's own, with the item inside the window chosen by a hash of the
    /// town and the game's prize. So the set is a pure function of data every co-op machine has (the town, the prize
    /// and the item list): the server and each player compute the same three items without exchanging anything.
    /// Integer and string arithmetic only.
    /// </summary>
    public static class TournamentPrizes
    {
        /// <summary>The classes a tournament awards, in display order.</summary>
        public static readonly PrizeClass[] Awarded = { PrizeClass.Armour, PrizeClass.Weapon, PrizeClass.Standard };

        /// <summary>
        /// Position of a prize in the pool sorted by value, from 0 (cheapest) to 1 (dearest). A prize missing from the
        /// pool is placed by its value. 0.5 for an empty pool.
        /// </summary>
        public static double Percentile(IReadOnlyList<PrizeCandidate> pool, string prizeId, int prizeValue)
        {
            if (pool == null || pool.Count == 0) return 0.5;
            var sorted = Sorted(pool, null);
            if (sorted.Count == 1) return 0.5;
            var index = sorted.FindIndex(c => string.Equals(c.Id, prizeId, StringComparison.Ordinal));
            if (index < 0)
            {
                var below = 0;
                foreach (var c in sorted)
                {
                    if (c.Value < prizeValue) below++;
                }

                return (double)below / sorted.Count;
            }

            return (double)index / (sorted.Count - 1);
        }

        /// <summary>
        /// The id of the item of <paramref name="prizeClass"/> at about <paramref name="percentile"/> in that class's
        /// part of the pool; null if the pool has none of that class.
        /// </summary>
        public static string Pick(IReadOnlyList<PrizeCandidate> pool, PrizeClass prizeClass, double percentile, string seed)
        {
            var list = Sorted(pool, prizeClass);
            if (list.Count == 0) return null;
            if (double.IsNaN(percentile)) percentile = 0.5;
            percentile = percentile < 0 ? 0 : percentile > 1 ? 1 : percentile;
            var n = list.Count;
            var window = Math.Max(1, n / 4);
            var centre = (int)Math.Round(percentile * (n - 1), MidpointRounding.AwayFromZero);
            var low = centre - window / 2;
            if (low > n - window) low = n - window;
            if (low < 0) low = 0;
            var offset = (int)(Hash(seed + "|" + (int)prizeClass) % (uint)window);
            return list[low + offset].Id;
        }

        /// <summary>
        /// The class the game's prize is replaced by when it is none of the three awarded (a horse, say): armour or a
        /// weapon, chosen by the seed so every machine agrees.
        /// </summary>
        public static PrizeClass ReplacementClass(string seed) => Hash(seed + "|replace") % 2 == 0 ? PrizeClass.Armour : PrizeClass.Weapon;

        /// <summary>The seed of a tournament's set: the town and the game's prize.</summary>
        public static string Seed(string townId, string prizeId) => (townId ?? string.Empty) + "|" + (prizeId ?? string.Empty);

        /// <summary>FNV-1a, 32 bits: the same on every machine and every run (string.GetHashCode is not).</summary>
        public static uint Hash(string text)
        {
            unchecked
            {
                var hash = 2166136261u;
                if (text != null)
                {
                    foreach (var ch in text)
                    {
                        hash = (hash ^ (byte)ch) * 16777619u;
                        hash = (hash ^ (byte)(ch >> 8)) * 16777619u;
                    }
                }

                return hash;
            }
        }

        /// <summary>Joins prize names as "A, B and C" ("A and B", "A").</summary>
        public static string JoinNames(IReadOnlyList<string> names)
        {
            var parts = new List<string>();
            if (names != null)
            {
                foreach (var name in names)
                {
                    if (!string.IsNullOrWhiteSpace(name)) parts.Add(name.Trim());
                }
            }

            if (parts.Count == 0) return string.Empty;
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        private static List<PrizeCandidate> Sorted(IReadOnlyList<PrizeCandidate> pool, PrizeClass? only)
        {
            var list = new List<PrizeCandidate>();
            if (pool == null) return list;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in pool)
            {
                if (c.Id == null || (only.HasValue && c.Class != only.Value) || !seen.Add(c.Id)) continue;
                list.Add(c);
            }

            list.Sort((a, b) => a.Value != b.Value ? a.Value.CompareTo(b.Value) : string.CompareOrdinal(a.Id, b.Id));
            return list;
        }
    }
}

namespace ScarcityAndSteel.Core.Towns
{
    /// <summary>Tournament betting (DECISIONS TW15).</summary>
    public static class TournamentBets
    {
        /// <summary>
        /// The game's maximum bet per round times the multiplier, rounded; the game's value when the multiplier is 1 or
        /// less, or invalid.
        /// </summary>
        public static int MaximumBet(int vanilla, double multiplier)
        {
            if (vanilla <= 0 || double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier <= 1) return vanilla;
            var value = System.Math.Round(vanilla * multiplier, System.MidpointRounding.AwayFromZero);
            return value >= int.MaxValue ? int.MaxValue : (int)value;
        }
    }
}
