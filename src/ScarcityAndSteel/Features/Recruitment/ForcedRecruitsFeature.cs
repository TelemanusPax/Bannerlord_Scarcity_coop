using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Forced recruits come back over a year (recruit.forced, DECISIONS RE46), in Calradia and Middle-earth alike. The
    /// hostile action "Force notables to give you volunteers" gives the game's number (ceil(hearth / 30), plus one per
    /// notable with the Roguery perk In Best Light) only when the village hasn't given any for
    /// <c>recruit.forced.refill_days</c>; sooner it gives that share, rounded down (<see cref="ForcedRecruits"/>), and
    /// the village's hearth loses half of what it gave, as in the game. The game's 10-day wait between hostile actions
    /// stays.
    /// <list type="bullet">
    /// <item>Single-player: <see cref="ForcedRecruitsGamePatch"/> cuts the number in the game's own consequence.</item>
    /// <item>Co-op: Coop's server computes the number and hands the recruits to the player
    ///   (VillageHostileActionInterface); <see cref="CoopForcedRecruitsPatch"/> cuts it there (the user's go-ahead for
    ///   this patch of Coop's code: DECISIONS CO45).</item>
    /// <item>The authority keeps the day each village last gave (save key <c>sns_forced_recruits_v1</c>); a player's game
    ///   asks for a village's day ("recruit.forced" query) when the option shows, so the menu says what is left.</item>
    /// <item>The option is greyed out while the village has none to give, with the days until it has
    ///   (<see cref="ForcedRecruitsConditionPatch"/>).</item>
    /// </list>
    /// </summary>
    public sealed class ForcedRecruitsFeature : Feature
    {
        internal const string FeatureId = "recruit.forced";

        public override string Id => FeatureId;

        public override string ToggleKey => K.RecruitForced;

        public override void OnLoad(Harmony harmony)
        {
            SnsNet.OnQuery(ForcedRecruitsState.Topic, ForcedRecruitsState.HandleQuery);
            SnsNet.StateReceived += ForcedRecruitsState.OnStateReceived;
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            ForcedRecruitsState.Reset();
            starter.AddBehavior(new ForcedRecruitsBehavior());
        }

        public override void OnApplicationTick(float dt)
        {
            if (NetworkRole.HasLocalPlayer) ForcedRecruitsState.Tick();
        }

        public override void OnGameEnd(Game game) => ForcedRecruitsState.Reset();

        public override string Describe()
            => ForcedRecruitsState.Ledger.Count + " village(s) still refilling after giving forced recruits; full again after "
               + Settings.Int(K.RecruitForcedRefillDays) + " days; single-player patch " + (ForcedRecruitsGamePatch.Applied ? "in place" : "MISSING")
               + (NetworkRole.CoopEnabled ? ", Coop patch " + (CoopForcedRecruitsPatch.Applied ? "in place" : "MISSING") : string.Empty);
    }

    /// <summary>Saves the days (one string) and forgets those that no longer matter, daily on the authority.</summary>
    internal sealed class ForcedRecruitsBehavior : CampaignBehaviorBase
    {
        internal const string SaveKey = "sns_forced_recruits_v1";

        public override void RegisterEvents() => CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);

        private static void OnDailyTick()
        {
            try
            {
                if (!NetworkRole.IsAuthority) return;
                ForcedRecruitsState.Ledger.Prune(ForcedRecruitsState.Today, ForcedRecruitsState.RefillDays);
            }
            catch (Exception ex)
            {
                Log.Error(ForcedRecruitsFeature.FeatureId, ex, "daily");
            }
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                var text = dataStore.IsSaving ? ForcedRecruitsState.Ledger.Serialize() : null;
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (!dataStore.IsLoading) return;
                ForcedRecruitsState.Ledger.Load(text, out var problem);
                if (problem != null) Log.Warn("[" + ForcedRecruitsFeature.FeatureId + "] saved days of forced recruits: " + problem + ".");
            }
            catch (Exception ex)
            {
                Log.Error(ForcedRecruitsFeature.FeatureId, ex, "SyncData");
            }
        }
    }

    /// <summary>This machine's copy of the days, the numbers, and the authority's answers.</summary>
    internal static class ForcedRecruitsState
    {
        internal const string Topic = "recruit.forced";

        /// <summary>A player's game asks again for a village's day no sooner than this.</summary>
        private const double AskAgainSeconds = 10;

        internal static readonly ForcedRecruitLedger Ledger = new ForcedRecruitLedger();

        private static readonly Dictionary<string, DateTime> AskedAt = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private static bool _refreshMenu;

        internal static bool On => Settings.On(K.RecruitForced);

        internal static double Today => CampaignTime.Now.ToDays;

        internal static double RefillDays => Settings.Int(K.RecruitForcedRefillDays);

        internal static void Reset()
        {
            Ledger.Clear();
            lock (AskedAt) AskedAt.Clear();
            _refreshMenu = false;
        }

        /// <summary>The game's own number for this party at this village (both the game and Coop count so).</summary>
        internal static int FullCount(Settlement settlement, MobileParty party)
        {
            var village = settlement?.Village;
            if (village == null) return 0;
            var full = (int)Math.Ceiling(village.Hearth / 30f);
            if (party != null && party.HasPerk(DefaultPerks.Roguery.InBestLight)) full += settlement.Notables.Count;
            return full;
        }

        /// <summary>
        /// Authority, as a village gives forced recruits: how many of the game's <paramref name="full"/> it gives, and from
        /// now on the village counts from today. Elsewhere, or with the feature off, the game's number.
        /// </summary>
        internal static int Take(Settlement settlement, int full, string where)
        {
            try
            {
                if (!On || settlement == null || !NetworkRole.IsAuthority) return full;
                var since = Ledger.DaysSince(settlement.StringId, Today);
                var allowed = ForcedRecruits.Allowed(full, since, RefillDays);
                Ledger.Record(settlement.StringId, Today);
                Log.Info("[" + ForcedRecruitsFeature.FeatureId + "] " + settlement.Name + " gives " + allowed + " of " + full + " forced recruits ("
                         + (since == null ? "it gave none before" : Math.Floor(since.Value) + " days after it last gave") + "; " + where + ").");
                return allowed;
            }
            catch (Exception ex)
            {
                Log.Error(ForcedRecruitsFeature.FeatureId, ex, "count");
                return full;
            }
        }

        /// <summary>"recruit.forced": key = village StringId, answer = the day it last gave (or "never").</summary>
        internal static string HandleQuery(SnsRequest request) => ForcedRecruitLedger.FormatDay(Ledger.LastDay(request.Key));

        /// <summary>A player's game: asks the authority for the village's day (at most every few seconds per village).</summary>
        internal static void Ask(Settlement settlement)
        {
            if (settlement == null || NetworkRole.IsAuthority || !NetworkRole.IsCoopClient) return;
            var now = DateTime.UtcNow;
            lock (AskedAt)
            {
                if (AskedAt.TryGetValue(settlement.StringId, out var asked) && (now - asked).TotalSeconds < AskAgainSeconds) return;
                AskedAt[settlement.StringId] = now;
            }

            SnsNet.Query(Topic, settlement.StringId);
        }

        internal static void OnStateReceived(string topic, string key)
        {
            if (topic != Topic || NetworkRole.IsAuthority) return;
            try
            {
                if (!ForcedRecruitLedger.TryParseDay(SnsNet.Cached(topic, key), out var day)) return;
                if (Ledger.LastDay(key) == day) return;
                Ledger.Put(key, day);
                _refreshMenu = true;
            }
            catch (Exception ex)
            {
                Log.Error(ForcedRecruitsFeature.FeatureId, ex, "answer");
            }
        }

        internal static void Tick()
        {
            if (!_refreshMenu) return;
            _refreshMenu = false;
            try
            {
                if (!(Game.Current?.GameStateManager?.ActiveState is MapState)) return;
                Campaign.Current?.CurrentMenuContext?.Refresh();
            }
            catch (Exception ex)
            {
                Log.Debug("[" + ForcedRecruitsFeature.FeatureId + "] menu refresh: " + ex.Message);
            }
        }

        /// <summary>Clamp in the game's consequence (single-player); the transpiler calls it with the game's number.</summary>
        public static int TakeHere(int full) => Take(Settlement.CurrentSettlement, full, "single-player");

        /// <summary>Clamp in Coop's server outcome; the transpiler calls it with Coop's number and the village.</summary>
        public static int TakeCoop(int full, Settlement settlement) => Take(settlement, full, "co-op");
    }

    /// <summary>
    /// The option "Force notables to give you volunteers": greyed out while the village has none to give, with the days
    /// until it has; when it has some but not all, the option's tooltip says how many. Runs after the game's checks and
    /// Coop's synced 10-day wait (Priority.Last) and only ever disables.
    /// </summary>
    [HarmonyPatch(typeof(VillageHostileActionCampaignBehavior), "game_menu_village_hostile_action_force_volunteers_condition")]
    internal static class ForcedRecruitsConditionPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(MenuCallbackArgs args, bool __result)
        {
            try
            {
                if (!__result || args == null || !args.IsEnabled || !ForcedRecruitsState.On) return;
                var settlement = Settlement.CurrentSettlement;
                if (settlement?.Village == null) return;
                ForcedRecruitsState.Ask(settlement);
                Judge(args, settlement, MobileParty.MainParty);
            }
            catch (Exception ex)
            {
                Log.Error(ForcedRecruitsFeature.FeatureId, ex, "menu option");
            }
        }

        /// <summary>The option for <paramref name="party"/> at <paramref name="settlement"/>, from this machine's days (the autotest calls it too).</summary>
        internal static void Judge(MenuCallbackArgs args, Settlement settlement, MobileParty party)
        {
            var full = ForcedRecruitsState.FullCount(settlement, party);
            var since = ForcedRecruitsState.Ledger.DaysSince(settlement.StringId, ForcedRecruitsState.Today);
            var refill = ForcedRecruitsState.RefillDays;
            var allowed = ForcedRecruits.Allowed(full, since, refill);
            if (full <= 0 || allowed >= full) return;
            var allDays = (int)Math.Ceiling(ForcedRecruits.DaysUntil(full, full, since, refill));
            if (allowed < 1)
            {
                var firstDays = (int)Math.Ceiling(ForcedRecruits.DaysUntil(full, 1, since, refill));
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=!}This village gave forced recruits " + Days((int)Math.Floor(since ?? 0))
                    + " ago and has none to give now. It will have some in " + Days(firstDays) + ", and all " + full + " in " + Days(allDays) + ".");
                return;
            }

            var line = "This village can give " + allowed + " of its " + full + " recruits now (all of them in " + Days(allDays) + ").";
            var before = args.Tooltip?.ToString();
            args.Tooltip = new TextObject("{=!}" + (string.IsNullOrEmpty(before) ? line : before + "\n" + line));
        }

        private static string Days(int days) => days == 1 ? "a day" : days <= 0 ? "less than a day" : days + " days";
    }

    /// <summary>
    /// Single-player: the game's consequence of a successful forcing
    /// (<c>VillageHostileActionCampaignBehavior.village_force_volunteers_ended_successfully_on_consequence</c>) adds
    /// its number of the culture's basic troop to the loot roster and takes half of it off the hearth. The transpiler
    /// passes the number through <see cref="ForcedRecruitsState.TakeHere"/> where it goes into the roster and stores the
    /// result back, so the hearth loses half of what the village actually gave. In co-op Coop's own prefix replaces this
    /// method, and <see cref="CoopForcedRecruitsPatch"/> cuts Coop's number instead.
    /// </summary>
    [HarmonyPatch(typeof(VillageHostileActionCampaignBehavior), "village_force_volunteers_ended_successfully_on_consequence")]
    internal static class ForcedRecruitsGamePatch
    {
        internal static bool Applied { get; private set; }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var addToCounts = AccessTools.Method(typeof(TroopRoster), nameof(TroopRoster.AddToCounts),
                new[] { typeof(CharacterObject), typeof(int), typeof(bool), typeof(int), typeof(int), typeof(bool), typeof(int) });
            var take = AccessTools.Method(typeof(ForcedRecruitsState), nameof(ForcedRecruitsState.TakeHere));
            Applied = false;
            for (var i = 6; i < list.Count; i++)
            {
                if (!list[i].Calls(addToCounts)) continue;
                // AddToCounts(troop, count, insertAtFront, woundedCount, xpChange, removeDepleted, index): the count is the
                // sixth instruction back, a local the game also uses for the hearth.
                var store = StoreFor(list[i - 6]);
                if (store == null) break;
                list.InsertRange(i - 5, new[] { new CodeInstruction(OpCodes.Call, take), new CodeInstruction(OpCodes.Dup), store });
                Applied = true;
                break;
            }

            if (!Applied)
                Log.Warn("[" + ForcedRecruitsFeature.FeatureId + "] the game's forced-volunteers consequence has changed: villages give their full number again in single-player.");
            return list;
        }

        internal static CodeInstruction StoreFor(CodeInstruction load)
        {
            if (load.opcode == OpCodes.Ldloc_0) return new CodeInstruction(OpCodes.Stloc_0);
            if (load.opcode == OpCodes.Ldloc_1) return new CodeInstruction(OpCodes.Stloc_1);
            if (load.opcode == OpCodes.Ldloc_2) return new CodeInstruction(OpCodes.Stloc_2);
            if (load.opcode == OpCodes.Ldloc_3) return new CodeInstruction(OpCodes.Stloc_3);
            if (load.opcode == OpCodes.Ldloc_S) return new CodeInstruction(OpCodes.Stloc_S, load.operand);
            if (load.opcode == OpCodes.Ldloc) return new CodeInstruction(OpCodes.Stloc, load.operand);
            return null;
        }
    }

    /// <summary>
    /// Co-op server: Coop's VillageHostileActionInterface.ApplyForceVolunteersOutcome(MobileParty, Settlement) (Coop
    /// v0.1.9, found by name) takes ComputeVolunteerCount(hearth, perk, notables) as the number it gives, takes half of
    /// it off the hearth and authorises the player's loot screen for exactly that many. The transpiler passes the number
    /// through <see cref="ForcedRecruitsState.TakeCoop"/> right after ComputeVolunteerCount returns, so all three use
    /// what the village actually gives. The user's go-ahead for this patch of Coop's own code: DECISIONS CO45. When the
    /// method can't be found villages give Coop's full number in co-op, and the log says so.
    /// </summary>
    [HarmonyPatch]
    internal static class CoopForcedRecruitsPatch
    {
        private const string TypeName = "GameInterface.Services.Villages.Interfaces.VillageHostileActionInterface";

        private static bool _resolved;
        private static MethodInfo _target;
        private static MethodInfo _compute;

        internal static bool Applied { get; private set; }

        private static bool Prepare()
        {
            if (!NetworkRole.CoopEnabled) return false;
            Resolve();
            if (_target == null || _compute == null)
            {
                Log.Warn("[" + ForcedRecruitsFeature.FeatureId + "] Coop's forced-volunteers outcome not found: in co-op villages give Coop's full number.");
                return false;
            }

            return true;
        }

        internal static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            var type = AccessTools.TypeByName(TypeName);
            if (type == null) return;
            _target = AccessTools.Method(type, "ApplyForceVolunteersOutcome", new[] { typeof(MobileParty), typeof(Settlement) });
            _compute = AccessTools.Method(type, "ComputeVolunteerCount", new[] { typeof(float), typeof(bool), typeof(int) });
        }

        private static MethodBase TargetMethod() => _target;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var take = AccessTools.Method(typeof(ForcedRecruitsState), nameof(ForcedRecruitsState.TakeCoop));
            var list = instructions.ToList();
            Applied = false;
            for (var i = 0; i < list.Count; i++)
            {
                if (!list[i].Calls(_compute)) continue;
                list.InsertRange(i + 1, new[] { new CodeInstruction(OpCodes.Ldarg_2), new CodeInstruction(OpCodes.Call, take) });
                Applied = true;
                break;
            }

            if (!Applied)
                Log.Warn("[" + ForcedRecruitsFeature.FeatureId + "] Coop's forced-volunteers outcome has changed: in co-op villages give Coop's full number.");
            return list;
        }
    }
}
