using System;
using System.Collections.Generic;
using System.Linq;

namespace ScarcityAndSteel.Core.Ammunition
{
    /// <summary>
    /// The co-op players' heroes whose parties have had the player's starting supplies, by hero id. Saved as one line,
    /// "id;id2", sorted so the same set always gives the same text. Ids containing ';' can't be stored and are left
    /// out (such a player would get the supplies again after a load).
    /// </summary>
    public sealed class StartSupplied
    {
        private readonly HashSet<string> _ids = new HashSet<string>(StringComparer.Ordinal);

        public int Count => _ids.Count;

        public bool Contains(string heroId) => heroId != null && _ids.Contains(heroId);

        /// <summary>Records the hero; false when it was already recorded or the id can't be stored.</summary>
        public bool Add(string heroId)
        {
            return IsValidId(heroId) && _ids.Add(heroId);
        }

        public string Serialize()
        {
            return string.Join(";", _ids.OrderBy(id => id, StringComparer.Ordinal));
        }

        /// <summary>Reads <see cref="Serialize"/>'s text; null or empty gives an empty set, empty entries are skipped.</summary>
        public static StartSupplied Parse(string text)
        {
            var set = new StartSupplied();
            if (string.IsNullOrEmpty(text)) return set;
            foreach (var id in text.Split(';'))
            {
                if (id.Length > 0) set.Add(id);
            }

            return set;
        }

        private static bool IsValidId(string id)
        {
            return !string.IsNullOrEmpty(id) && id.IndexOf(';') < 0;
        }
    }
}
