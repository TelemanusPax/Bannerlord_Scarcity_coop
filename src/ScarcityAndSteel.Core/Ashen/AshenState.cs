using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Legends;

namespace ScarcityAndSteel.Core.Ashen
{
    /// <summary>Where the story of the Ashen Host stands.</summary>
    public enum AshenPhase
    {
        /// <summary>Nobody has heard of it (again).</summary>
        Quiet = 0,

        /// <summary>Signs are seen; it hasn't landed.</summary>
        Omens = 1,

        /// <summary>It holds land in Calradia.</summary>
        War = 2,

        /// <summary>Broken; its relics remain.</summary>
        Broken = 3,
    }

    /// <summary>One of the Host's lords.</summary>
    public sealed class AshenLord
    {
        public string Id = "";
        public string Name = "";
        public string ClanId = "";

        /// <summary>0: the warlord; 1 and up: a captain; 100 and up: somebody's second.</summary>
        public int Rank;

        /// <summary>Beaten in battle by lords of the AI so far.</summary>
        public int Beaten;

        public bool Fallen;

        public bool IsWarlord => Rank == 0;

        public bool IsCaptain => Rank > 0 && Rank < 100;
    }

    /// <summary>A place the Host took, and the clan that held it before.</summary>
    public sealed class AshenFief
    {
        public string SettlementId = "";
        public string ClanId = "";
    }

    /// <summary>One relic in somebody's hands.</summary>
    public sealed class AshenRelic
    {
        public string Id = "";
        public string BearerId = "";
        public string BearerName = "";
        public int Day;
    }

    /// <summary>A lord who follows a player's beacons.</summary>
    public sealed class AshenCall
    {
        public string PartyId = "";
        public string CallerId = "";
        public int Until;
    }

    /// <summary>What a player has done against the Host.</summary>
    public sealed class AshenDeeds
    {
        public int Battles;
        public int Slain;
        public int Captains;
        public int BeaconDay = -10000;
    }

    /// <summary>The whole story of the Ashen Host as the authority keeps it, saves it and sends it to players: plain lines of text.</summary>
    public sealed class AshenState
    {
        public AshenPhase Phase;

        /// <summary>1 for the first Host, 2 for the next, ...</summary>
        public int Coming;

        /// <summary>The day the present phase began.</summary>
        public int Since;

        /// <summary>The day the next step is due.</summary>
        public int Next;

        public int OmensTold;
        public int WavesLanded;
        public string RealmId = "";
        public string RealmName = "";
        public string SeatId = "";
        public string SeatName = "";

        /// <summary>Soldiers who came ashore, all waves together.</summary>
        public int Landed;

        /// <summary>Soldiers under its banners now (as last counted).</summary>
        public int Men;

        /// <summary>The place its warlord was last seen near, and the men with him.</summary>
        public string WarlordNear = "";

        public int WarlordMen;
        public string BrokenBy = "";
        public int VillagesBurnt;
        public readonly List<AshenLord> Lords = new List<AshenLord>();
        public readonly List<AshenFief> Fiefs = new List<AshenFief>();
        public readonly List<AshenRelic> Relics = new List<AshenRelic>();
        public readonly List<AshenCall> Calls = new List<AshenCall>();
        public readonly Dictionary<string, AshenDeeds> Deeds = new Dictionary<string, AshenDeeds>(StringComparer.Ordinal);

        /// <summary>The last things that happened, newest last: day and text.</summary>
        public readonly List<KeyValuePair<int, string>> News = new List<KeyValuePair<int, string>>();

        public const int KeptNews = 14;

        public AshenLord Warlord => Lords.Find(each => each.IsWarlord);

        public bool IsAshore => Phase == AshenPhase.War;

        public AshenLord LordOf(string heroId) => string.IsNullOrEmpty(heroId) ? null : Lords.Find(each => each.Id == heroId);

        public AshenRelic RelicOf(string id) => Relics.Find(each => each.Id == id);

        /// <summary>Whether this hero carries that relic.</summary>
        public bool Bears(string heroId, string relicId)
        {
            if (string.IsNullOrEmpty(heroId)) return false;
            foreach (var each in Relics)
                if (each.Id == relicId && each.BearerId == heroId) return true;
            return false;
        }

