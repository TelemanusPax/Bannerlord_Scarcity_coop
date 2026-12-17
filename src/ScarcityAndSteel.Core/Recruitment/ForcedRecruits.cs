using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// Recruits forced from a village (Take a hostile action, "Force notables to give you volunteers"; DECISIONS RE46).
    /// The game gives the village culture's basic troop, ceil(hearth / 30) of them (plus one per notable with the Roguery
    /// perk In Best Light), every time the action's 10-day wait is over. Here a village gives that full number only when
    /// it hasn't given any for <c>refillDays</c> (a year, 84 days); sooner it gives the share of the time that has passed,
    /// rounded down: of 24, 2 after a week, 12 after half a year. Pure maths; <see cref="ForcedRecruitLedger"/> keeps the
    /// day each village last gave.
    /// </summary>
    public static class ForcedRecruits
    {
        /// <summary>
        /// How many of the game's <paramref name="full"/> the village gives <paramref name="daysSinceLast"/> days after it
        /// last gave any (null: never, or so long ago that nothing is recorded).
        /// </summary>
        public static int Allowed(int full, double? daysSinceLast, double refillDays)
        {
            if (full <= 0) return 0;
            if (daysSinceLast == null || double.IsNaN(daysSinceLast.Value) || !(refillDays > 0)) return full;
            var share = daysSinceLast.Value / refillDays;
            if (share >= 1) return full;
            if (!(share > 0)) return 0;
            // The small allowance keeps exact shares (a week of 84 days with 24: 2) from rounding down to one less.
            var allowed = (int)Math.Floor(full * share + 1e-9);
            return allowed < 0 ? 0 : allowed > full ? full : allowed;
        }

        /// <summary>
        /// Days until the village gives at least <paramref name="wanted"/> of <paramref name="full"/> (0 when it already
        /// does).
        /// </summary>
        public static double DaysUntil(int full, int wanted, double? daysSinceLast, double refillDays)
        {
            if (wanted <= 0 || Allowed(full, daysSinceLast, refillDays) >= wanted) return 0;
            if (full <= 0) return double.PositiveInfinity;
            var needed = Math.Min(wanted, full) * refillDays / full;
            var waited = daysSinceLast ?? 0;
            return Math.Max(0, needed - waited);
        }
    }

    /// <summary>
    /// The campaign day on which each village last gave forced recruits (village StringId -> days since the campaign's
    /// zero). Kept by the authority and saved; a player's game reads a village's day with a query. Serialised as
    /// <c>v1;village|day;...</c>, sorted, days in invariant culture.
    /// </summary>
    public sealed class ForcedRecruitLedger
    {
        private const string Header = "v1";
        private const char EntrySeparator = ';';
        private const char FieldSeparator = '|';

        private readonly object _gate = new object();
        private Dictionary<string, double> _days = new Dictionary<string, double>(StringComparer.Ordinal);

        public int Count
        {
            get
            {
                lock (_gate) return _days.Count;
            }
        }

        /// <summary>The day the village last gave forced recruits, or null.</summary>
        public double? LastDay(string villageId)
        {
            if (villageId == null) return null;
            lock (_gate) return _days.TryGetValue(villageId, out var day) ? day : (double?)null;
        }

        /// <summary>Days since the village last gave on <paramref name="today"/>, or null when it never did.</summary>
        public double? DaysSince(string villageId, double today)
        {
            var last = LastDay(villageId);
            return last == null ? (double?)null : Math.Max(0, today - last.Value);
        }

        /// <summary>The village gave forced recruits on <paramref name="day"/>. False for an unusable id.</summary>
        public bool Record(string villageId, double day)
        {
            if (!PartnerRightsTable.IsValidId(villageId) || double.IsNaN(day) || double.IsInfinity(day)) return false;
            lock (_gate) _days[villageId] = day;
            return true;
        }

        /// <summary>Sets or forgets one village's day (a player's game taking the authority's answer).</summary>
        public void Put(string villageId, double? day)
        {
            if (!PartnerRightsTable.IsValidId(villageId)) return;
            lock (_gate)
            {
                if (day == null) _days.Remove(villageId);
                else _days[villageId] = day.Value;
            }
        }

        /// <summary>Forgets the days older than <paramref name="refillDays"/> before <paramref name="today"/>: they change nothing.</summary>
        public int Prune(double today, double refillDays)
        {
            lock (_gate)
            {
                var old = new List<string>();
                foreach (var pair in _days)
                    if (today - pair.Value >= refillDays) old.Add(pair.Key);
                foreach (var id in old) _days.Remove(id);
                return old.Count;
            }
        }

        public void Clear()
        {
            lock (_gate) _days = new Dictionary<string, double>(StringComparer.Ordinal);
        }

        public string Serialize()
        {
            var text = new StringBuilder(Header);
            lock (_gate)
            {
                var ids = new List<string>(_days.Keys);
                ids.Sort(StringComparer.Ordinal);
                foreach (var id in ids)
                    text.Append(EntrySeparator).Append(PartnerRightsTable.Escape(id)).Append(FieldSeparator)
                        .Append(_days[id].ToString("R", CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <summary>Reads <see cref="Serialize"/>'s text into this ledger (replacing it); <paramref name="problem"/> says what was skipped.</summary>
        public void Load(string text, out string problem)
        {
            problem = null;
            var days = new Dictionary<string, double>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(text))
            {
                var parts = text.Trim().Split(EntrySeparator);
                if (parts[0] != Header)
                {
                    problem = "unknown format";
                }
                else
                {
                    var skipped = 0;
                    for (var i = 1; i < parts.Length; i++)
                    {
                        if (parts[i].Length == 0) continue;
                        var fields = parts[i].Split(FieldSeparator);
                        if (fields.Length != 2 || !PartnerRightsTable.TryUnescape(fields[0], out var id) || !PartnerRightsTable.IsValidId(id)
                            || !double.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var day)
                            || double.IsNaN(day) || double.IsInfinity(day))
                        {
                            skipped++;
                            continue;
                        }

                        days[id] = day;
                    }

                    if (skipped > 0) problem = skipped + " unreadable entr" + (skipped == 1 ? "y" : "ies") + " skipped";
                }
            }

            lock (_gate) _days = days;
        }

        /// <summary>A day as the answer to a query ("never" for none).</summary>
        public static string FormatDay(double? day) => day == null ? "never" : day.Value.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Reads <see cref="FormatDay"/>'s text; false for anything else.</summary>
        public static bool TryParseDay(string text, out double? day)
        {
            day = null;
            if (text == "never") return true;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || double.IsNaN(value) || double.IsInfinity(value))
                return false;
            day = value;
            return true;
        }
    }
}
