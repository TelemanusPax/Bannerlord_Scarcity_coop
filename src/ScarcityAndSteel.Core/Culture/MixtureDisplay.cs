using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Culture
{
    /// <summary>Short text for the settlement nameplate: the current mixture and how much it moved today.</summary>
    public static class MixtureDisplay
    {
        /// <summary>
        /// For example "Vla 62% Emp 38%, moved 0.4% today". Empty when the settlement is (nearly) of one culture and
        /// did not move noticeably, so unmixed settlements keep their plain name.
        /// </summary>
        /// <param name="entry">The settlement's mixture.</param>
        /// <param name="shortName">Culture id to a short display name (e.g. "Vla").</param>
        /// <param name="maxCultures">At most this many cultures are listed (largest first).</param>
        /// <param name="minShownParts">Cultures below this many parts per million are not listed.</param>
        /// <param name="mixedBelowParts">The mixture is shown when the leading culture has fewer parts than this.</param>
        /// <param name="movedShownParts">The day's movement is shown from this many parts per million.</param>
        public static string Describe(MixtureEntry entry, Func<string, string> shortName, int maxCultures, int minShownParts,
            int mixedBelowParts, int movedShownParts)
        {
            if (entry == null || entry.Parts.Count == 0) return string.Empty;
            var leader = entry.Leader();
            var mixed = entry.PartsOf(leader) < mixedBelowParts;
            var moved = entry.MovedToday >= Math.Max(1, movedShownParts);
            if (!mixed && !moved) return string.Empty;

            var ordered = new List<KeyValuePair<string, int>>(entry.Parts);
            ordered.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : string.CompareOrdinal(a.Key, b.Key));
            var sb = new StringBuilder();
            var listed = 0;
            foreach (var kv in ordered)
            {
                if (listed >= Math.Max(1, maxCultures)) break;
                if (listed > 0 && kv.Value < minShownParts) break;
                if (listed > 0) sb.Append(' ');
                var name = shortName?.Invoke(kv.Key);
                sb.Append(string.IsNullOrEmpty(name) ? kv.Key : name).Append(' ').Append(Percent(kv.Value)).Append('%');
                listed++;
            }

            if (moved)
            {
                sb.Append(", moved ").Append((entry.MovedToday / 10000d).ToString("0.0", CultureInfo.InvariantCulture)).Append("% today");
            }

            return sb.ToString();
        }

        /// <summary>Whole percent, rounded half up, never showing 0% or 100% for a share that is neither.</summary>
        public static int Percent(int parts)
        {
            if (parts <= 0) return 0;
            if (parts >= CultureDrift.Million) return 100;
            var p = (int)((parts + 5000L) / 10000L);
            if (p == 0) return 1;
            if (p == 100) return 99;
            return p;
        }

        /// <summary>First three letters of a display name, e.g. "Vlandia" to "Vla".</summary>
        public static string Abbreviate(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            name = name.Trim();
            return name.Length <= 3 ? name : name.Substring(0, 3);
        }
    }

    /// <summary>The fading conquest penalty (spec section 9).</summary>
    public static class CultureLoyalty
    {
        /// <summary>
        /// Daily loyalty effect of culture: the vanilla owner-culture penalty scaled by the part of the settlement that
        /// is not yet of the realm's culture. A newly taken settlement (realm share 0) pays the full penalty; it
        /// falls a little each day as the realm's share grows and does not jump when the leading culture flips. The
        /// owner's birth culture plays no part.
        /// </summary>
        public static double Penalty(double fullPenalty, double realmShare, double multiplier)
        {
            if (double.IsNaN(realmShare)) realmShare = 0;
            if (realmShare < 0) realmShare = 0;
            if (realmShare > 1) realmShare = 1;
            return fullPenalty * multiplier * (1 - realmShare);
        }
    }
}
