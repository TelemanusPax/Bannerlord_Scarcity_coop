using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// The refill window's state (<see cref="RefillWindow"/>): per notable (hero StringId) a sorted list of due days,
    /// one per empty volunteer slot being timed. A list, not per-slot timers: the game reorders a notable's recruits
    /// after a fill, and which empty slot refills first doesn't matter for the window.
    /// <para>Once a day, before the game's daily volunteer update, <see cref="Reconcile"/> makes the list as long as
    /// the notable's empty slots (a newly empty slot gets a due day in the window from today; when there are fewer
    /// empty slots than due days, the earliest due days go) and says how many slots may fill today (due days up to
    /// today). The game's fill rolls then <see cref="TryConsume"/> one due day per filled slot; a due day consumed
    /// without a fill is put back with <see cref="Refund"/>.</para>
    /// Serialised to one string for the save (<c>v1;heroId|day,day;...</c>, whole campaign day numbers). Thread-safe.
    /// </summary>
    public sealed class RefillSchedule
    {
        private const string Header = "v1";
        private const char EntrySeparator = ';';
        private const char FieldSeparator = '|';
        private const char DaySeparator = ',';
        private const int MaxIdLength = 200;

        /// <summary>A notable never has more due days than this (absurd saved data is cut).</summary>
        public const int MaxDueDaysPerNotable = 1000;

        private readonly object _gate = new object();
        private readonly Dictionary<string, List<int>> _due = new Dictionary<string, List<int>>(StringComparer.Ordinal);

        /// <summary>Notables with at least one due day.</summary>
        public int Count
        {
            get
            {
                lock (_gate) return _due.Count;
            }
        }

        /// <summary>Due days over all notables (empty slots being timed).</summary>
        public int TotalDue
        {
            get
            {
                lock (_gate)
                {
                    var total = 0;
                    foreach (var list in _due.Values) total += list.Count;
                    return total;
                }
            }
        }

        /// <summary>True when the notable has an empty slot being timed.</summary>
        public bool Has(string heroId)
        {
            lock (_gate) return heroId != null && _due.ContainsKey(heroId);
        }

        /// <summary>A copy of the notable's due days, earliest first (empty if none).</summary>
        public List<int> DueDays(string heroId)
        {
            lock (_gate)
                return heroId != null && _due.TryGetValue(heroId, out var list) ? new List<int>(list) : new List<int>();
        }

        /// <summary>
        /// Makes the notable's list as long as <paramref name="emptySlots"/>: each missing entry gets the due day
        /// <paramref name="today"/> + <paramref name="nextDelay"/>() (asked once per new entry, so nothing is drawn when
        /// no slot newly emptied), and surplus entries go, earliest first. Returns how many due days are at or before
        /// today: the slots that may fill today.
        /// </summary>
        public int Reconcile(string heroId, int emptySlots, int today, Func<int> nextDelay)
        {
            if (!IsValidId(heroId)) return 0;
            if (emptySlots > MaxDueDaysPerNotable) emptySlots = MaxDueDaysPerNotable;
            lock (_gate)
            {
                _due.TryGetValue(heroId, out var list);
                if (emptySlots <= 0)
                {
                    if (list != null) _due.Remove(heroId);
                    return 0;
                }

                if (list == null)
                {
                    list = new List<int>(emptySlots);
                    _due.Add(heroId, list);
                }

                while (list.Count < emptySlots)
                {
                    var delay = nextDelay == null ? 1 : nextDelay();
                    if (delay < 0) delay = 0;
                    InsertSorted(list, SaturatingAdd(today, delay));
                }

                if (list.Count > emptySlots) list.RemoveRange(0, list.Count - emptySlots);
                return CountDue(list, today);
            }
        }

        /// <summary>How many of the notable's due days are at or before <paramref name="today"/>.</summary>
        public int DueCount(string heroId, int today)
        {
            lock (_gate)
                return heroId != null && _due.TryGetValue(heroId, out var list) ? CountDue(list, today) : 0;
        }

        /// <summary>Removes the notable's earliest due day if it is at or before <paramref name="today"/> (a slot fills).</summary>
        public bool TryConsume(string heroId, int today)
        {
            if (heroId == null) return false;
            lock (_gate)
            {
                if (!_due.TryGetValue(heroId, out var list) || list.Count == 0 || list[0] > today) return false;
                list.RemoveAt(0);
                if (list.Count == 0) _due.Remove(heroId);
                return true;
            }
        }

        /// <summary>
        /// Puts back <paramref name="count"/> due days of <paramref name="today"/> (consumed without a slot filling),
        /// so the next daily update fills them.
        /// </summary>
        public void Refund(string heroId, int count, int today)
        {
            if (!IsValidId(heroId) || count <= 0) return;
            lock (_gate)
            {
                if (!_due.TryGetValue(heroId, out var list))
                {
                    list = new List<int>();
                    _due.Add(heroId, list);
                }

                for (var i = 0; i < count && list.Count < MaxDueDaysPerNotable; i++) InsertSorted(list, today);
            }
        }

        /// <summary>
        /// Days until the empty slot of rank <paramref name="rank"/> (0 = the notable's lowest-numbered empty slot, which
        /// the game fills first) is due, assuming no other slot empties first: 0 or less = at the next daily update;
        /// null when that slot has no due day yet (it emptied after the last daily update).
        /// </summary>
        public int? DaysUntilDue(string heroId, int rank, int today)
        {
            if (heroId == null || rank < 0) return null;
            lock (_gate)
            {
                if (!_due.TryGetValue(heroId, out var list) || rank >= list.Count) return null;
                return list[rank] - today;
            }
        }

        public void Remove(string heroId)
        {
            if (heroId == null) return;
            lock (_gate) _due.Remove(heroId);
        }

        public void Clear()
        {
            lock (_gate) _due.Clear();
        }

        /// <summary>Replaces this schedule's entries with a copy of <paramref name="other"/>'s.</summary>
        public void ReplaceWith(RefillSchedule other)
        {
            var copy = new List<KeyValuePair<string, List<int>>>();
            if (other != null)
            {
                lock (other._gate)
                    foreach (var pair in other._due) copy.Add(new KeyValuePair<string, List<int>>(pair.Key, new List<int>(pair.Value)));
            }

            lock (_gate)
            {
                _due.Clear();
                foreach (var pair in copy) _due[pair.Key] = pair.Value;
            }
        }

        /// <summary>
        /// One line of text: <c>v1;heroId|day,day;...</c>, notables sorted by id, days earliest first. Ids are
        /// percent-escaped where they contain a separator. <paramref name="keep"/> (optional) leaves notables out, for
        /// example dead heroes. The same schedule always gives the same text.
        /// </summary>
        public string Serialize(Func<string, bool> keep = null)
        {
            List<KeyValuePair<string, List<int>>> entries;
            lock (_gate)
            {
                entries = new List<KeyValuePair<string, List<int>>>(_due.Count);
                foreach (var pair in _due) entries.Add(new KeyValuePair<string, List<int>>(pair.Key, new List<int>(pair.Value)));
            }

            entries.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            var sb = new StringBuilder(Header);
            foreach (var pair in entries)
            {
                if (pair.Value.Count == 0 || (keep != null && !keep(pair.Key))) continue;
                sb.Append(EntrySeparator).Append(Escape(pair.Key)).Append(FieldSeparator);
                for (var i = 0; i < pair.Value.Count; i++)
                {
                    if (i > 0) sb.Append(DaySeparator);
                    sb.Append(pair.Value[i].ToString(CultureInfo.InvariantCulture));
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Reads <see cref="Serialize"/>'s text. Null or empty text gives an empty schedule. An unknown format gives an
        /// empty schedule and unreadable entries are skipped; <paramref name="problem"/> then says why (else null).
        /// </summary>
        public static RefillSchedule Parse(string text, out string problem)
        {
            problem = null;
            var schedule = new RefillSchedule();
            if (string.IsNullOrWhiteSpace(text)) return schedule;

            var parts = text.Trim().Split(EntrySeparator);
            if (parts[0] != Header)
            {
                problem = "unknown format '" + Shorten(parts[0]) + "'";
                return schedule;
            }

            var skipped = 0;
            for (var i = 1; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                if (!TryParseEntry(parts[i], out var heroId, out var days) || schedule._due.ContainsKey(heroId))
                {
                    skipped++;
                    continue;
                }

                schedule._due.Add(heroId, days);
            }

            if (skipped > 0) problem = skipped + " unreadable entr" + (skipped == 1 ? "y" : "ies") + " skipped";
            return schedule;
        }

        /// <summary>A usable hero id: not empty, no control characters, not absurdly long.</summary>
        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength) return false;
            foreach (var c in id)
                if (char.IsControl(c)) return false;
            return true;
        }

        private static bool TryParseEntry(string text, out string heroId, out List<int> days)
        {
            heroId = null;
            days = null;
            var split = text.IndexOf(FieldSeparator);
            if (split <= 0 || split == text.Length - 1) return false;
            if (!TryUnescape(text.Substring(0, split), out heroId) || !IsValidId(heroId)) return false;

            var fields = text.Substring(split + 1).Split(DaySeparator);
            if (fields.Length > MaxDueDaysPerNotable) return false;
            days = new List<int>(fields.Length);
            foreach (var field in fields)
            {
                if (!int.TryParse(field, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var day)) return false;
                days.Add(day);
            }

            days.Sort();
            return true;
        }

        private static int CountDue(List<int> list, int today)
        {
            var n = 0;
            while (n < list.Count && list[n] <= today) n++;
            return n;
        }

        private static void InsertSorted(List<int> list, int day)
        {
            // After the last element not later than the new day, so equal days keep their order.
            var i = list.Count;
            while (i > 0 && list[i - 1] > day) i--;
            list.Insert(i, day);
        }

        private static int SaturatingAdd(int a, int b)
        {
            var sum = (long)a + b;
            return sum > int.MaxValue ? int.MaxValue : sum < int.MinValue ? int.MinValue : (int)sum;
        }

        private static string Escape(string id)
        {
            var sb = new StringBuilder(id.Length);
            foreach (var c in id)
            {
                if (c == '%' || c == FieldSeparator || c == EntrySeparator || c == DaySeparator)
                    sb.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
                else
                    sb.Append(c);
            }

            return sb.ToString();
        }

        private static bool TryUnescape(string text, out string id)
        {
            id = null;
            if (string.IsNullOrEmpty(text)) return false;
            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c != '%')
                {
                    sb.Append(c);
                    continue;
                }

                if (i + 2 >= text.Length
                    || !int.TryParse(text.Substring(i + 1, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                    return false;
                sb.Append((char)code);
                i += 2;
            }

            id = sb.ToString();
            return true;
        }

        private static string Shorten(string text) => text.Length <= 20 ? text : text.Substring(0, 20) + "...";
    }
}
