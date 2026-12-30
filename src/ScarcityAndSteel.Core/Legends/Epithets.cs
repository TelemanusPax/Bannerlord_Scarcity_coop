using System;
using System.Collections.Generic;
using System.Linq;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>What a lord's deeds are counted by. Saved by position: add at the end, never reorder.</summary>
    public enum Deed
    {
        /// <summary>Battles won as the commander of the winning side.</summary>
        Won = 0,

        /// <summary>Of those, against an enemy half again as many.</summary>
        AgainstOdds = 1,

        /// <summary>Of those, battles of a thousand soldiers and more.</summary>
        GreatWon = 2,

        Lost = 3,

        /// <summary>Castles and towns taken by assault as the commander.</summary>
        Taken = 4,

        /// <summary>Sieges broken as the commander of the defence.</summary>
        Held = 5,

        Raids = 6,

        /// <summary>Lords taken prisoner by their party.</summary>
        Captives = 7,

        /// <summary>Times they slipped out of captivity.</summary>
        Escapes = 8,

        Tournaments = 9,

        /// <summary>Lords slain.</summary>
        Slain = 10,

        /// <summary>Rulers of realms slain.</summary>
        RulersSlain = 11,

        /// <summary>Times they beat a player's own party.</summary>
        PlayersBeaten = 12,
    }

    public sealed class LordRecord
    {
        public static readonly int DeedCount = Enum.GetValues(typeof(Deed)).Length;

        public string Id = "";

        /// <summary>The name they were born with, or were given by a player since.</summary>
        public string Name = "";

        /// <summary>The epithet's id in <see cref="Epithets"/>, or empty.</summary>
        public string Epithet = "";

        /// <summary>The whole name as it was written into the game, or empty: what tells a later renaming from ours.</summary>
        public string Applied = "";

        /// <summary>The player they are the bane of (first name), for that epithet.</summary>
        public string BaneOf = "";

        /// <summary>Of a player's clan: they take nobody's place. Not saved.</summary>
        public bool Seatless;

        public readonly int[] Deeds = new int[DeedCount];

        public int this[Deed deed]
        {
            get => Deeds[(int)deed];
            set => Deeds[(int)deed] = Math.Max(0, value);
        }

        public string FullName(bool female) => Epithets.Join(Name, Epithets.Text(Epithet, female, BaneOf));

        /// <summary>How much there is to tell: the order of the book's page of legends.</summary>
        public int Fame => Epithets.Rank(Epithet) * 12 + this[Deed.Won] + 2 * this[Deed.AgainstOdds] + 4 * this[Deed.GreatWon] + 4 * this[Deed.Taken] +
                           3 * this[Deed.Held] + this[Deed.Captives] + this[Deed.Raids] / 2 + this[Deed.Tournaments] + 5 * this[Deed.Slain] + 15 * this[Deed.RulersSlain];

        /// <summary>"12 battles won (3 against the odds), 4 places taken, 2 lost".</summary>
        public string Tell()
        {
            var parts = new List<string>();
            if (this[Deed.Won] > 0)
                parts.Add(Count(this[Deed.Won], "battle won", "battles won") + (this[Deed.AgainstOdds] > 0 ? " (" + this[Deed.AgainstOdds] + " against the odds)" : ""));
            if (this[Deed.Taken] > 0) parts.Add(Count(this[Deed.Taken], "place taken", "places taken"));
            if (this[Deed.Held] > 0) parts.Add(Count(this[Deed.Held], "siege broken", "sieges broken"));
            if (this[Deed.Slain] > 0) parts.Add(Count(this[Deed.Slain], "lord slain", "lords slain"));
            if (this[Deed.Captives] > 0) parts.Add(Count(this[Deed.Captives], "lord captured", "lords captured"));
            if (this[Deed.Raids] > 0) parts.Add(Count(this[Deed.Raids], "village raided", "villages raided"));
            if (this[Deed.Tournaments] > 0) parts.Add(Count(this[Deed.Tournaments], "tournament won", "tournaments won"));
            if (this[Deed.Escapes] > 0) parts.Add(Count(this[Deed.Escapes], "escape", "escapes"));
            if (this[Deed.Lost] > 0) parts.Add(Count(this[Deed.Lost], "defeat", "defeats"));
            return parts.Count == 0 ? "No deeds written down yet" : string.Join(", ", parts);
        }

        private static string Count(int number, string one, string more) => number + " " + (number == 1 ? one : more);
    }

    /// <summary>
    /// The names lords earn. Each has a rank; a lord carries the highest they have earned and trades it only for a higher
    /// one, so a name means something and doesn't flicker; most names have a few <see cref="Seats"/> only. A name whose reason is gone (the Unbroken, beaten) is lost.
    /// </summary>
    public static class Epithets
    {
        public const string Bane = "bane";

        /// <summary>How many living lords may carry the same name at once (the Kingslayer and a player's Bane aside).</summary>
        public const int Seats = 3;

        private sealed class Epithet
        {
            public string Id;
            public string Male;
            public string Female;
            public int Rank;
            public string Reason;
            public Func<LordRecord, bool> Earned;
        }

        private static readonly Epithet[] All =
        {
            New("kingslayer", "Kingslayer", null, 9, "who slew a ruler", r => r[Deed.RulersSlain] >= 1),
            New("great", "the Great", null, 9, "after so many great victories", r => r[Deed.Won] >= 25 && r[Deed.GreatWon] >= 6),
            New(Bane, "Bane of", null, 8, "who beat the same player again and again", r => r.BaneOf.Length > 0),
            New("conqueror", "the Conqueror", null, 7, "taker of cities and castles", r => r[Deed.Taken] >= 6),
            New("unbroken", "the Unbroken", null, 7, "never beaten in the field", r => r[Deed.Won] >= 12 && r[Deed.Lost] == 0),
            New("wall", "the Wall", null, 6, "against whom sieges break", r => r[Deed.Held] >= 4),
            New("lionheart", "the Lionheart", null, 6, "who wins where others flee", r => r[Deed.AgainstOdds] >= 4),
            New("headsman", "the Reaper", null, 6, "by whose hand lords die", r => r[Deed.Slain] >= 3),
            New("wolf", "the Wolf", "the She-Wolf", 5, "hunter of lords", r => r[Deed.Captives] >= 8),
            New("victorious", "the Victorious", null, 5, "after one victory upon another", r => r[Deed.Won] >= 12),
            New("ironhand", "Ironhand", null, 4, "for holds taken by storm", r => r[Deed.Taken] >= 3),
            New("bold", "the Bold", null, 4, "for charging the greater host", r => r[Deed.AgainstOdds] >= 2),
            New("red", "the Red", null, 4, "for villages left burning", r => r[Deed.Raids] >= 8),
            New("steadfast", "the Steadfast", null, 4, "for a wall that did not fall", r => r[Deed.Held] >= 2),
            New("fox", "the Fox", "the Vixen", 3, "whom no dungeon holds", r => r[Deed.Escapes] >= 4),
            New("champion", "the Champion", null, 3, "darling of the arenas", r => r[Deed.Tournaments] >= 6),
            New("luckless", "the Luckless", null, 1, "whom fortune forgot", r => r[Deed.Lost] >= 8 && r[Deed.Won] * 4 <= r[Deed.Lost]),
        };

        public static IEnumerable<string> Ids => All.Select(each => each.Id);

        public static int Rank(string id) => Find(id)?.Rank ?? 0;

        /// <summary>Why they are called that, to follow the name.</summary>
        public static string Reason(string id) => Find(id)?.Reason ?? "";

        public static string Text(string id, bool female, string baneOf)
        {
            var found = Find(id);
            if (found == null) return "";
            if (found.Id == Bane) return string.IsNullOrEmpty(baneOf) ? "" : found.Male + " " + baneOf;
            return female && found.Female != null ? found.Female : found.Male;
        }

        public static string Join(string name, string epithet) => string.IsNullOrEmpty(epithet) ? name : name + " " + epithet;

        /// <summary>
        /// The epithet a lord should carry now: the highest earned one above what they have, else the one they have. Among
        /// equals the lord's own id decides.
        /// </summary>
        /// <param name="lord">Whose name it is.</param>
        /// <param name="isTaken">Whether all seats of a name are taken by others; null: none is.</param>
        public static string Choose(LordRecord lord, Func<string, bool> isTaken = null)
        {
            var best = All.Where(each => each.Earned(lord) && (each.Id == lord.Epithet || isTaken == null || !isTaken(each.Id))).OrderByDescending(each => each.Rank)
                .ThenBy(each => StableChoice.Hash(lord.Id + each.Id)).FirstOrDefault();
            var now = Find(lord.Epithet);
            if (now != null && now.Earned(lord)) return best == null || best.Rank <= now.Rank ? now.Id : best.Id;
            return best?.Id ?? ""; // "the Unbroken" ends with the first defeat
        }

        /// <summary>Gives every living lord the name they should carry now, the most famous first.</summary>
        public static void GiveAll(IEnumerable<LordRecord> living)
        {
            var lords = living.OrderByDescending(each => each.Fame).ThenBy(each => each.Id, StringComparer.Ordinal).ToList();
            var holders = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var lord in lords) if (HasOwnByname(lord.Name)) lord.Epithet = "";
            foreach (var lord in lords) if (lord.Epithet.Length > 0 && !lord.Seatless) holders[lord.Epithet] = Holders(lord.Epithet) + 1;
            foreach (var lord in lords)
            {
                if (HasOwnByname(lord.Name)) continue; // they are called something already
                if (lord.Seatless)
                {
                    lord.Epithet = Choose(lord);
                    continue;
                }

                var before = lord.Epithet;
                lord.Epithet = Choose(lord, id => id != Bane && id != "kingslayer" && Holders(id) >= Seats);
                if (lord.Epithet == before) continue;
                if (before.Length > 0) holders[before]--;
                if (lord.Epithet.Length > 0) holders[lord.Epithet] = Holders(lord.Epithet) + 1;
            }

            int Holders(string id) => holders.TryGetValue(id, out var number) ? number : 0;
        }

        /// <summary>Somebody already known by a second name ("Ospak the Robber", "Calytos of the Hand") keeps it.</summary>
        public static bool HasOwnByname(string name)
            => name != null && (name.IndexOf(" the ", StringComparison.OrdinalIgnoreCase) > 0 || name.IndexOf(" of ", StringComparison.OrdinalIgnoreCase) > 0);

        private static Epithet Find(string id) => string.IsNullOrEmpty(id) ? null : Array.Find(All, each => each.Id == id);

        private static Epithet New(string id, string male, string female, int rank, string reason, Func<LordRecord, bool> earned)
            => new Epithet { Id = id, Male = male, Female = female, Rank = rank, Reason = reason, Earned = earned };
    }
}
