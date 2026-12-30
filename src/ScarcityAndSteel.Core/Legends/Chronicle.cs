using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>What an entry of the chronicle is about. Saved by number: add at the end, never renumber.</summary>
    public enum ChronicleKind
    {
        Elders = 0,
        Battle = 1,
        Siege = 2,
        Fief = 3,
        War = 4,
        Peace = 5,
        Realm = 6,
        Death = 7,
        Birth = 8,
        Wedding = 9,
        Legend = 10,
        Rival = 11,
        Tournament = 12,
        Captive = 13,
        House = 14,
        Year = 15,
    }

    /// <summary>One finished sentence or two of the chronicle, written when it happened, so it outlives the people it names.</summary>
    public sealed class ChronicleEntry
    {
        public int Day;
        public ChronicleKind Kind;

        /// <summary>1 to 100: what goes first when a year is too full.</summary>
        public int Weight;

        /// <summary>StringIds of the clans it concerns, comma separated: a player's own entries are marked in their book.</summary>
        public string Clans = "";

        public string Text = "";

        public bool Concerns(string clanId)
            => !string.IsNullOrEmpty(clanId) && Clans.Length > 0 && Clans.Split(',').Contains(clanId, StringComparer.Ordinal);
    }

    /// <summary>A battle large enough to be given a name.</summary>
    public sealed class GreatBattle
    {
        public int Day;
        public string Name = "";
        public string Attacker = "";
        public string Defender = "";
        public int Attackers;
        public int Defenders;
        public int AttackersLost;
        public int DefendersLost;
        public bool AttackerWon;
        public string Clans = "";

        public int Total => Attackers + Defenders;

        public int Lost => AttackersLost + DefendersLost;

        public bool Concerns(string clanId) => new ChronicleEntry { Clans = Clans }.Concerns(clanId);
    }

    /// <summary>How many fiefs and soldiers one realm had on one day.</summary>
    public sealed class RealmStanding
    {
        public int Day;
        public string Realm = "";
        public int Fiefs;
        public int Soldiers;
    }

    public sealed class RealmName
    {
        public string Id = "";
        public string Name = "";

        /// <summary>0xAARRGGBB, the realm's own colour.</summary>
        public uint Color;
    }

    /// <summary>
    /// Everything the chronicle remembers, and the text it is saved and sent as: one line each, a letter first, fields
    /// separated by tabs. Lines that can't be read are skipped, so a damaged save loses a line, not the book.
    /// </summary>
    public sealed class Chronicle
    {
        /// <summary>Entries kept per finished year; the least important go first.</summary>
        public const int KeptPerYear = 160;

        public const int KeptBattles = 150;

        public readonly List<ChronicleEntry> Entries = new List<ChronicleEntry>();
        public readonly List<GreatBattle> Battles = new List<GreatBattle>();
        public readonly Dictionary<string, LordRecord> Lords = new Dictionary<string, LordRecord>(StringComparer.Ordinal);
        public readonly List<Rivalry> Rivals = new List<Rivalry>();
        public readonly List<RealmStanding> Standings = new List<RealmStanding>();
        public readonly Dictionary<string, RealmName> Realms = new Dictionary<string, RealmName>(StringComparer.Ordinal);

        /// <summary>What each finished year is remembered as.</summary>
        public readonly SortedDictionary<int, string> YearTitles = new SortedDictionary<int, string>();

        /// <summary>StringIds of the players who have opened the book.</summary>
        public readonly HashSet<string> Readers = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>The day the chronicler took up the pen; what is older was told by the elders. 0: not yet begun.</summary>
        public int Begun;

        public ChronicleEntry Add(int day, ChronicleKind kind, int weight, string clans, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var entry = new ChronicleEntry { Day = day, Kind = kind, Weight = Math.Max(1, Math.Min(100, weight)), Clans = clans ?? "", Text = Clean(text) };
            var at = Entries.Count;
            while (at > 0 && Entries[at - 1].Day > day) at--;
            Entries.Insert(at, entry);
            return entry;
        }

        public LordRecord Lord(string id, string name)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!Lords.TryGetValue(id, out var lord)) Lords[id] = lord = new LordRecord { Id = id, Name = Clean(name) };
            return lord;
        }

        public Rivalry RivalryOf(string lordId, string playerId) => Rivals.Find(each => each.LordId == lordId && each.PlayerId == playerId);

        public Rivalry RivalryBetween(string lordId, string lordName, string playerId, string playerName)
        {
            var found = RivalryOf(lordId, playerId);
            if (found == null) Rivals.Add(found = new Rivalry { LordId = lordId, PlayerId = playerId });
            found.LordName = Clean(lordName);
            found.PlayerName = Clean(playerName);
            return found;
        }

        /// <summary>The years there is something to read about, first to last.</summary>
        public List<int> Years()
        {
            var years = new SortedSet<int>(YearTitles.Keys);
            foreach (var entry in Entries) years.Add(ChronicleDate.Year(entry.Day));
            return years.ToList();
        }

        public List<ChronicleEntry> OfYear(int year) => Entries.Where(each => ChronicleDate.Year(each.Day) == year).ToList();

        /// <summary>Keeps every year and the list of battles at a size that can be saved, sent and read.</summary>
        public void Trim()
        {
            foreach (var year in Entries.GroupBy(each => ChronicleDate.Year(each.Day)).Where(each => each.Count() > KeptPerYear).ToList())
            {
                var kept = new HashSet<ChronicleEntry>(year.OrderByDescending(each => each.Weight).ThenByDescending(each => each.Day).Take(KeptPerYear));
                Entries.RemoveAll(each => ChronicleDate.Year(each.Day) == year.Key && !kept.Contains(each));
            }

            if (Battles.Count > KeptBattles)
            {
                var kept = new HashSet<GreatBattle>(Battles.OrderByDescending(each => each.Total).Take(KeptBattles));
                Battles.RemoveAll(each => !kept.Contains(each));
            }
        }

        // ---------------------------------------------------------------------------------------------------- text

        public string Write()
        {
            var text = new StringBuilder();
            Line(text, "V", "1", N(Begun));
            foreach (var realm in Realms.Values) Line(text, "K", realm.Id, realm.Name, realm.Color.ToString("X8", CultureInfo.InvariantCulture));
            foreach (var title in YearTitles) Line(text, "T", N(title.Key), title.Value);
            foreach (var reader in Readers) Line(text, "O", reader);
            foreach (var each in Entries) WriteEntry(text, each);
            foreach (var each in Battles) WriteBattle(text, each);
            foreach (var each in Lords.Values) WriteLord(text, each);
            foreach (var each in Rivals) WriteRival(text, each);
            foreach (var each in Standings) Line(text, "S", N(each.Day), each.Realm, N(each.Fiefs), N(each.Soldiers));
            return text.ToString();
        }

        internal static void WriteEntry(StringBuilder text, ChronicleEntry each)
            => Line(text, "E", N(each.Day), N((int)each.Kind), N(each.Weight), each.Clans, each.Text);

        internal static void WriteBattle(StringBuilder text, GreatBattle each)
            => Line(text, "B", N(each.Day), each.Name, each.Attacker, each.Defender, N(each.Attackers), N(each.Defenders), N(each.AttackersLost),
                N(each.DefendersLost), each.AttackerWon ? "1" : "0", each.Clans);

        internal static void WriteLord(StringBuilder text, LordRecord each)
            => Line(text, "L", each.Id, each.Name, each.Epithet, each.Applied, each.BaneOf, string.Join(",", each.Deeds.Select(N)));

        internal static void WriteRival(StringBuilder text, Rivalry each)
            => Line(text, "R", each.LordId, each.PlayerId, each.LordName, each.PlayerName, N(each.LordWins), N(each.PlayerWins), N(each.LordCaptures),
                N(each.PlayerCaptures), N(each.LastDay), each.LastPlace, each.LordWonLast ? "1" : "0", N(each.Told), each.Ended ? "1" : "0");

        public static Chronicle Read(string text) => Read(text, out _);

        public static Chronicle Read(string text, out int unreadable)
        {
            var book = new Chronicle();
            unreadable = 0;
            foreach (var line in (text ?? "").Split('\n'))
            {
                if (line.Length == 0) continue;
                try
                {
                    if (!book.ReadLine(line.Split('\t'))) unreadable++;
                }
                catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException || ex is OverflowException)
                {
                    unreadable++;
                }
            }

            return book;
        }

        private bool ReadLine(string[] f)
        {
            switch (f[0])
            {
                case "V":
                    Begun = I(f[2]);
                    return true;
                case "K":
                    Realms[f[1]] = new RealmName { Id = f[1], Name = f[2], Color = uint.Parse(f[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture) };
                    return true;
                case "T":
                    YearTitles[I(f[1])] = f[2];
                    return true;
                case "O":
                    Readers.Add(f[1]);
                    return true;
                case "E":
                    Entries.Add(new ChronicleEntry { Day = I(f[1]), Kind = (ChronicleKind)I(f[2]), Weight = I(f[3]), Clans = f[4], Text = f[5] });
                    return true;
                case "B":
                    Battles.Add(new GreatBattle
                    {
                        Day = I(f[1]), Name = f[2], Attacker = f[3], Defender = f[4], Attackers = I(f[5]), Defenders = I(f[6]), AttackersLost = I(f[7]),
                        DefendersLost = I(f[8]), AttackerWon = f[9] == "1", Clans = f[10],
                    });
                    return true;
                case "L":
                    var lord = new LordRecord { Id = f[1], Name = f[2], Epithet = f[3], Applied = f[4], BaneOf = f[5] };
                    var deeds = f[6].Split(',');
                    for (var i = 0; i < deeds.Length && i < lord.Deeds.Length; i++) lord.Deeds[i] = I(deeds[i]);
                    Lords[lord.Id] = lord;
                    return true;
                case "R":
                    Rivals.Add(new Rivalry
                    {
                        LordId = f[1], PlayerId = f[2], LordName = f[3], PlayerName = f[4], LordWins = I(f[5]), PlayerWins = I(f[6]), LordCaptures = I(f[7]),
                        PlayerCaptures = I(f[8]), LastDay = I(f[9]), LastPlace = f[10], LordWonLast = f[11] == "1", Told = I(f[12]), Ended = f[13] == "1",
                    });
                    return true;
                case "S":
                    Standings.Add(new RealmStanding { Day = I(f[1]), Realm = f[2], Fiefs = I(f[3]), Soldiers = I(f[4]) });
                    return true;
                default:
                    return false;
            }
        }

        private static void Line(StringBuilder text, params string[] fields)
        {
            for (var i = 0; i < fields.Length; i++)
            {
                if (i > 0) text.Append('\t');
                text.Append(Clean(fields[i]));
            }

            text.Append('\n');
        }

        /// <summary>A field as it can be kept: no tabs or line breaks, no blanks around it.</summary>
        public static string Clean(string text)
            => (text ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static int I(string value) => int.Parse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
    }
}
