using System;
using System.Collections.Generic;
using System.Text;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>How a clan's fiefs stand as a whole, for the panel's "all my fiefs" row.</summary>
    public enum FiefAccessState
    {
        /// <summary>Every fief is open to other clans.</summary>
        Open = 0,

        /// <summary>Every fief is kept to the clan itself.</summary>
        Closed = 1,

        /// <summary>Some fiefs differ from the clan-wide choice.</summary>
        Mixed = 2
    }

    /// <summary>
    /// The fiefs a clan keeps to its own recruiters (DECISIONS RE45): owner clan x settlement, or all of the clan's
    /// fiefs, -> closed or open to everybody else. A fief's own entry beats the clan-wide one; a clan-wide choice
    /// replaces the clan's earlier entries for single fiefs (the latest choice wins) and holds for fiefs won later;
    /// without any entry a fief is open in Calradia and, in Middle-earth, closed when it is a human player's (the caller
    /// passes that default, DECISIONS ME18). Entries belong to the clan that made them, so a fief that changes hands
    /// follows its new owner's choice. The AI's worker threads read the table while the game thread changes it: every
    /// change builds new dictionaries and swaps them in. Serialised to one string for the save and the co-op answers.
    /// </summary>
    public sealed class FiefRecruitingTable
    {
        /// <summary>Settlement id that stands for every fief of the clan.</summary>
        public const string AllFiefs = "*";

        private const string Header = "v1";
        private const char EntrySeparator = ';';
        private const char FieldSeparator = '|';

        private readonly object _gate = new object();

        // Clan id -> (settlement id or AllFiefs) -> closed. Never changed once published.
        private volatile Dictionary<string, Dictionary<string, bool>> _clans = NewClans();

        /// <summary>No clan has closed anything (the usual case: nothing to look up).</summary>
        public bool IsEmpty => _clans.Count == 0;

        /// <summary>Recorded choices of all clans.</summary>
        public int Count
        {
            get
            {
                var count = 0;
                foreach (var fiefs in _clans.Values) count += fiefs.Count;
                return count;
            }
        }

        /// <summary>
        /// Whether <paramref name="clanId"/> keeps <paramref name="settlementId"/> to its own recruiters.
        /// <paramref name="defaultClosed"/> is what holds without any choice: open in Calradia, closed for a human
        /// player's clan in Middle-earth (DECISIONS ME18).
        /// </summary>
        public bool IsClosed(string clanId, string settlementId, bool defaultClosed = false)
        {
            if (clanId == null || settlementId == null || !_clans.TryGetValue(clanId, out var fiefs)) return defaultClosed;
            if (fiefs.TryGetValue(settlementId, out var closed)) return closed;
            return fiefs.TryGetValue(AllFiefs, out closed) ? closed : defaultClosed;
        }

        /// <summary>The clan-wide choice, which fiefs without their own entry (and fiefs won later) follow.</summary>
        public bool IsClosedByDefault(string clanId, bool defaultClosed = false)
            => clanId != null && _clans.TryGetValue(clanId, out var fiefs) && fiefs.TryGetValue(AllFiefs, out var closed) ? closed : defaultClosed;

        /// <summary>How the clan's fiefs (<paramref name="settlementIds"/>) stand together; with none, the clan-wide choice.</summary>
        public FiefAccessState StateOf(string clanId, IEnumerable<string> settlementIds, bool defaultClosed = false)
        {
            var any = false;
            var closed = IsClosedByDefault(clanId, defaultClosed);
            foreach (var id in settlementIds ?? new string[0])
            {
                var here = IsClosed(clanId, id, defaultClosed);
                if (!any) closed = here;
                else if (here != closed) return FiefAccessState.Mixed;
                any = true;
            }

            return closed ? FiefAccessState.Closed : FiefAccessState.Open;
        }

        /// <summary>
        /// Records the clan's choice for one fief, or for all of them (<see cref="AllFiefs"/>, which forgets the choices
        /// for single fiefs). <paramref name="defaultClosed"/> as for <see cref="IsClosed"/>: what equals it needs no entry.
        /// Returns false for unusable ids (nothing changes).
        /// </summary>
        public bool Set(string clanId, string settlementId, bool closed, bool defaultClosed = false)
        {
            if (!PartnerRightsTable.IsValidId(clanId) || !PartnerRightsTable.IsValidId(settlementId)) return false;
            lock (_gate)
            {
                var clans = Copy(_clans);
                var fiefs = NewFiefs();
                if (settlementId == AllFiefs)
                {
                    if (closed != defaultClosed) fiefs[AllFiefs] = closed; // the default applies without any entry
                }
                else
                {
                    if (clans.TryGetValue(clanId, out var before))
                        foreach (var pair in before) fiefs[pair.Key] = pair.Value;
                    var byDefault = fiefs.TryGetValue(AllFiefs, out var all) ? all : defaultClosed;
                    if (closed == byDefault) fiefs.Remove(settlementId);
                    else fiefs[settlementId] = closed;
                }

                if (fiefs.Count == 0) clans.Remove(clanId);
                else clans[clanId] = fiefs;
                _clans = clans;
                return true;
            }
        }

        public void Clear()
        {
            lock (_gate) _clans = NewClans();
        }

        /// <summary>Replaces this table's entries with a copy of <paramref name="other"/>'s.</summary>
        public void ReplaceWith(FiefRecruitingTable other)
        {
            var clans = other == null ? NewClans() : Copy(other._clans);
            lock (_gate) _clans = clans;
        }

        /// <summary>Replaces one clan's entries with the same clan's in <paramref name="other"/>; true when that changed anything.</summary>
        public bool ReplaceClan(string clanId, FiefRecruitingTable other)
        {
            if (!PartnerRightsTable.IsValidId(clanId) || other == null) return false;
            lock (_gate)
            {
                if (Serialize(clanId) == other.Serialize(clanId)) return false;
                var clans = Copy(_clans);
                if (other._clans.TryGetValue(clanId, out var fiefs)) clans[clanId] = fiefs;
                else clans.Remove(clanId);
                _clans = clans;
                return true;
            }
        }

        /// <summary>
        /// One line of text: <c>v1;clan|settlement|C;...</c> (C closed, O open; <c>*</c> for all fiefs), sorted by clan and
        /// settlement, so the same table always gives the same text. With <paramref name="onlyClanId"/> only that
        /// clan's entries.
        /// </summary>
        public string Serialize(string onlyClanId = null)
        {
            var clans = _clans;
            var text = new StringBuilder(Header);
            var clanIds = new List<string>(clans.Keys);
            clanIds.Sort(StringComparer.Ordinal);
            foreach (var clanId in clanIds)
            {
                if (onlyClanId != null && clanId != onlyClanId) continue;
                var fiefs = clans[clanId];
                var fiefIds = new List<string>(fiefs.Keys);
                fiefIds.Sort(StringComparer.Ordinal);
                foreach (var fiefId in fiefIds)
                {
                    text.Append(EntrySeparator)
                        .Append(PartnerRightsTable.Escape(clanId)).Append(FieldSeparator)
                        .Append(fiefId == AllFiefs ? AllFiefs : PartnerRightsTable.Escape(fiefId)).Append(FieldSeparator)
                        .Append(fiefs[fiefId] ? 'C' : 'O');
                }
            }

            return text.ToString();
        }

        /// <summary>
        /// Reads <see cref="Serialize"/>'s text. Null or empty text gives an empty table. Unreadable entries are skipped
        /// and an unknown format gives an empty table; <paramref name="problem"/> then says why (else null).
        /// </summary>
        public static FiefRecruitingTable Parse(string text, out string problem)
        {
            problem = null;
            var table = new FiefRecruitingTable();
            if (string.IsNullOrWhiteSpace(text)) return table;
            var parts = text.Trim().Split(EntrySeparator);
            if (parts[0] != Header)
            {
                problem = "unknown format '" + (parts[0].Length <= 20 ? parts[0] : parts[0].Substring(0, 20) + "...") + "'";
                return table;
            }

            var clans = NewClans();
            var skipped = 0;
            for (var i = 1; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                var fields = parts[i].Split(FieldSeparator);
                string fiefId = null;
                if (fields.Length != 3 || (fields[2] != "C" && fields[2] != "O")
                    || !PartnerRightsTable.TryUnescape(fields[0], out var clanId) || !PartnerRightsTable.IsValidId(clanId)
                    || (fields[1] != AllFiefs && !PartnerRightsTable.TryUnescape(fields[1], out fiefId))
                    || (fields[1] != AllFiefs && !PartnerRightsTable.IsValidId(fiefId)))
                {
                    skipped++;
                    continue;
                }

                if (!clans.TryGetValue(clanId, out var fiefs)) clans[clanId] = fiefs = NewFiefs();
                fiefs[fiefId ?? AllFiefs] = fields[2] == "C";
            }

            table._clans = clans;
            if (skipped > 0) problem = skipped + " unreadable entr" + (skipped == 1 ? "y" : "ies") + " skipped";
            return table;
        }

        private static Dictionary<string, Dictionary<string, bool>> NewClans()
            => new Dictionary<string, Dictionary<string, bool>>(StringComparer.Ordinal);

        private static Dictionary<string, bool> NewFiefs() => new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>A new outer dictionary with the same (never changed) inner ones.</summary>
        private static Dictionary<string, Dictionary<string, bool>> Copy(Dictionary<string, Dictionary<string, bool>> clans)
            => new Dictionary<string, Dictionary<string, bool>>(clans, StringComparer.Ordinal);
    }
}
