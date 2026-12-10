using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Core.Ammunition
{
    /// <summary>
    /// The fraction of a supply each player's party has used but not yet paid with a whole supply
    /// (<see cref="AmmoSupply.SuppliesToRemoveWithDebt"/>), by party id. Saved as one line, "id=0.25;id2=0.6", sorted
    /// by id so the same table always gives the same text. Values are kept in (0, 1); anything else is dropped. A save
    /// from the time of crates of five loads keeps its fractions: a fraction of a crate counts as that fraction of a
    /// supply, as every old crate counts as one supply.
    /// </summary>
    public sealed class AmmoDebts
    {
        private readonly Dictionary<string, double> _owed = new Dictionary<string, double>(StringComparer.Ordinal);

        public int Count => _owed.Count;

        public double Get(string partyId)
        {
            return partyId != null && _owed.TryGetValue(partyId, out var value) ? value : 0;
        }

        public void Set(string partyId, double owed)
        {
            if (!IsValidId(partyId)) return;
            if (double.IsNaN(owed) || owed <= 1e-9 || owed >= 1) _owed.Remove(partyId);
            else _owed[partyId] = owed;
        }

        public string Serialize()
        {
            var sb = new StringBuilder();
            foreach (var pair in _owed.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(pair.Key).Append('=').Append(pair.Value.ToString("R", CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Reads <see cref="Serialize"/>'s text. Null or empty gives an empty table. Entries that cannot be read are
        /// skipped and reported in <paramref name="problem"/> (null when everything was read).
        /// </summary>
        public static AmmoDebts Parse(string text, out string problem)
        {
            problem = null;
            var debts = new AmmoDebts();
            if (string.IsNullOrEmpty(text)) return debts;
            var bad = 0;
            foreach (var entry in text.Split(';'))
            {
                if (entry.Length == 0) continue;
                var eq = entry.IndexOf('=');
                if (eq <= 0 || !double.TryParse(entry.Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ||
                    double.IsNaN(value) || value < 0 || value >= 1)
                {
                    bad++;
                    continue;
                }

                debts.Set(entry.Substring(0, eq), value);
            }

            if (bad > 0) problem = bad + " unreadable entr" + (bad == 1 ? "y" : "ies");
            return debts;
        }

        private static bool IsValidId(string id)
        {
            return !string.IsNullOrEmpty(id) && id.IndexOf(';') < 0 && id.IndexOf('=') < 0;
        }
    }
}
