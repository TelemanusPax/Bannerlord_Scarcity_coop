using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The whole world in the co-op test (<see cref="AutotestJoin"/>), every campaign day and once more when time stands
    /// still at the end: the server describes it in some numbers and in lists (who owns which fief, which realms are at war,
    /// which realm each clan serves, which lords are captive, who fights whom), and the player's game compares them with its own when the
    /// answer comes. Coop keeps them equal, so a number that drifts apart from day to day, or an entry of a list that stays
    /// different, shows something that happens in one of the two games only. Both games' memory stands in the line too.
    /// </summary>
    internal static class AutotestSync
    {
        internal const string Topic = "autotest.sync";

        /// <summary>The last comparison, with time standing still in both games.</summary>
        internal const string End = "end";

        private const string List = "list:";
        private const double WorthNoting = 0.02;
        private const int MostShown = 8;

        private static readonly Dictionary<string, Func<Dictionary<string, string>>> Lists = new Dictionary<string, Func<Dictionary<string, string>>>(StringComparer.Ordinal)
        {
            { "fiefs", () => Town.AllFiefs.ToDictionary(f => f.Settlement.StringId, f => f.OwnerClan?.StringId ?? "nobody") },
            { "peoples", () => Town.AllFiefs.ToDictionary(f => f.Settlement.StringId, f => f.Culture?.StringId ?? "none") },
            { "clans", () => Clan.All.Where(c => !c.IsEliminated).ToDictionary(c => c.StringId, c => c.Kingdom?.StringId ?? "free") },
            { "wars", Wars },
            { "battles", Battles },
            { "captives", () => Hero.AllAliveHeroes.Where(h => h.IsLord && h.IsPrisoner).ToDictionary(h => h.StringId, h => "captive") }
        };

        /// <summary>The entries of each list that differed the last time, and those that did so twice in a row or at the end.</summary>
        private static readonly Dictionary<string, HashSet<string>> Apart = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        private static readonly SortedSet<string> Staying = new SortedSet<string>(StringComparer.Ordinal);
        private static int _compared;

        internal static void Ask(int day) => SnsNet.Query(Topic, "day" + day.ToString(CultureInfo.InvariantCulture));

        /// <summary>The server.</summary>
        internal static string Answer(SnsRequest request)
        {
            var asked = request.Key.StartsWith(List, StringComparison.Ordinal) ? request.Key.Split(':')[1] : null;
            if (asked != null) return Lists.TryGetValue(asked, out var list) ? Join(list()) : string.Empty;
            return Join(Describe());
        }

        /// <summary>The player's game: an answer has arrived.</summary>
        internal static void OnStateReceived(string topic, string key)
        {
            if (topic != Topic) return;
            try
            {
                var theirs = AutotestServe.Read(Topic, key);
                if (key.StartsWith(List, StringComparison.Ordinal)) CompareList(key.Split(':')[1], key.EndsWith(":" + End, StringComparison.Ordinal), theirs);
                else CompareNumbers(key, theirs);
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "comparing the world with the server's");
            }
        }

        private static void CompareNumbers(string when, Dictionary<string, string> theirs)
        {
            _compared++;
            var same = new List<string>();
            var different = new List<string>();
            foreach (var mine in Describe())
            {
                theirs.TryGetValue(mine.Key, out var there);
                if (Lists.ContainsKey(mine.Key))
                {
                    if (there == mine.Value)
                    {
                        Apart.Remove(mine.Key);
                        same.Add(mine.Key);
                    }
                    else SnsNet.Query(Topic, List + mine.Key + ":" + when);
                    continue;
                }

                if (there == mine.Value) same.Add(mine.Key + " " + mine.Value);
                else different.Add((Far(there, mine.Value) ? "(!) " : string.Empty) + mine.Key + " " + there + " there, " + mine.Value + " here");
            }

            Log.Info("[autotest] the world in both games (" + when + "): the same " + string.Join(", ", same) + "; not quite the same " + string.Join("; ", different) + ".");
        }

        private static void CompareList(string name, bool atTheEnd, Dictionary<string, string> theirs)
        {
            var mine = Lists[name]();
            var apart = new HashSet<string>(mine.Keys.Union(theirs.Keys).Where(k => Of(mine, k) != Of(theirs, k)), StringComparer.Ordinal);
            var before = Apart.TryGetValue(name, out var last) ? last : new HashSet<string>(StringComparer.Ordinal);
            Apart[name] = apart;
            if (apart.Count == 0) return;
            foreach (var entry in apart.Where(e => atTheEnd || before.Contains(e))) Staying.Add(name + " " + entry);
            Log.Warn("[autotest] the world in both games: " + apart.Count + " of the " + name + " differ" + (atTheEnd ? " at the end" : ", " + apart.Count(before.Contains) + " of them since the last time") + ": " +
                     string.Join(", ", apart.OrderBy(e => e, StringComparer.Ordinal).Take(MostShown).Select(e => e + " (" + Of(theirs, e) + " there, " + Of(mine, e) + " here)")) +
                     (apart.Count > MostShown ? ", ..." : string.Empty) + ".");
        }

        /// <summary>After the last comparison. TAOM itself leaves a conquered fief's new people to the server (docs/features/middle-earth.md), so that isn't held against this mod.</summary>
        internal static void Verdict()
        {
            var wrong = Staying.Where(e => !GameWorld.MiddleEarth || !e.StartsWith("peoples ", StringComparison.Ordinal)).ToList();
            AutotestJoin.Check("the world stayed the same in both games (" + _compared + " looks at the fiefs, wars, clans, captive lords and battles)", _compared > 0 && wrong.Count == 0,
                _compared == 0 ? "the server never described it" : wrong.Count + " entries differ: " + string.Join(", ", wrong.Take(MostShown)));
        }

        private static List<KeyValuePair<string, string>> Describe()
        {
            var campaign = Campaign.Current;
            // Not the game's lists of lords' parties and the like: Coop adds new parties to a player's game without sorting them in.
            var parties = campaign.MobileParties;
            var lords = parties.Where(p => p.IsLordParty).ToList();
            var fiefs = Town.AllFiefs.ToList();
            var values = new List<KeyValuePair<string, string>>();
            void Add(string name, double value, string format = "0") => values.Add(new KeyValuePair<string, string>(name, value.ToString(format, CultureInfo.InvariantCulture)));
            Add("parties", parties.Count);
            Add("lord parties", lords.Count);
            Add("lords' men", lords.Sum(p => p.MemberRoster.TotalManCount));
            Add("their wounded", lords.Sum(p => p.MemberRoster.TotalWounded));
            Add("their prisoners", lords.Sum(p => p.PrisonRoster.TotalManCount));
            Add("garrison men", parties.Where(p => p.IsGarrison).Sum(p => p.MemberRoster.TotalManCount));
            Add("militia", parties.Where(p => p.IsMilitia).Sum(p => p.MemberRoster.TotalManCount));
            Add("caravans", parties.Count(p => p.IsCaravan));
            Add("villager parties", parties.Count(p => p.IsVillager));
            Add("bandit parties", parties.Count(p => p.IsBandit));
            Add("parties in a battle", parties.Count(p => p.MapEvent != null));
            Add("recruits in towns", Recruits(s => s.IsTown));
            Add("in villages", Recruits(s => s.IsVillage));
            Add("in castles", Recruits(s => s.IsCastle));
            Add("armies", Kingdom.All.Sum(k => k.Armies.Count));
            Add("sieges", Settlement.All.Count(s => s.IsUnderSiege));
            Add("food", fiefs.Sum(f => f.FoodStocks));
            Add("prosperity", fiefs.Sum(f => f.Prosperity));
            Add("loyalty", fiefs.Count == 0 ? 0 : fiefs.Average(f => f.Loyalty), "0.0");
            Add("hearths", Village.All.Sum(v => v.Hearth));
            Add("clans' gold", Clan.All.Where(c => !c.IsEliminated).Sum(c => (double)c.Gold));
            using (var process = Process.GetCurrentProcess()) Add("memory in MB", process.PrivateMemorySize64 / (double)(1 << 20));
            foreach (var list in Lists) values.Add(new KeyValuePair<string, string>(list.Key, Mark(list.Value())));
            return values;
        }

        private static int Recruits(Func<Settlement, bool> kind) => Settlement.All.Where(kind).Sum(s => s.Notables.Sum(n => n.VolunteerTypes?.Count(v => v != null) ?? 0));

        private static Dictionary<string, string> Wars()
        {
            var realms = Kingdom.All.Where(k => !k.IsEliminated).OrderBy(k => k.StringId, StringComparer.Ordinal).ToList();
            var wars = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < realms.Count; i++)
                for (var j = i + 1; j < realms.Count; j++)
                    if (realms[i].IsAtWarWith(realms[j])) wars[realms[i].StringId + "/" + realms[j].StringId] = "war";
            return wars;
        }

        /// <summary>Who fights whom where. A battle of an hour or two can be missing on one side; one that stays different is a battle whose end a game never heard of.</summary>
        private static Dictionary<string, string> Battles()
        {
            var battles = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var battle in Campaign.Current.MapEventManager.MapEvents)
            {
                if (battle.IsFinalized) continue;
                battles[Name(battle.AttackerSide) + "/" + Name(battle.DefenderSide)] = battle.EventType + " " + Math.Floor(battle.BattleStartTime.ToDays).ToString("0", CultureInfo.InvariantCulture);
            }

            return battles;
        }

        private static string Name(TaleWorlds.CampaignSystem.MapEvents.MapEventSide side)
        {
            var party = side?.LeaderParty;
            return party == null ? "nobody" : party.IsSettlement ? party.Settlement.StringId : party.MobileParty?.StringId ?? "nobody";
        }

        private static string Join(IEnumerable<KeyValuePair<string, string>> values) => string.Join(";", values.Select(v => v.Key + "=" + v.Value));

        /// <summary>The same text gives the same mark in both games: the count and a checksum.</summary>
        private static string Mark(Dictionary<string, string> list)
        {
            var sum = 2166136261u;
            foreach (var c in Join(list.OrderBy(e => e.Key, StringComparer.Ordinal))) sum = unchecked((sum ^ c) * 16777619u);
            return list.Count.ToString(CultureInfo.InvariantCulture) + " " + sum.ToString("x8", CultureInfo.InvariantCulture);
        }

        private static string Of(Dictionary<string, string> list, string entry) => list.TryGetValue(entry, out var value) ? value : "-";

        private static bool Far(string there, string here)
            => !double.TryParse(there, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) || !double.TryParse(here, NumberStyles.Float, CultureInfo.InvariantCulture, out var b) ||
               Math.Abs(a - b) > WorthNoting * Math.Max(Math.Abs(a), Math.Abs(b));
    }
}
