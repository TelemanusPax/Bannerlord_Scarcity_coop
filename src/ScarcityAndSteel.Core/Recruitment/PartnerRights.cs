using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>The other human player's in-game answer about recruiting rights at their fiefs.</summary>
    public enum PartnerDecision
    {
        /// <summary>No answer: the partner policy setting decides.</summary>
        None = 0,
        Granted = 1,
        Refused = 2
    }

    /// <summary>One recorded answer of a fief's lord to one player.</summary>
    public struct PartnerRightsEntry
    {
        /// <summary>Hero StringId of the fief's lord (the owner clan's leader).</summary>
        public string OwnerId;

        /// <summary>Hero StringId of the player who asked.</summary>
        public string RequesterId;

        /// <summary>Settlement StringId, or <see cref="PartnerRightsTable.AllFiefs"/>.</summary>
        public string SettlementId;

        public PartnerDecision Decision;

        /// <summary>Campaign day of the answer (information only; it never changes a decision).</summary>
        public int Day;

        public bool IsAllFiefs => SettlementId == PartnerRightsTable.AllFiefs;
    }

    /// <summary>
    /// Recruiting-rights answers between human players: owner hero x requester hero x settlement (or all of the
    /// owner's fiefs) -> granted / refused. A settlement-specific answer beats the all-fiefs answer; an all-fiefs
    /// answer replaces the owner's earlier settlement-specific answers to the same player (the latest answer wins).
    /// Serialised to one string (strings and numbers only) for the save. Thread-safe.
    /// </summary>
    public sealed class PartnerRightsTable
    {
        /// <summary>Settlement id that stands for every fief of the owner.</summary>
        public const string AllFiefs = "*";

        private const string Header = "v1";
        private const char EntrySeparator = ';';
        private const char FieldSeparator = '|';
        private const int MaxIdLength = 200;

        private readonly object _gate = new object();
        private readonly Dictionary<string, PartnerRightsEntry> _entries =
            new Dictionary<string, PartnerRightsEntry>(StringComparer.Ordinal);

        public int Count
        {
            get
            {
                lock (_gate) return _entries.Count;
            }
        }

        /// <summary>The answer that applies to <paramref name="requesterId"/> at <paramref name="settlementId"/>.</summary>
        public PartnerDecision Get(string ownerId, string requesterId, string settlementId)
            => TryGetEffective(ownerId, requesterId, settlementId, out var entry) ? entry.Decision : PartnerDecision.None;

        /// <summary>The entry that applies: the settlement's own answer, else the all-fiefs answer.</summary>
        public bool TryGetEffective(string ownerId, string requesterId, string settlementId, out PartnerRightsEntry entry)
        {
            entry = default;
            if (!IsValidId(ownerId) || !IsValidId(requesterId)) return false;
            lock (_gate)
            {
                if (IsValidId(settlementId) && settlementId != AllFiefs
                    && _entries.TryGetValue(Key(ownerId, requesterId, settlementId), out entry)) return true;
                return _entries.TryGetValue(Key(ownerId, requesterId, AllFiefs), out entry);
            }
        }

        /// <summary>Exactly this entry (no fallback from a settlement to all fiefs).</summary>
        public bool TryGetExact(string ownerId, string requesterId, string settlementId, out PartnerRightsEntry entry)
        {
            entry = default;
            if (!IsValidId(ownerId) || !IsValidId(requesterId) || !IsValidId(settlementId)) return false;
            lock (_gate) return _entries.TryGetValue(Key(ownerId, requesterId, settlementId), out entry);
        }

        /// <summary>True when the owner has recorded any answer for this requester.</summary>
        public bool HasAny(string ownerId, string requesterId)
        {
            if (!IsValidId(ownerId) || !IsValidId(requesterId)) return false;
            lock (_gate)
            {
                foreach (var entry in _entries.Values)
                    if (entry.OwnerId == ownerId && entry.RequesterId == requesterId) return true;
            }

            return false;
        }

        /// <summary>
        /// Records an answer. <see cref="PartnerDecision.None"/> withdraws it. An all-fiefs answer (including a
        /// withdrawal) also removes the owner's settlement-specific answers for this requester.
        /// Returns false for unusable ids (nothing changes).
        /// </summary>
        public bool Set(string ownerId, string requesterId, string settlementId, PartnerDecision decision, int day)
        {
            if (!IsValidId(ownerId) || !IsValidId(requesterId) || !IsValidId(settlementId)) return false;
            if (ownerId == requesterId) return false;
            if (decision != PartnerDecision.None && decision != PartnerDecision.Granted && decision != PartnerDecision.Refused)
                return false;
            lock (_gate)
            {
                if (settlementId == AllFiefs) RemovePair(ownerId, requesterId);
                var key = Key(ownerId, requesterId, settlementId);
                if (decision == PartnerDecision.None)
                {
                    _entries.Remove(key);
                    return true;
                }

                _entries[key] = new PartnerRightsEntry
                {
                    OwnerId = ownerId,
                    RequesterId = requesterId,
                    SettlementId = settlementId,
                    Decision = decision,
                    Day = Math.Max(0, day)
                };
                return true;
            }
        }

        public void Clear()
        {
            lock (_gate) _entries.Clear();
        }

        /// <summary>Replaces this table's entries with a copy of <paramref name="other"/>'s.</summary>
        public void ReplaceWith(PartnerRightsTable other)
        {
            var copy = other?.Entries() ?? new List<PartnerRightsEntry>();
            lock (_gate)
            {
                _entries.Clear();
                foreach (var entry in copy) _entries[Key(entry.OwnerId, entry.RequesterId, entry.SettlementId)] = entry;
            }
        }

        /// <summary>All entries, sorted by owner, requester and settlement (ordinal).</summary>
        public List<PartnerRightsEntry> Entries()
        {
            List<PartnerRightsEntry> list;
            lock (_gate) list = new List<PartnerRightsEntry>(_entries.Values);
            list.Sort((a, b) =>
            {
                var c = string.CompareOrdinal(a.OwnerId, b.OwnerId);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.RequesterId, b.RequesterId);
                return c != 0 ? c : string.CompareOrdinal(a.SettlementId, b.SettlementId);
            });
            return list;
        }

        /// <summary>
        /// One line of text: <c>v1;owner|requester|settlement|G|day;...</c> (G granted, R refused). Ids are
        /// percent-escaped where they contain a separator. The same table always gives the same text.
        /// </summary>
        public string Serialize()
        {
            var sb = new StringBuilder(Header);
            foreach (var entry in Entries())
            {
                sb.Append(EntrySeparator)
                    .Append(Escape(entry.OwnerId)).Append(FieldSeparator)
                    .Append(Escape(entry.RequesterId)).Append(FieldSeparator)
                    .Append(entry.SettlementId == AllFiefs ? AllFiefs : Escape(entry.SettlementId)).Append(FieldSeparator)
                    .Append(entry.Decision == PartnerDecision.Granted ? 'G' : 'R').Append(FieldSeparator)
                    .Append(entry.Day.ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Reads <see cref="Serialize"/>'s text. Null or empty text gives an empty table. Unreadable entries are
        /// skipped and an unknown format gives an empty table; <paramref name="problem"/> then says why (else null).
        /// </summary>
        public static PartnerRightsTable Parse(string text, out string problem)
        {
            problem = null;
            var table = new PartnerRightsTable();
            if (string.IsNullOrWhiteSpace(text)) return table;

            var parts = text.Trim().Split(EntrySeparator);
            if (parts[0] != Header)
            {
                problem = "unknown format '" + Shorten(parts[0]) + "'";
                return table;
            }

            var skipped = 0;
            for (var i = 1; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                if (!TryParseEntry(parts[i], out var entry))
                {
                    skipped++;
                    continue;
                }

                // Raw insert: the saved table may hold an all-fiefs entry next to newer settlement entries.
                table._entries[Key(entry.OwnerId, entry.RequesterId, entry.SettlementId)] = entry;
            }

            if (skipped > 0) problem = skipped + " unreadable entr" + (skipped == 1 ? "y" : "ies") + " skipped";
            return table;
        }

        private static bool TryParseEntry(string text, out PartnerRightsEntry entry)
        {
            entry = default;
            var fields = text.Split(FieldSeparator);
            if (fields.Length != 5) return false;
            if (!TryUnescape(fields[0], out var owner) || !TryUnescape(fields[1], out var requester)) return false;
            string settlement;
            if (fields[2] == AllFiefs) settlement = AllFiefs;
            else if (!TryUnescape(fields[2], out settlement)) return false;
            if (!IsValidId(owner) || !IsValidId(requester) || !IsValidId(settlement) || owner == requester) return false;

            PartnerDecision decision;
            if (fields[3] == "G") decision = PartnerDecision.Granted;
            else if (fields[3] == "R") decision = PartnerDecision.Refused;
            else return false;

            if (!int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var day)) return false;

            entry = new PartnerRightsEntry
            {
                OwnerId = owner,
                RequesterId = requester,
                SettlementId = settlement,
                Decision = decision,
                Day = day
            };
            return true;
        }

        private void RemovePair(string ownerId, string requesterId)
        {
            List<string> remove = null;
            foreach (var pair in _entries)
            {
                if (pair.Value.OwnerId != ownerId || pair.Value.RequesterId != requesterId) continue;
                (remove ?? (remove = new List<string>())).Add(pair.Key);
            }

            if (remove == null) return;
            foreach (var key in remove) _entries.Remove(key);
        }

        private static string Key(string ownerId, string requesterId, string settlementId)
            => ownerId + "\u0001" + requesterId + "\u0001" + settlementId;

        /// <summary>A usable hero or settlement id: not empty, no control characters, not absurdly long.</summary>
        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength) return false;
            foreach (var c in id)
                if (char.IsControl(c)) return false;
            return true;
        }

        internal static string Escape(string id)
        {
            var sb = new StringBuilder(id.Length);
            foreach (var c in id)
            {
                if (c == '%' || c == FieldSeparator || c == EntrySeparator || c == '*')
                    sb.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
                else
                    sb.Append(c);
            }

            return sb.ToString();
        }

        internal static bool TryUnescape(string text, out string id)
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
