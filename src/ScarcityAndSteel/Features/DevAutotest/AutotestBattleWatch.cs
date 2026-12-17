using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_serve only: what the Coop server's battle roster of a player's party holds, each time the game
    /// builds it again and each time it changes, with what asked for it. Coop fields a player's men from that roster
    /// alone; when none of them is fit, the player's game ends the battle with "your party's troop reserve was not
    /// received". A test run's log, nothing more.
    /// </summary>
    internal static class AutotestBattleWatch
    {
        private static readonly AccessTools.FieldRef<MapEventSide, bool> Locked = AccessTools.FieldRefAccess<MapEventSide, bool>("_troopAllocationsLocked");
        private static readonly Dictionary<string, string> Seen = new Dictionary<string, string>(StringComparer.Ordinal);
        // Replaced whole each tick, never changed once set: the game may set a hero's health off its main thread.
        private static volatile HashSet<Hero> _watched = new HashSet<Hero>();
        private static readonly Func<TroopRoster, PartyBase> OwnerOf =
            AccessTools.MethodDelegate<Func<TroopRoster, PartyBase>>(AccessTools.PropertyGetter(typeof(TroopRoster), "OwnerParty"));
        private static int _lines;
        private static bool _playerTestLookedUp;
        private static Func<Hero, bool> _isPlayerHero;

        internal static void Prepare(Harmony harmony)
        {
            if (!AutotestServe.Requested) return;
            Patch(harmony, AccessTools.Method(typeof(MapEventParty), nameof(MapEventParty.Update)), nameof(AfterUpdate));
            Patch(harmony, AccessTools.Method(typeof(MapEventSide), "MakeReadyForSimulation"), nameof(AfterReadyForSimulation));
            Patch(harmony, AccessTools.Method(typeof(MapEventParty), nameof(MapEventParty.OnTroopWounded)), nameof(AfterWounded));
            Patch(harmony, AccessTools.Method(typeof(MapEventParty), nameof(MapEventParty.OnTroopKilled)), nameof(AfterKilled));
            Patch(harmony, AccessTools.Method(typeof(MapEventParty), nameof(MapEventParty.OnTroopRouted)), nameof(AfterRouted));
            var hitPoints = AccessTools.PropertySetter(typeof(Hero), nameof(Hero.HitPoints));
            if (hitPoints != null)
                harmony.Patch(hitPoints, new HarmonyMethod(AccessTools.Method(typeof(AutotestBattleWatch), nameof(BeforeHitPoints))),
                    new HarmonyMethod(AccessTools.Method(typeof(AutotestBattleWatch), nameof(AfterHitPoints))));
            Patch(harmony, AccessTools.Method(typeof(TroopRoster), nameof(TroopRoster.AddToCounts),
                new[] { typeof(CharacterObject), typeof(int), typeof(bool), typeof(int), typeof(int), typeof(bool), typeof(int) }), nameof(AfterAddToCounts));
        }

        /// <summary>A watched hero's health falling, or reaching the wounded limit, with what set it.</summary>
        private static void BeforeHitPoints(Hero __instance, out int __state) => __state = __instance?.HitPoints ?? 0;

        private static void AfterHitPoints(Hero __instance, int __state)
        {
            if (__instance == null || !_watched.Contains(__instance)) return;
            var now = __instance.HitPoints;
            if (now >= __state || (now > __instance.WoundedHealthLimit && __state - now < 5)) return;
            Write(__instance.StringId + "'s health " + __state + " -> " + now + " (wounded at " + __instance.WoundedHealthLimit + ") by " + Caller());
        }

        /// <summary>A hero coming into or leaving a player's party, with what moved him.</summary>
        private static void AfterAddToCounts(TroopRoster __instance, CharacterObject character, int count, int woundedCount)
        {
            if (character == null || !character.IsHero || (count == 0 && woundedCount == 0)) return;
            var party = __instance == null ? null : OwnerOf(__instance)?.MobileParty;
            if (party == null || __instance != party.MemberRoster || !PlayerParties.Of(Campaign.Current).Contains(party)) return;
            Write(character.StringId + " " + (count > 0 ? "came into " : count < 0 ? "left " : "changed in ") + party.StringId + " (count " + count + ", wounded " + woundedCount + ") by " + Caller());
        }

        private static void Patch(Harmony harmony, System.Reflection.MethodInfo target, string postfix)
        {
            if (target == null)
            {
                Log.Warn("[autotest] battle watch: no method for " + postfix + "; that part is not watched.");
                return;
            }

            harmony.Patch(target, postfix: new HarmonyMethod(AccessTools.Method(typeof(AutotestBattleWatch), postfix)));
        }

        /// <summary>Each server tick: a line whenever a player's party, its heroes' health or its battle roster changes.</summary>
        internal static void Tick()
        {
            try
            {
                var campaign = Campaign.Current;
                if (campaign == null) return;
                var watched = new HashSet<Hero>();
                foreach (var party in PlayerParties.Of(campaign))
                {
                    if (party == null) continue;
                    foreach (var element in party.MemberRoster.GetTroopRoster())
                        if (element.Character?.HeroObject != null) watched.Add(element.Character.HeroObject);
                    var battle = party.Party.MapEventSide?.Parties.FirstOrDefault(p => p.Party == party.Party);
                    var text = Heroes(party) + (party.MapEvent == null ? "; no battle" : "; in " + party.MapEvent.StringId + " as " + party.Party.Side + ": " + Roster(battle));
                    if (Seen.TryGetValue(party.StringId, out var last) && last == text) continue;
                    Seen[party.StringId] = text;
                    Write(party.StringId + " now: " + text);
                }

                _watched = watched;
            }
            catch (Exception e)
            {
                Write("tick failed: " + e.GetType().Name + " " + e.Message);
            }
        }

        private static void AfterUpdate(MapEventParty __instance) => Note(__instance, "built again");

        private static void AfterReadyForSimulation(MapEventSide __instance)
        {
            if (__instance?.Parties == null) return;
            foreach (var party in __instance.Parties) Note(party, "made ready for an auto-resolve");
        }

        private static void AfterWounded(MapEventParty __instance, UniqueTroopDescriptor troopSeed) => Note(__instance, "a man wounded (" + Troop(__instance, troopSeed) + ")");

        private static void AfterKilled(MapEventParty __instance, UniqueTroopDescriptor troopSeed) => Note(__instance, "a man killed (" + Troop(__instance, troopSeed) + ")");

        private static void AfterRouted(MapEventParty __instance, UniqueTroopDescriptor troopSeed) => Note(__instance, "a man routed (" + Troop(__instance, troopSeed) + ")");

        private static void Note(MapEventParty battle, string what)
        {
            try
            {
                var party = battle?.Party?.MobileParty;
                if (party == null || !PlayerParties.Of(Campaign.Current).Contains(party)) return;
                Write(party.StringId + "'s battle roster " + what + " by " + Caller() + ": " + Roster(battle) + "; " + Heroes(party));
            }
            catch (Exception e)
            {
                Write("note failed: " + e.GetType().Name + " " + e.Message);
            }
        }

        private static string Troop(MapEventParty battle, UniqueTroopDescriptor seed)
        {
            foreach (var element in battle.Troops)
                if (element.Descriptor.Equals(seed)) return element.Troop?.StringId ?? "?";
            return "not in the roster";
        }

        private static string Roster(MapEventParty battle)
        {
            if (battle == null) return "no battle party";
            var troops = battle.Troops;
            if (troops == null) return "no roster";
            var heroes = new List<string>();
            int count = 0, ready = 0;
            foreach (var element in troops)
            {
                count++;
                var state = element.IsKilled ? "killed" : element.IsRouted ? "routed" : element.IsWounded ? "wounded" : "ready";
                if (state == "ready") ready++;
                if (element.Troop?.IsHero == true) heroes.Add(element.Troop.StringId + " " + state + (element.Troop.HeroObject != null ? PlayerMark(element.Troop.HeroObject) : ", no hero"));
            }

            var side = battle.Party.MapEventSide;
            return "roster #" + RuntimeHelpers.GetHashCode(troops) + " of " + count + ", " + ready + " ready, heroes [" + string.Join(", ", heroes) + "], wounded in battle " +
                   battle.WoundedInBattle.TotalManCount + ", died " + battle.DiedInBattle.TotalManCount + ", side locked " + (side != null && Locked(side));
        }

        private static string Heroes(MobileParty party)
        {
            var heroes = new List<string>();
            foreach (var element in party.MemberRoster.GetTroopRoster())
            {
                var hero = element.Character?.HeroObject;
                if (hero != null)
                    heroes.Add(hero.StringId + " " + hero.HitPoints + "/" + hero.MaxHitPoints + " (wounded at " + hero.WoundedHealthLimit + PlayerMark(hero) +
                               (element.Character != hero.CharacterObject ? ", listed as " + element.Character.StringId : string.Empty) + ")");
            }

            return "heroes " + (heroes.Count == 0 ? "none" : string.Join(", ", heroes)) + ", " + party.MemberRoster.TotalRegulars + " other men";
        }

        /// <summary>
        /// Whether Coop counts the hero as a player's own, by its own test (looked up by name, so nothing without Coop): a
        /// wounded hero enters a battle only as a player's, and Coop keeps a player's hero out of an auto-resolve.
        /// </summary>
        private static string PlayerMark(Hero hero)
        {
            if (!_playerTestLookedUp)
            {
                _playerTestLookedUp = true;
                var type = AccessTools.TypeByName("GameInterface.Services.Heroes.Extensions.HeroExtensions");
                var method = type == null ? null : AccessTools.Method(type, "IsPlayerHero", new[] { typeof(Hero) });
                if (method != null) _isPlayerHero = AccessTools.MethodDelegate<Func<Hero, bool>>(method);
            }

            if (_isPlayerHero == null) return string.Empty;
            try
            {
                return _isPlayerHero(hero) ? ", a player's" : ", nobody's";
            }
            catch (Exception e)
            {
                return ", player test failed: " + e.GetType().Name;
            }
        }

        private static string Caller()
        {
            var names = new List<string>();
            foreach (var frame in new StackTrace(3, false).GetFrames() ?? Array.Empty<StackFrame>())
            {
                var method = frame.GetMethod();
                if (method == null) continue;
                var name = (method.DeclaringType?.Name ?? "?") + "." + method.Name;
                if (name.StartsWith("AutotestBattleWatch", StringComparison.Ordinal)) continue;
                names.Add(name);
                if (names.Count == 7) break;
            }

            return string.Join(" < ", names);
        }

        private static void Write(string line)
        {
            if (++_lines > 400) return;
            Log.Info("[autotest] battle watch: " + line + (_lines == 400 ? " (no more watch lines)" : string.Empty) + ".");
        }
    }
}
