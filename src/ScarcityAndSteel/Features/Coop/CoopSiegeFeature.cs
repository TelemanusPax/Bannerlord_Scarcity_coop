using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Co-op siege defence (docs/features/coop.md, DECISIONS CO31-CO32), checked against Coop v0.1.8 and v0.1.9. Two players with the
    /// same enemy besieging a town can both get inside and defend it together:
    ///  * CO31, on a client: Coop greys out "Break in to help the defenders" once the walls assault on a settlement that a
    ///    player defends has begun. While no player is among the besiegers and the assault is still being fought, the
    ///    option keeps the state the game gave it, so a second player can break in (Coop's server pays the losses and
    ///    enters the party), after which the game's own continuation opens the join menu of the running battle and Coop
    ///    takes the player into the running siege mission.
    ///  * CO32, on the server: a player who breaks in before the assault restarts their encounter with the besieging
    ///    leader, and Coop turns that into a conversation hold: the leader's AI is disabled until that player's encounter
    ///    ends, so the besiegers never decide to assault while the player waits inside, and a second player's break-in
    ///    is refused ("another player is interacting with the party"). The hold is skipped for a player inside the
    ///    settlement that the party besieges; the besiegers then act as in single-player.
    /// No randomness, nothing saved. Both hooks are found by name; a missing one leaves Coop's behaviour, and the status
    /// line says so.
    /// </summary>
    public sealed class CoopSiegeFeature : Feature
    {
        internal const string FeatureId = "coop.siege";

        public override string Id => FeatureId;

        public override void OnGameStart(Game game, IGameStarter starter) => CoopSiege.CheckPostfixOrderOnce();

        public override void OnGameEnd(Game game) => CoopSiege.Reset();

        public override string Describe()
        {
            if (!NetworkRole.CoopEnabled) return "co-op only (Coop is not loaded)";
            var breakIn = Settings.On(K.CoopSiegeBreakIn)
                ? "break-in during an assault on (allowed " + CoopSiege.BreakInsAllowed + "x here)"
                : "break-in during an assault off";
            var hold = !Settings.On(K.CoopSiegeFreeBesiegers)
                ? "besiegers held as Coop does"
                : !CoopSiegeHoldPatch.Hooked
                    ? "Coop's party hold not found, besiegers held as Coop does"
                    : NetworkRole.IsCoopServer
                        ? "besiegers not held for players inside (" + CoopSiege.HoldsSkipped + " skipped)"
                        : "besiegers not held for players inside (decided on the host)";
            return breakIn + "; " + hold;
        }
    }

    /// <summary>The rules of <see cref="CoopSiegeFeature"/>, kept apart from the Harmony plumbing.</summary>
    internal static class CoopSiege
    {
        /// <summary>Coop's Harmony id (GameInterfaceModule.HarmonyId, v0.1.8 and v0.1.9).</summary>
        internal const string CoopHarmonyId = "Bannerlord.Coop";

        private static readonly HashSet<string> Noted = new HashSet<string>(StringComparer.Ordinal);
        private static bool _orderChecked;

        internal static int BreakInsAllowed { get; private set; }

        internal static int HoldsSkipped { get; private set; }

        internal static void Reset()
        {
            Noted.Clear();
            BreakInsAllowed = 0;
            HoldsSkipped = 0;
        }

        /// <summary>
        /// CO31: the walls assault on <paramref name="settlement"/> is being fought, no player is among the besiegers and
        /// the local party is in no battle: Coop's block on breaking in has nothing left to protect.
        /// </summary>
        internal static bool CanBreakInDuringAssault(Settlement settlement)
        {
            var siege = settlement?.SiegeEvent;
            var mapEvent = settlement?.Party?.MapEvent;
            if (siege == null || mapEvent == null) return false;
            if (!mapEvent.IsSiegeAssault || mapEvent.IsFinalized || mapEvent.BattleState != BattleState.None) return false;
            var main = MobileParty.MainParty;
            if (main == null || main.MapEvent != null || main.BesiegerCamp != null) return false;
            return !AnyPlayer(siege.BesiegerCamp?.GetInvolvedPartiesForEventType(MapEvent.BattleTypes.Siege));
        }

        /// <summary>CO32: <paramref name="besieger"/> besieges the settlement that <paramref name="player"/>, a player's party, is in.</summary>
        internal static bool IsInsideBesiegedBy(MobileParty player, MobileParty besieger)
        {
            var settlement = besieger?.BesiegerCamp?.SiegeEvent?.BesiegedSettlement;
            return settlement != null && player != null && player.CurrentSettlement == settlement;
        }

        internal static void NoteBreakInAllowed(Settlement settlement)
        {
            BreakInsAllowed++;
            if (Noted.Add("break-in:" + settlement?.StringId))
                Log.Info("[" + CoopSiegeFeature.FeatureId + "] " + settlement?.Name +
                         ": breaking in stays available while its assault is fought (CO31).");
        }

        internal static void NoteHoldSkipped(MobileParty besieger)
        {
            HoldsSkipped++;
            var settlement = besieger?.BesiegerCamp?.SiegeEvent?.BesiegedSettlement;
            if (Noted.Add("hold:" + besieger?.StringId + ":" + settlement?.StringId))
                Log.Info("[" + CoopSiegeFeature.FeatureId + "] " + settlement?.Name + ": the besieging party " + besieger?.Name +
                         " is not held for a player inside the walls; the besiegers keep deciding when to assault (CO32).");
        }

        /// <summary>
        /// Once per process with Coop loaded: the break-in condition's postfixes run as CO31 needs (ours, Coop's, ours).
        /// Harmony sorts them by priority and the before/after ids, so a wrong order would mean a changed Coop.
        /// </summary>
        internal static void CheckPostfixOrderOnce()
        {
            if (_orderChecked || !NetworkRole.CoopEnabled) return;
            _orderChecked = true;
            try
            {
                var original = AccessTools.Method(typeof(EncounterGameMenuBehavior), "break_in_to_help_defender_side_on_condition");
                var postfixes = original == null ? null : Harmony.GetPatchInfo(original)?.Postfixes;
                if (postfixes == null || postfixes.Count == 0)
                {
                    Log.Warn("[" + CoopSiegeFeature.FeatureId + "] the break-in condition has no postfixes; CO31 is not installed.");
                    return;
                }

                var sorted = PatchProcessor.GetSortedPatchMethods(original, postfixes.ToArray());
                var record = sorted.FindIndex(m => m.DeclaringType == typeof(CoopSiegeBreakInRecordPatch));
                var restore = sorted.FindIndex(m => m.DeclaringType == typeof(CoopSiegeBreakInRestorePatch));
                var coopOwned = new HashSet<MethodInfo>(postfixes.Where(p => p.owner == CoopHarmonyId).Select(p => p.PatchMethod));
                var coop = sorted.FindIndex(m => coopOwned.Contains(m));
                var order = string.Join(" < ", sorted.Select(m => m.DeclaringType?.Name ?? m.Name));
                if (coop < 0)
                    Log.Info("[" + CoopSiegeFeature.FeatureId + "] Coop does not grey out the break-in option here (" + order +
                             "); nothing for CO31 to undo.");
                else if (record >= 0 && record < coop && coop < restore)
                    Log.Info("[" + CoopSiegeFeature.FeatureId + "] break-in condition postfixes in order: " + order + " (CO31).");
                else
                    Log.Error(CoopSiegeFeature.FeatureId, new InvalidOperationException(order),
                        "break-in condition postfixes out of order; CO31 cannot see the game's state around Coop's");
            }
            catch (Exception ex)
            {
                Log.Error(CoopSiegeFeature.FeatureId, ex, "check the break-in condition postfixes");
            }
        }

        private static bool AnyPlayer(IEnumerable<PartyBase> parties)
        {
            if (parties == null) return false;
            foreach (var party in parties)
            {
                var leader = party?.LeaderHero;
                if (leader != null && PlayerHeroes.IsPlayerCharacter(leader)) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// CO31, first half: runs just before Coop's postfix on the break-in condition and remembers what the game decided
    /// (its own reasons to grey the option out, such as too few men, stay in force).
    /// </summary>
    [HarmonyPatch(typeof(EncounterGameMenuBehavior), "break_in_to_help_defender_side_on_condition")]
    internal static class CoopSiegeBreakInRecordPatch
    {
        internal static bool GameEnabled;
        internal static TextObject GameTooltip;

        private static bool Prepare() => NetworkRole.CoopEnabled;

        [HarmonyPriority(Priority.First)]
        [HarmonyBefore(CoopSiege.CoopHarmonyId)]
        private static void Postfix(MenuCallbackArgs args, bool __result)
        {
            GameEnabled = __result && args != null && args.IsEnabled;
            GameTooltip = args?.Tooltip;
        }
    }

    /// <summary>CO31, second half: after Coop's postfix, gives the option back the game's state when the rule allows.</summary>
    [HarmonyPatch(typeof(EncounterGameMenuBehavior), "break_in_to_help_defender_side_on_condition")]
    internal static class CoopSiegeBreakInRestorePatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled;

        [HarmonyPriority(Priority.Last)]
        [HarmonyAfter(CoopSiege.CoopHarmonyId)]
        private static void Postfix(MenuCallbackArgs args, bool __result)
        {
            var gameEnabled = CoopSiegeBreakInRecordPatch.GameEnabled;
            var gameTooltip = CoopSiegeBreakInRecordPatch.GameTooltip;
            CoopSiegeBreakInRecordPatch.GameEnabled = false;
            CoopSiegeBreakInRecordPatch.GameTooltip = null;
            try
            {
                if (!__result || !gameEnabled || args == null || args.IsEnabled) return;
                if (!NetworkRole.IsCoopClient || !Settings.On(K.CoopSiegeBreakIn)) return;
                var settlement = Settlement.CurrentSettlement;
                if (!CoopSiege.CanBreakInDuringAssault(settlement)) return;
                args.IsEnabled = true;
                args.Tooltip = gameTooltip;
                CoopSiege.NoteBreakInAllowed(settlement);
            }
            catch (Exception ex)
            {
                Log.Error(CoopSiegeFeature.FeatureId, ex, "break-in condition");
            }
        }
    }

    /// <summary>
    /// CO32: Coop's ConversationPartyHold.TryEngage (GameInterface, v0.1.8 and v0.1.9) holds an AI party for the player who
    /// restarted an encounter with it. For a besieging party and a player inside the settlement it besieges, it reports
    /// success without holding: Coop then approves the encounter as it does when no AI party is involved. The player comes
    /// as Coop's own id for the party ("PartyBase_" and what Coop calls it), which Coop's object list turns into the party.
    /// Until 1.8.0 that id was compared with the party's StringId, which never matched, so the rule never applied.
    /// </summary>
    [HarmonyPatch]
    internal static class CoopSiegeHoldPatch
    {
        private const string TypeName = "GameInterface.Services.MapEvents.ConversationPartyHold";

        private static MethodInfo _target;
        private static bool _resolved;
        private static int _partyIndex = -1;
        private static int _engagerIndex = -1;
        private static int _trackerIndex = -1;
        private static PropertyInfo _objects;
        private static MethodInfo _tryGetParty;

        internal static bool Hooked { get; private set; }

        private static bool Prepare()
        {
            if (!NetworkRole.CoopEnabled) return false;
            if (!_resolved) Resolve();
            _resolved = true;
            Hooked = _target != null;
            return Hooked;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Resolve()
        {
            try
            {
                var type = AccessTools.TypeByName(TypeName);
                if (type == null)
                {
                    Log.Warn("[" + CoopSiegeFeature.FeatureId + "] Coop's party hold (" + TypeName + ") was not found; " +
                             "besiegers stay held while a player who broke in waits inside.");
                    return;
                }

                foreach (var method in AccessTools.GetDeclaredMethods(type).Where(m => m.Name == "TryEngage" && m.IsStatic &&
                                                                                       m.ReturnType == typeof(bool)))
                {
                    var parameters = method.GetParameters();
                    var party = Array.FindIndex(parameters, p => p.ParameterType == typeof(MobileParty));
                    var engager = Array.FindIndex(parameters, p => p.Name == "engagerPartyId" && p.ParameterType == typeof(string));
                    var tracker = Array.FindIndex(parameters, p => p.ParameterType.Name == "ConversationPartyTracker");
                    if (party < 0 || engager < 0 || tracker < 0) continue;
                    _objects = AccessTools.Property(parameters[tracker].ParameterType, "ObjectManager");
                    _tryGetParty = _objects?.PropertyType.GetMethods().FirstOrDefault(m => m.Name == "TryGetObject" && m.IsGenericMethodDefinition &&
                        m.ReturnType == typeof(bool) && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(string) &&
                        m.GetParameters()[1].IsOut)?.MakeGenericMethod(typeof(PartyBase));
                    if (_tryGetParty == null) break;
                    _target = method;
                    _partyIndex = party;
                    _engagerIndex = engager;
                    _trackerIndex = tracker;
                    return;
                }

                Log.Warn("[" + CoopSiegeFeature.FeatureId + "] Coop's TryEngage(ConversationPartyTracker, …, string engagerPartyId, MobileParty party, …) " +
                         "or its list of objects was not found; besiegers stay held while a player who broke in waits inside.");
            }
            catch (Exception ex)
            {
                Log.Error(CoopSiegeFeature.FeatureId, ex, "resolve Coop's party hold");
            }
        }

        /// <summary>The mobile party behind one of Coop's ids, from the object list that <paramref name="tracker"/> uses; null when unknown.</summary>
        internal static MobileParty PartyOf(object tracker, string id)
        {
            var objects = tracker == null || string.IsNullOrEmpty(id) ? null : _objects?.GetValue(tracker);
            if (objects == null) return null;
            var args = new object[] { id, null };
            return (bool)_tryGetParty.Invoke(objects, args) ? (args[1] as PartyBase)?.MobileParty : null;
        }

        /// <summary>For the autotest: what Coop calls <paramref name="party"/> in the object list of the running session, or null.</summary>
        internal static string CoopIdOf(MobileParty party)
        {
            var tracker = _objects?.DeclaringType == null ? null : AccessTools.Property(_objects.DeclaringType, "Instance")?.GetValue(null);
            var objects = tracker == null ? null : _objects.GetValue(tracker);
            if (objects == null) return null;
            var args = new object[] { party.Party, null };
            return (bool)AccessTools.Method(_objects.PropertyType, "TryGetId").Invoke(objects, args) ? (string)args[1] : null;
        }

        private static bool Prefix(object[] __args, ref bool __result)
        {
            try
            {
                if (!NetworkRole.IsCoopServer || !Settings.On(K.CoopSiegeFreeBesiegers) || __args == null) return true;
                var party = __args[_partyIndex] as MobileParty;
                if (party?.BesiegerCamp == null) return true;
                if (!CoopSiege.IsInsideBesiegedBy(PartyOf(__args[_trackerIndex], __args[_engagerIndex] as string), party)) return true;
                CoopSiege.NoteHoldSkipped(party);
                __result = true;
                return false;
            }
            catch (Exception ex)
            {
                Log.Error(CoopSiegeFeature.FeatureId, ex, "party hold");
                return true;
            }
        }
    }
}
