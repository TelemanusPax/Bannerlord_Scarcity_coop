using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ScarcityAndSteel.Core.Coop;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using RecruitPlayers = ScarcityAndSteel.Features.Recruitment.PlayerHeroes;
using SkillPlayers = ScarcityAndSteel.Features.Skills.PlayerHeroes;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// CO46: on Coop's server, the log says what list a player's party would take into a battle (<see cref="BattleLists"/>):
    /// when the party comes into a battle, when Coop readies the battle because a player starts it, and whenever the party's
    /// battle roster changes after that in a way that matters (built again, cut for an auto-resolve, a hero's place, nobody
    /// left), with what changed it. A list that would come out empty before any fighting is a warning with all the game holds
    /// about the party. It only writes to the log; Coop is not touched.
    /// </summary>
    public sealed class BattleListsFeature : Feature
    {
        internal const string FeatureId = "coop.battle_lists";

        public override string Id => FeatureId;

        public override void OnApplicationTick(float dt) => BattleListWatch.Tick(dt);

        public override void OnGameEnd(Game game) => BattleListWatch.Forget();

        public override string Describe() => BattleListWatch.Describe();
    }

    internal static class BattleListWatch
    {
        private const float CheckSeconds = 1f;
        private const int MaxLines = 400;

        private static readonly object Gate = new object();

        // The battle parties of players' parties in a battle now, with what was last said about each.
        private static readonly Dictionary<MapEventParty, string> Said = new Dictionary<MapEventParty, string>();
        private static volatile int _watching;
        private static float _sinceCheck;
        private static int _lines;
        private static int _readied;
        private static int _empty;

        private static bool _lockLookedUp;
        private static AccessTools.FieldRef<MapEventSide, bool> _locked;
        private static bool _optionLookedUp;
        private static FieldInfo _options;
        private static PropertyInfo _woundedEntry;

        internal static string Describe()
            => NetworkRole.IsCoopServer ? _readied + " battle start(s) of players checked, " + _empty + " list(s) that would be empty" : null;

        internal static void Forget()
        {
            lock (Gate)
            {
                Said.Clear();
                _watching = 0;
                _lines = 0;
            }
        }

        /// <summary>After the game readied one side of a battle for a mission. On the server Coop does that when a player starts the battle.</summary>
        internal static void Readied(MapEventSide side)
        {
            if (!NetworkRole.IsCoopServer || side?.Parties == null) return;
            foreach (var battle in side.Parties)
            {
                if (!IsPlayers(battle)) continue;
                _readied++;
                Check(battle, "when Coop readied the battle", false, true);
            }
        }

        /// <summary>After the game set one side of a battle up for an auto-resolve, which cuts every battle roster to the men picked for it.</summary>
        internal static void SimulationSetUp(MapEventSide side)
        {
            if (_watching == 0 || !NetworkRole.IsCoopServer || side?.Parties == null) return;
            foreach (var battle in side.Parties)
                if (IsWatched(battle))
                    Check(battle, "after an auto-resolve was set up", true, false);
        }

        /// <summary>After the game built a battle roster again from its party.</summary>
        internal static void Rebuilt(MapEventParty battle)
        {
            if (_watching == 0 || !NetworkRole.IsCoopServer || !IsWatched(battle)) return;
            Check(battle, "after it was built again", true, false);
        }

        /// <summary>Once a second on the server, also while Coop holds the time: players' parties coming into a battle, and what changed since.</summary>
        internal static void Tick(float dt)
        {
            _sinceCheck += dt;
            if (_sinceCheck < CheckSeconds) return;
            _sinceCheck = 0;
            if (!NetworkRole.IsCoopServer) return;
            try
            {
                var campaign = Campaign.Current;
                if (campaign == null) return;
                var now = new HashSet<MapEventParty>();
                foreach (var party in PlayerParties.Of(campaign))
                {
                    var battle = BattlePartyOf(party);
                    if (battle == null) continue;
                    now.Add(battle);
                    Check(battle, "now", false, false);
                }

                lock (Gate)
                {
                    var gone = new List<MapEventParty>();
                    foreach (var battle in Said.Keys)
                        if (!now.Contains(battle)) gone.Add(battle);
                    foreach (var battle in gone) Said.Remove(battle);
                    _watching = Said.Count;
                }
            }
            catch (Exception ex)
            {
                Log.Error(BattleListsFeature.FeatureId, ex, "check");
            }
        }

        private static void Check(MapEventParty battle, string when, bool withCaller, bool always)
        {
            try
            {
                var option = WoundedPlayersFight();
                var tally = new BattleListTally();
                var others = new BattleListTally();
                var heroes = new List<string>();
                var places = new List<string>();
                var fought = false;
                var troops = battle.Troops;
                if (troops != null)
                    foreach (var element in troops)
                    {
                        var hero = element.Troop?.HeroObject;
                        var playersHero = hero != null && RecruitPlayers.IsHumanPlayer(hero);
                        var entry = BattleLists.Decide(element.Troop != null, element.IsKilled, element.IsRouted, element.IsWounded, playersHero, option != false);
                        tally.Add(entry);
                        fought |= entry == BattleLists.Entry.Killed || entry == BattleLists.Entry.Routed;
                        if (hero == null)
                        {
                            others.Add(entry);
                            continue;
                        }

                        places.Add(hero.StringId + ":" + entry);
                        heroes.Add(hero.StringId + " " + BattleLists.Describe(entry) + " (" + Health(hero) + (playersHero ? ", a player's" : string.Empty) + ")");
                    }

                fought |= battle.WoundedInBattle.TotalManCount > 0 || battle.DiedInBattle.TotalManCount > 0;
                var side = battle.Party?.MapEventSide;
                var locked = side == null ? null : Locked(side);
                var key = (troops == null ? 0 : RuntimeHelpers.GetHashCode(troops)) + "|" + tally.Total + "|" + (tally.Taking == 0) + "|" + locked + "|" + string.Join(",", places);
                lock (Gate)
                {
                    if (!always && Said.TryGetValue(battle, out var last) && last == key) return;
                    Said[battle] = key;
                    _watching = Said.Count;
                }

                var caller = withCaller ? Caller() : null;
                var party = battle.Party?.MobileParty;
                var line = "[" + BattleListsFeature.FeatureId + "] " + (party?.StringId ?? "a party") + " in " + EventId(party) + " (" + battle.Party?.Side + ") " + when + ": " + tally +
                           "; heroes " + (heroes.Count == 0 ? "none" : string.Join(", ", heroes)) + "; " + others.Total + " other men" +
                           (locked == true ? "; its side's men are fixed for an auto-resolve" : string.Empty) + (caller != null ? "; by " + caller : string.Empty);
                if (tally.Taking > 0 || (fought && !always))
                {
                    Write(line + ".", false);
                    return;
                }

                _empty++;
                Write(line + "; its party holds " + Members(party) + "; wounded in this battle " + battle.WoundedInBattle.TotalManCount + ", died " + battle.DiedInBattle.TotalManCount +
                      "; Coop lets wounded players fight: " + (option == null ? "unknown" : option.Value ? "yes" : "no") +
                      ". A list Coop makes from this is empty, and the player's game leaves the battle (\"your party's troop reserve was not received\").", true);
            }
            catch (Exception ex)
            {
                Log.Error(BattleListsFeature.FeatureId, ex, "check " + when);
            }
        }

        /// <summary>A player's party, or a party with a player's hero in it or on its battle roster, by Coop's own registry.</summary>
        private static bool IsPlayers(MapEventParty battle)
        {
            var party = battle?.Party?.MobileParty;
            if (party == null) return false;
            if (SkillPlayers.IsPlayerParty(party)) return true;
            foreach (var element in party.MemberRoster.GetTroopRoster())
                if (element.Character?.HeroObject != null && RecruitPlayers.IsHumanPlayer(element.Character.HeroObject)) return true;
            if (battle.Troops == null) return false;
            foreach (var element in battle.Troops)
                if (element.Troop?.HeroObject != null && RecruitPlayers.IsHumanPlayer(element.Troop.HeroObject)) return true;
            return false;
        }

        private static bool IsWatched(MapEventParty battle)
        {
            if (battle == null) return false;
            lock (Gate) return Said.ContainsKey(battle);
        }

        private static MapEventParty BattlePartyOf(MobileParty party)
        {
            var side = party?.Party?.MapEventSide;
            if (side?.Parties == null) return null;
            foreach (var battle in side.Parties)
                if (battle.Party == party.Party) return battle;
            return null;
        }

        private static string EventId(MobileParty party)
        {
            var id = party?.MapEvent?.StringId;
            return string.IsNullOrEmpty(id) ? "a battle without an id" : id;
        }

        private static string Health(Hero hero) => hero.HitPoints + "/" + hero.MaxHitPoints + ", wounded at " + hero.WoundedHealthLimit;

        private static string Members(MobileParty party)
        {
            if (party == null) return "nobody on the map";
            var heroes = new List<string>();
            foreach (var element in party.MemberRoster.GetTroopRoster())
            {
                var hero = element.Character?.HeroObject;
                if (hero != null) heroes.Add(hero.StringId + " " + Health(hero) + (hero.PartyBelongedTo == party ? string.Empty : ", belonging to " + (hero.PartyBelongedTo?.StringId ?? "no party")));
            }

            return "heroes " + (heroes.Count == 0 ? "none" : string.Join(", ", heroes)) + " and " + party.MemberRoster.TotalRegulars + " other men (" +
                   party.MemberRoster.TotalWoundedRegulars + " wounded)";
        }

        /// <summary>Whether the game has fixed the side's men for an auto-resolve (its own flag), or null if this game has no such flag.</summary>
        private static bool? Locked(MapEventSide side)
        {
            if (!_lockLookedUp)
            {
                _lockLookedUp = true;
                try
                {
                    if (AccessTools.Field(typeof(MapEventSide), "_troopAllocationsLocked") != null)
                        _locked = AccessTools.FieldRefAccess<MapEventSide, bool>("_troopAllocationsLocked");
                }
                catch (Exception)
                {
                    _locked = null;
                }
            }

            return _locked == null ? (bool?)null : _locked(side);
        }

        /// <summary>
        /// Coop's option that lets a wounded player's hero fight (GameInterface.Configuration.ModConfigProvider.ModOptions
        /// .PlayerWoundedBattleEntry), read by name; null if this Coop has none. check-coop.ps1 checks that it is found.
        /// </summary>
        internal static bool? WoundedPlayersFight()
        {
            try
            {
                if (!_optionLookedUp)
                {
                    _optionLookedUp = true;
                    var type = AccessTools.TypeByName("GameInterface.Configuration.ModConfigProvider");
                    _options = type == null ? null : AccessTools.Field(type, "ModOptions");
                    _woundedEntry = _options == null ? null : AccessTools.Property(_options.FieldType, "PlayerWoundedBattleEntry");
                    if (_woundedEntry == null && NetworkRole.CoopActive)
                        Log.Warn("[" + BattleListsFeature.FeatureId + "] Coop's option for wounded players not found; the check takes it as on.");
                }

                if (_woundedEntry == null) return null;
                return _woundedEntry.GetValue(_options.GetValue(null)) is bool on ? on : (bool?)null;
            }
            catch (Exception ex)
            {
                Log.Error(BattleListsFeature.FeatureId, ex, "Coop's option for wounded players");
                return null;
            }
        }

        private static string Caller()
        {
            var names = new List<string>();
            foreach (var frame in new StackTrace(2, false).GetFrames() ?? Array.Empty<StackFrame>())
            {
                var method = frame.GetMethod();
                if (method == null) continue;
                var type = method.DeclaringType?.Name ?? string.Empty;
                if (type.StartsWith("BattleList", StringComparison.Ordinal)) continue;
                names.Add((type.Length == 0 ? string.Empty : type + ".") + method.Name);
                if (names.Count == 6) break;
            }

            return string.Join(" < ", names);
        }

        private static void Write(string line, bool warn)
        {
            int count;
            lock (Gate) count = ++_lines;
            if (count > MaxLines) return;
            if (count == MaxLines) line += " (no more lines from this check until the next game)";
            if (warn) Log.Warn(line);
            else Log.Info(line);
        }
    }

    /// <summary>CO46: Coop readies a battle on its server when a player starts it.</summary>
    [HarmonyPatch(typeof(MapEventSide), "MakeReadyForMission")]
    internal static class BattleListsReadyPatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled;

        private static void Postfix(MapEventSide __instance)
        {
            try
            {
                BattleListWatch.Readied(__instance);
            }
            catch (Exception ex)
            {
                Log.Error(BattleListsFeature.FeatureId, ex, "battle readied");
            }
        }
    }

    /// <summary>CO46: an auto-resolve set up for a side cuts its battle rosters to the men picked for it.</summary>
    [HarmonyPatch(typeof(MapEventSide), "MakeReadyForSimulation")]
    internal static class BattleListsSimulationPatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled;

        private static void Postfix(MapEventSide __instance)
        {
            try
            {
                BattleListWatch.SimulationSetUp(__instance);
            }
            catch (Exception ex)
            {
                Log.Error(BattleListsFeature.FeatureId, ex, "auto-resolve set up");
            }
        }
    }

    /// <summary>CO46: the game builds a battle roster again from its party.</summary>
    [HarmonyPatch(typeof(MapEventParty), nameof(MapEventParty.Update))]
    internal static class BattleListsRebuiltPatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled;

        private static void Postfix(MapEventParty __instance)
        {
            try
            {
                BattleListWatch.Rebuilt(__instance);
            }
            catch (Exception ex)
            {
                Log.Error(BattleListsFeature.FeatureId, ex, "battle roster built again");
            }
        }
    }
}