        public AshenDeeds DeedsOf(string playerId)
        {
            if (!Deeds.TryGetValue(playerId, out var deeds)) Deeds[playerId] = deeds = new AshenDeeds();
            return deeds;
        }

        public void Tell(int day, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            News.Add(new KeyValuePair<int, string>(day, Chronicle.Clean(text)));
            if (News.Count > KeptNews) News.RemoveRange(0, News.Count - KeptNews);
        }

        public string Write()
        {
            var text = new StringBuilder();
            Line(text, "V", "1", N((int)Phase), N(Coming), N(Since), N(Next), N(OmensTold), N(WavesLanded), RealmId, RealmName, SeatId, SeatName, N(Landed), N(Men),
                WarlordNear, N(WarlordMen), BrokenBy, N(VillagesBurnt));
            foreach (var each in Lords) Line(text, "L", each.Id, each.Name, each.ClanId, N(each.Rank), N(each.Beaten), each.Fallen ? "1" : "0");
            foreach (var each in Fiefs) Line(text, "F", each.SettlementId, each.ClanId);
            foreach (var each in Relics) Line(text, "R", each.Id, each.BearerId, each.BearerName, N(each.Day));
            foreach (var each in Calls) Line(text, "C", each.PartyId, each.CallerId, N(each.Until));
            foreach (var each in Deeds) Line(text, "D", each.Key, N(each.Value.Battles), N(each.Value.Slain), N(each.Value.Captains), N(each.Value.BeaconDay));
            foreach (var each in News) Line(text, "N", N(each.Key), each.Value);
            return text.ToString();
        }

        public static AshenState Read(string text) => Read(text, out _);

        public static AshenState Read(string text, out int unreadable)
        {
            var state = new AshenState();
            unreadable = 0;
            foreach (var line in (text ?? "").Split('\n'))
            {
                if (line.Length == 0) continue;
                try
                {
                    if (!state.ReadLine(line.Split('\t'))) unreadable++;
                }
                catch (Exception ex) when (ex is FormatException || ex is IndexOutOfRangeException || ex is OverflowException)
                {
                    unreadable++;
                }
            }

            return state;
        }

        private bool ReadLine(string[] f)
        {
            switch (f[0])
            {
                case "V":
                    Phase = (AshenPhase)Math.Max(0, Math.Min(3, I(f[2])));
                    Coming = I(f[3]);
                    Since = I(f[4]);
                    Next = I(f[5]);
                    OmensTold = I(f[6]);
                    WavesLanded = I(f[7]);
                    RealmId = f[8];
                    RealmName = f[9];
                    SeatId = f[10];
                    SeatName = f[11];
                    Landed = I(f[12]);
                    Men = I(f[13]);
                    WarlordNear = f[14];
                    WarlordMen = I(f[15]);
                    BrokenBy = f[16];
                    VillagesBurnt = I(f[17]);
                    return true;
                case "L":
                    Lords.Add(new AshenLord { Id = f[1], Name = f[2], ClanId = f[3], Rank = I(f[4]), Beaten = I(f[5]), Fallen = f[6] == "1" });
                    return true;
                case "F":
                    Fiefs.Add(new AshenFief { SettlementId = f[1], ClanId = f[2] });
                    return true;
                case "R":
                    Relics.Add(new AshenRelic { Id = f[1], BearerId = f[2], BearerName = f[3], Day = I(f[4]) });
                    return true;
                case "C":
                    Calls.Add(new AshenCall { PartyId = f[1], CallerId = f[2], Until = I(f[3]) });
                    return true;
                case "D":
                    Deeds[f[1]] = new AshenDeeds { Battles = I(f[2]), Slain = I(f[3]), Captains = I(f[4]), BeaconDay = I(f[5]) };
                    return true;
                case "N":
                    News.Add(new KeyValuePair<int, string>(I(f[1]), f[2]));
                    return true;
                default:
                    return false;
            }
        }

        private static void Line(StringBuilder text, params string[] fields) => text.Append(string.Join("\t", fields.Select(Chronicle.Clean))).Append('\n');

        private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static int I(string value) => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }
}
