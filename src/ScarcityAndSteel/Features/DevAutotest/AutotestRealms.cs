using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The realms' part of a long test: every ten days each realm's fiefs, men, lords and recruits, with what it has lost
    /// and gained since the table before, and (/sns_autotest_world) every fief that changes hands. It shows whether one
    /// side runs away with the war, and why: bad odds in the field, costly sieges, or too few recruits to make up for them.
    /// </summary>
    internal static class AutotestRealms
    {
        /// <summary>What happened to a realm's men since the last table.</summary>
        private sealed class Flow
        {
            /// <summary>Own men killed: in the open, storming walls, holding walls, at villages and hideouts.</summary>
            internal int Field, Storming, Holding, Elsewhere;

            /// <summary>Enemies killed in the battles this realm's men led.</summary>
            internal int Enemies;

            internal int Recruited;

            internal int LordsTaken, LordsFreed;

            internal int Killed => Field + Storming + Holding + Elsewhere;
        }

        private static readonly Dictionary<string, Flow> Flows = new Dictionary<string, Flow>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> MenBefore = new Dictionary<string, int>(StringComparer.Ordinal);
        private static double _lastTable = -1;

        /// <summary>When each captive lord was taken, and how those freed since the last table got out, with the days they had been held.</summary>
        private static readonly Dictionary<Hero, double> Captives = new Dictionary<Hero, double>();
        private static readonly SortedDictionary<string, List<double>> Freed = new SortedDictionary<string, List<double>>(StringComparer.Ordinal);

        /// <summary>Every fief that changed hands, with its new owner and the day.</summary>
        private static readonly Dictionary<Settlement, (Clan Owner, double Day)> Conquered = new Dictionary<Settlement, (Clan, double)>();

        // ---------------------------------------------------------------- what the test's listeners pass on

        internal static void BattleEnded(MapEvent battle)
        {
            Count(battle, battle.AttackerSide, battle.DefenderSide, attacking: true);
            Count(battle, battle.DefenderSide, battle.AttackerSide, attacking: false);
        }

        private static void Count(MapEvent battle, MapEventSide side, MapEventSide enemies, bool attacking)
        {
            if (side?.Parties == null) return;
            foreach (var party in side.Parties)
            {
                var died = party?.DiedInBattle?.TotalManCount ?? 0;
                if (died == 0) continue;
                var flow = Of(party.Party?.MapFaction);
                if (flow == null) continue;
                if (battle.IsSiegeAssault && attacking) flow.Storming += died;
                else if (battle.IsSiegeAssault || (battle.IsSallyOut && attacking)) flow.Holding += died;
                else if (battle.IsRaid || battle.IsHideoutBattle) flow.Elsewhere += died;
                else flow.Field += died;
            }

            var leader = Of(side.LeaderParty?.MapFaction);
            if (leader == null || enemies?.Parties == null) return;
            foreach (var party in enemies.Parties) leader.Enemies += party?.DiedInBattle?.TotalManCount ?? 0;
        }

        internal static void Recruited(Hero recruiter, Settlement settlement, int men)
        {
            var flow = Of(recruiter?.Clan?.MapFaction ?? settlement?.MapFaction);
            if (flow != null && men > 0) flow.Recruited += men;
        }

        internal static void LordTaken(Hero lord)
        {
            if (lord == null || !lord.IsLord || Captives.ContainsKey(lord)) return;
            Captives[lord] = CampaignTime.Now.ToDays;
            var flow = Of(lord.MapFaction);
            if (flow != null) flow.LordsTaken++;
        }

        internal static void LordFreed(Hero lord, EndCaptivityDetail how)
        {
            if (lord == null || !Captives.TryGetValue(lord, out var taken)) return;
            Captives.Remove(lord);
            if (!Freed.TryGetValue(how.ToString(), out var days)) Freed[how.ToString()] = days = new List<double>();
            days.Add(CampaignTime.Now.ToDays - taken);
            var flow = Of(lord.MapFaction);
            if (flow != null) flow.LordsFreed++;
        }

        private static Flow Of(IFaction faction)
        {
            if (!(faction is Kingdom kingdom)) return null;
            if (!Flows.TryGetValue(kingdom.StringId, out var flow)) Flows[kingdom.StringId] = flow = new Flow();
            return flow;
        }

        internal static void FiefChanged(Settlement fief, Hero from, Hero to, string how)
        {
            if (!AutotestWorld.Requested || fief == null || to?.Clan == null) return;
            Conquered[fief] = (to.Clan, CampaignTime.Now.ToDays);
            Log.Info("[autotest] fief: " + fief.Name + (fief.IsTown ? " (town)" : " (castle)") + " from " + (from?.Clan?.Kingdom?.StringId ?? from?.Clan?.StringId ?? "?") +
                     " to " + (to.Clan.Kingdom?.StringId ?? to.Clan.StringId) + ", " + how + "; people " + (fief.Culture?.StringId ?? "?") + ".");
        }

        // ---------------------------------------------------------------- the tables

        /// <summary>Fiefs, parties, lords and men of a realm right now, for the world report and for the table.</summary>
        internal static string Describe(Kingdom kingdom)
        {
            var fiefs = kingdom.Fiefs;
            var parties = kingdom.AllParties.Where(p => p.IsLordParty).ToList();
            var lords = kingdom.AliveLords.Where(h => !h.IsChild).ToList();
            var volunteers = kingdom.Settlements.Sum(s => s.Notables.Sum(n => n.VolunteerTypes?.Count(v => v != null) ?? 0));
            return fiefs.Count(f => f.IsTown) + " towns, " + fiefs.Count(f => f.IsCastle) + " castles, " + parties.Count + " lord parties with " +
                   parties.Sum(p => p.MemberRoster.TotalManCount) + " men (" + Number(parties.Count == 0 ? 0 : 100 * parties.Average(p => p.PartySizeRatio)) +
                   "% full), garrisons " + Garrisons(kingdom) + ", " + volunteers + " volunteers, " + kingdom.Armies.Count + " armies, strength " +
                   Number(kingdom.CurrentTotalStrength) + ", " + lords.Count(h => h.IsPrisoner) + " of " + lords.Count + " lords captive, " +
                   parties.Count(p => p.Party.IsStarving) + " parties starving";
        }

        /// <summary>One line per living realm: whether the shortage lets one side run away with the war.</summary>
        internal static void LogTable()
        {
            try
            {
                LogConversions();
                LogCaptives();
                var now = CampaignTime.Now.ToDays;
                var days = _lastTable < 0 ? 0 : now - _lastTable;
                var lines = new List<string>();
                foreach (var kingdom in Kingdom.All.Where(k => !k.IsEliminated).OrderBy(k => k.StringId, StringComparer.Ordinal))
                {
                    var wars = Kingdom.All.Count(o => o != kingdom && !o.IsEliminated && o.IsAtWarWith(kingdom));
                    lines.Add("  " + kingdom.StringId + ": " + Describe(kingdom) + ", " + wars + " wars" + Changes(kingdom, days));
                    MenBefore[kingdom.StringId] = Men(kingdom);
                }

                _lastTable = now;
                Flows.Clear();
                Log.Info("[autotest] realms:" + Environment.NewLine + string.Join(Environment.NewLine, lines));
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "realm table");
            }
        }

        /// <summary>"other" is what neither battles nor recruiting explain: men captured, deserted, starved or left with a lost fief, and men freed or given.</summary>
        private static string Changes(Kingdom kingdom, double days)
        {
            if (days < 1 || !MenBefore.TryGetValue(kingdom.StringId, out var before)) return string.Empty;
            var flow = Flows.TryGetValue(kingdom.StringId, out var found) ? found : new Flow();
            var other = Men(kingdom) - before - flow.Recruited + flow.Killed;
            return "; in " + Number(days) + " days " + flow.Killed + " killed (" + flow.Field + " in the open, " + flow.Storming + " storming, " + flow.Holding +
                   " holding walls, " + flow.Elsewhere + " elsewhere), " + flow.Enemies + " enemies killed, " + flow.Recruited + " recruited, " + other.ToString("+0;-0;0", CultureInfo.InvariantCulture) + " other; " +
                   flow.LordsTaken + " lords taken, " + flow.LordsFreed + " freed";
        }

        /// <summary>How long lords stay captive and how they get out: slower escapes and dearer ransoms keep a beaten realm's lords off the field.</summary>
        private static void LogCaptives()
        {
            var now = CampaignTime.Now.ToDays;
            foreach (var lord in Captives.Keys.Where(h => !h.IsAlive || !h.IsPrisoner).ToList()) Captives.Remove(lord);
            Log.Info("[autotest] captive lords: " + Captives.Count + (Captives.Count == 0 ? string.Empty : ", held " + Number(Captives.Values.Average(d => now - d)) +
                     " days so far, the longest " + Number(Captives.Values.Max(d => now - d))) + "; freed since the last table: " +
                     (Freed.Count == 0 ? "none" : string.Join(", ", Freed.Select(f => f.Key + " " + f.Value.Count + " (after " + Number(f.Value.Average()) + " days)"))) + ".");
            Freed.Clear();
        }

        /// <summary>Middle-earth: a conquered fief takes on its new lords' people after TAOM's day of holding it. Nothing may undo that.</summary>
        private static void LogConversions()
        {
            var held = Conquered.Where(c => c.Key.OwnerClan == c.Value.Owner && CampaignTime.Now.ToDays - c.Value.Day >= 3).Select(c => c.Key).ToList();
            if (held.Count == 0) return;
            var others = held.Where(f => f.Culture != f.OwnerClan.Culture).ToList();
            Log.Info("[autotest] conquered fiefs held for three days: " + held.Count + ", " + (held.Count - others.Count) + " of them with their lords' people" +
                     (others.Count == 0 ? "." : "; others: " + string.Join(", ", others.Select(f => f.Name + " (" + f.Culture?.StringId + ", lords " + f.OwnerClan.Culture?.StringId + ")")) + "."));
        }

        private static int Garrisons(Kingdom kingdom) => kingdom.Fiefs.Sum(f => f.GarrisonParty?.MemberRoster.TotalManCount ?? 0);

        private static int Men(Kingdom kingdom) => kingdom.AllParties.Where(p => p.IsLordParty).Sum(p => p.MemberRoster.TotalManCount) + Garrisons(kingdom);

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
