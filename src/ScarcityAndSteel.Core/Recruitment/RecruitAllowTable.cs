using System;
using System.Collections.Generic;
using System.Text;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>Who a human player allows to recruit in their fiefs: a whole realm, a clan, or one lord.</summary>
    public enum AllowKind
    {
        Realm = 0,
        Clan = 1,
        Lord = 2
    }

    /// <summary>
    /// Middle-earth (DECISIONS ME18): the realms, clans and lords a human player allows to recruit in all of their clan's
    /// fiefs, which are kept to the clan itself until then. Owner clan -> entries (kind and id); an entry for a realm covers
    /// every clan in it, mercenaries too, and one for a clan every member. The AI's worker threads read the table while the
    /// game thread changes it: every change builds new sets and swaps them in. Serialised to one string for the save and the
    /// co-op answers: <c>v1;owner|K|realm;owner|C|clan;owner|H|lord</c>, sorted, so the same table always gives the same
    /// text.
    /// </summary>
    public sealed class RecruitAllowTable
    {
        private const string Header = "v1";
        private const char EntrySeparator = ';';
        private const char FieldSeparator = '|';

        private readonly object _gate = new object();

        // Owner clan id -> entry keys ("K|id", "C|id", "H|id"). Never changed once published.
        private volatile Dictionary<string, HashSet<string>> _owners = NewOwners();

        /// <summary>Nobody allows anybody (nothing to look up).</summary>
        public bool IsEmpty => _owners.Count == 0;

        /// <summary>Entries of all owners.</summary>
        public int Count
        {
            get
            {
                var count = 0;
                foreach (var entries in _owners.Values) count += entries.Count;
                return count;
            }
        }

        /// <summary>
        /// Whether <paramref name="ownerClanId"/> allows a requester who is lord <paramref name="lordId"/> of clan
        /// <paramref name="clanId"/> in realm <paramref name="realmId"/> (any of them may be null).
        /// </summary>
        public bool Allows(string ownerClanId, string lordId, string clanId, string realmId)
        {
            if (ownerClanId == null || !_owners.TryGetValue(ownerClanId, out var entries)) return false;
            return (lordId != null && entries.Contains(Key(AllowKind.Lord, lordId)))
                   || (clanId != null && entries.Contains(Key(AllowKind.Clan, clanId)))
                   || (realmId != null && entries.Contains(Key(AllowKind.Realm, realmId)));
        }

        /// <summary>Whether this one entry is there.</summary>
        public bool Contains(string ownerClanId, AllowKind kind, string id)
            => ownerClanId != null && id != null && _owners.TryGetValue(ownerClanId, out var entries) && entries.Contains(Key(kind, id));

        /// <summary>The owner's entries, realms first, then clans, then lords, each sorted by id.</summary>
        public List<KeyValuePair<AllowKind, string>> Entries(string ownerClanId)
        {
            var list = new List<KeyValuePair<AllowKind, string>>();
            if (ownerClanId == null || !_owners.TryGetValue(ownerClanId, out var entries)) return list;
            foreach (var key in entries)
                if (TryParseKey(key, out var kind, out var id)) list.Add(new KeyValuePair<AllowKind, string>(kind, id));
            list.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : string.CompareOrdinal(a.Value, b.Value));
            return list;
        }

        /// <summary>Allows (or stops allowing) one realm, clan or lord. False for unusable ids (nothing changes).</summary>
        public bool Set(string ownerClanId, AllowKind kind, string id, bool allowed)
        {
            if (!PartnerRightsTable.IsValidId(ownerClanId) || !PartnerRightsTable.IsValidId(id) || !Enum.IsDefined(typeof(AllowKind), kind))
                return false;
            lock (_gate)
            {
                var owners = Copy(_owners);
                var entries = owners.TryGetValue(ownerClanId, out var before) ? new HashSet<string>(before, StringComparer.Ordinal) : NewEntries();
                if (allowed) entries.Add(Key(kind, id));
                else entries.Remove(Key(kind, id));
                if (entries.Count == 0) owners.Remove(ownerClanId);
                else owners[ownerClanId] = entries;
                _owners = owners;
                return true;
            }
        }

        public void Clear()
        {
            lock (_gate) _owners = NewOwners();
        }

        /// <summary>Replaces this table's entries with a copy of <paramref name="other"/>'s.</summary>
        public void ReplaceWith(RecruitAllowTable other)
        {
            var owners = other == null ? NewOwners() : Copy(other._owners);
            lock (_gate) _owners = owners;
        }

        /// <summary>Replaces one owner's entries with the same owner's in <paramref name="other"/>; true when that changed anything.</summary>
        public bool ReplaceOwner(string ownerClanId, RecruitAllowTable other)
        {
            if (!PartnerRightsTable.IsValidId(ownerClanId) || other == null) return false;
            lock (_gate)
            {
                if (Serialize(ownerClanId) == other.Serialize(ownerClanId)) return false;
                var owners = Copy(_owners);
                if (other._owners.TryGetValue(ownerClanId, out var entries)) owners[ownerClanId] = entries;
                else owners.Remove(ownerClanId);
                _owners = owners;
                return true;
            }
        }

        /// <summary>One line of text, sorted; with <paramref name="onlyOwnerClanId"/> only that owner's entries.</summary>
        public string Serialize(string onlyOwnerClanId = null)
        {
            var owners = _owners;
            var text = new StringBuilder(Header);
            var ownerIds = new List<string>(owners.Keys);
            ownerIds.Sort(StringComparer.Ordinal);
            foreach (var ownerId in ownerIds)
            {
                if (onlyOwnerClanId != null && ownerId != onlyOwnerClanId) continue;
                foreach (var entry in Entries(ownerId))
                {
                    text.Append(EntrySeparator)
                        .Append(PartnerRightsTable.Escape(ownerId)).Append(FieldSeparator)
                        .Append(Letter(entry.Key)).Append(FieldSeparator)
                        .Append(PartnerRightsTable.Escape(entry.Value));
                }
            }

            return text.ToString();
        }

        /// <summary>
        /// Reads <see cref="Serialize"/>'s text. Null or empty text gives an empty table. Unreadable entries are skipped
        /// and an unknown format gives an empty table; <paramref name="problem"/> then says why (else null).
        /// </summary>
        public static RecruitAllowTable Parse(string text, out string problem)
        {
            problem = null;
            var table = new RecruitAllowTable();
            if (string.IsNullOrWhiteSpace(text)) return table;
            var parts = text.Trim().Split(EntrySeparator);
            if (parts[0] != Header)
            {
                problem = "unknown format '" + (parts[0].Length <= 20 ? parts[0] : parts[0].Substring(0, 20) + "...") + "'";
                return table;
            }

            var owners = NewOwners();
            var skipped = 0;
            for (var i = 1; i < parts.Length; i++)
            {
                if (parts[i].Length == 0) continue;
                var fields = parts[i].Split(FieldSeparator);
                if (fields.Length != 3 || fields[1].Length != 1 || !TryKind(fields[1][0], out var kind)
                    || !PartnerRightsTable.TryUnescape(fields[0], out var ownerId) || !PartnerRightsTable.IsValidId(ownerId)
                    || !PartnerRightsTable.TryUnescape(fields[2], out var id) || !PartnerRightsTable.IsValidId(id))
                {
                    skipped++;
                    continue;
                }

                if (!owners.TryGetValue(ownerId, out var entries)) owners[ownerId] = entries = NewEntries();
                entries.Add(Key(kind, id));
            }

            table._owners = owners;
            if (skipped > 0) problem = skipped + " unreadable entr" + (skipped == 1 ? "y" : "ies") + " skipped";
            return table;
        }

        /// <summary>The text of one entry in requests between a player's game and the authority: "K|id", "C|id" or "H|id".</summary>
        public static string Key(AllowKind kind, string id) => Letter(kind) + FieldSeparator.ToString() + id;

        /// <summary>Reads <see cref="Key"/>'s text.</summary>
        public static bool TryParseKey(string key, out AllowKind kind, out string id)
        {
            kind = AllowKind.Lord;
            id = null;
            if (key == null || key.Length < 3 || key[1] != FieldSeparator || !TryKind(key[0], out kind)) return false;
            id = key.Substring(2);
            return PartnerRightsTable.IsValidId(id);
        }

        private static char Letter(AllowKind kind) => kind == AllowKind.Realm ? 'K' : kind == AllowKind.Clan ? 'C' : 'H';

        private static bool TryKind(char letter, out AllowKind kind)
        {
            switch (letter)
            {
                case 'K':
                    kind = AllowKind.Realm;
                    return true;
                case 'C':
                    kind = AllowKind.Clan;
                    return true;
                case 'H':
                    kind = AllowKind.Lord;
                    return true;
                default:
                    kind = AllowKind.Lord;
                    return false;
            }
        }

        private static Dictionary<string, HashSet<string>> NewOwners() => new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        private static HashSet<string> NewEntries() => new HashSet<string>(StringComparer.Ordinal);

        private static Dictionary<string, HashSet<string>> Copy(Dictionary<string, HashSet<string>> owners)
            => new Dictionary<string, HashSet<string>>(owners, StringComparer.Ordinal);
    }
}
