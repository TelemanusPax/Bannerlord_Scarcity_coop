using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Culture
{
    /// <summary>What the notable rule needs to know about one notable.</summary>
    public readonly struct NotableView
    {
        public NotableView(string id, string culture, double power)
        {
            Id = id ?? string.Empty;
            Culture = culture;
            Power = power;
        }

        public string Id { get; }
        public string Culture { get; }
        public double Power { get; }
    }

    /// <summary>
    /// "The notables come over" (spec section 9). Each culture's fair number of notables is its share of the
    /// settlement times the number of notables. When the most under-represented culture is short by at least
    /// <c>threshold</c> notables, the least powerful notable of the most over-represented culture adopts it. At most
    /// one notable changes per settlement per day, so they come over one by one, least powerful first; on a frontier
    /// where the new culture never gets far, the threshold is never reached and the old families keep their ways.
    /// A threshold above 0.5 gives hysteresis, so a share hovering around a boundary does not flip a notable back
    /// and forth.
    /// </summary>
    public static class NotableConversion
    {
        /// <summary>
        /// Index of the notable that adopts <paramref name="newCulture"/> today, or -1 for none. Depends only on the
        /// arguments (ties are broken by culture and notable id), so every machine picks the same notable.
        /// </summary>
        public static int Choose(IReadOnlyList<NotableView> notables, MixtureEntry mixture, double threshold, out string newCulture)
        {
            newCulture = null;
            if (notables == null || mixture == null || notables.Count == 0 || mixture.Parts.Count == 0) return -1;

            var count = notables.Count;
            var have = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (var n in notables)
            {
                if (string.IsNullOrEmpty(n.Culture)) continue;
                have.TryGetValue(n.Culture, out var h);
                have[n.Culture] = h + 1;
            }

            // Most under-represented culture of the mixture.
            string shortCulture = null;
            var shortBy = double.NegativeInfinity;
            var shortParts = -1;
            foreach (var kv in mixture.Parts)
            {
                have.TryGetValue(kv.Key, out var h);
                var gap = kv.Value / (double)CultureDrift.Million * count - h;
                if (gap > shortBy || (gap == shortBy && kv.Value > shortParts))
                {
                    shortCulture = kv.Key;
                    shortBy = gap;
                    shortParts = kv.Value;
                }
            }

            if (shortCulture == null || shortBy < threshold) return -1;

            // Most over-represented culture among the notables (cultures outside the mixture are wholly surplus).
            string surplusCulture = null;
            var surplusBy = double.NegativeInfinity;
            foreach (var kv in have)
            {
                if (string.Equals(kv.Key, shortCulture, StringComparison.Ordinal)) continue;
                var excess = kv.Value - mixture.PartsOf(kv.Key) / (double)CultureDrift.Million * count;
                if (excess > surplusBy)
                {
                    surplusCulture = kv.Key;
                    surplusBy = excess;
                }
            }

            if (surplusCulture == null || !(surplusBy > 0)) return -1;

            var pick = -1;
            for (var i = 0; i < count; i++)
            {
                if (!string.Equals(notables[i].Culture, surplusCulture, StringComparison.Ordinal)) continue;
                if (pick < 0 || notables[i].Power < notables[pick].Power ||
                    (notables[i].Power == notables[pick].Power && string.CompareOrdinal(notables[i].Id, notables[pick].Id) < 0))
                {
                    pick = i;
                }
            }

            if (pick >= 0) newCulture = shortCulture;
            return pick;
        }
    }
}
