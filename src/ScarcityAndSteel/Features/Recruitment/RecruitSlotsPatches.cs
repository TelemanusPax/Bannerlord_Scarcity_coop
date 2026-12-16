using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Helpers;
using SandBox.GauntletUI.Menu;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// The slot count the patched game loops use in place of their constant 6. Public: the patched game methods call
    /// <see cref="Current"/>. Each patched call sets it for its settlement and restores it afterwards (thread-local).
    /// </summary>
    public static class RecruitSlotLoops
    {
        [ThreadStatic] private static int _current;

        private static readonly MethodInfo CurrentMethod = AccessTools.Method(typeof(RecruitSlotLoops), nameof(Current));

        /// <summary>Slots the running game loop visits: 6 outside a patched call.</summary>
        public static int Current() => _current > 0 ? _current : RecruitSlots.VanillaSlots;

        internal static int Enter(Settlement settlement)
        {
            var previous = _current;
            var slots = RecruitSlots.VanillaSlots;
            try
            {
                slots = RecruitSlotsState.PrepareSettlement(settlement);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "preparing recruit slots");
            }

            _current = slots;
            return previous;
        }

        internal static void Exit(int previous) => _current = previous;

        private static bool IsSix(OpCode opcode, object operand)
            => opcode == OpCodes.Ldc_I4_6
               || (opcode == OpCodes.Ldc_I4_S && operand is sbyte small && small == 6)
               || (opcode == OpCodes.Ldc_I4 && operand is int value && value == 6);

        /// <summary>
        /// Prepare-time check of the unpatched game method. Throws when it no longer has the expected constants (the
        /// game changed): the patch class then fails at load, check-patches reports it, and the extra slots stay off.
        /// </summary>
        internal static bool CheckSixes(MethodBase original, int expected)
        {
            var found = PatchProcessor.ReadMethodBody(original).Count(p => IsSix(p.Key, p.Value));
            if (found != expected)
                throw new InvalidOperationException(original.DeclaringType?.Name + "." + original.Name + " has " + found +
                                                    " slot-count constants (6) instead of " + expected + " (v1.5.7); the extra recruit slots stay off.");
            return true;
        }

        /// <summary>
        /// Replaces the method's constants 6 by <see cref="Current"/> (in place, so labels and blocks stay). Leaves the
        /// code alone if another transpiler changed them first.
        /// </summary>
        internal static List<CodeInstruction> ReplaceSixes(IEnumerable<CodeInstruction> instructions, int expected, string where, out bool applied)
        {
            var list = instructions.ToList();
            var sixes = list.Where(ci => IsSix(ci.opcode, ci.operand)).ToList();
            applied = sixes.Count == expected;
            if (!applied)
            {
                Log.Warn("[" + RecruitSlotsFeature.FeatureId + "] " + where + ": found " + sixes.Count + " slot-count constants instead of " +
                         expected + " (another mod changed this game code?); notables keep vanilla's 6 recruit slots.");
                return list;
            }

            foreach (var instruction in sixes)
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = CurrentMethod;
            }

            return list;
        }
    }

    /// <summary>
    /// Daily refill (<c>RecruitmentCampaignBehavior.UpdateVolunteersOfNotablesInSettlement</c>, authority): vanilla
    /// rolls each of a notable's 6 slots and then orders them by level; both loops now run over the slots in force.
    /// The prefix enlarges the notables' arrays first. Coop's sync of the slots (its own transpiler on the same method
    /// and its postfix snapshot of every notable) is untouched.
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "UpdateVolunteersOfNotablesInSettlement")]
    internal static class RecruitSlotsRefillPatch
    {
        private const int Sixes = 2;

        private static bool Prepare(MethodBase original) => original == null || RecruitSlotLoops.CheckSixes(original, Sixes);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var result = RecruitSlotLoops.ReplaceSixes(instructions, Sixes, "daily refill", out var applied);
            RecruitSlotsState.RefillLoopsPatched = applied;
            return result;
        }

        private static void Prefix(Settlement settlement, out int __state) => __state = RecruitSlotLoops.Enter(settlement);

        private static void Finalizer(int __state) => RecruitSlotLoops.Exit(__state);
    }

    /// <summary>
    /// AI recruiting (<c>RecruitmentCampaignBehavior.RecruitVolunteersFromNotable</c>, authority). Vanilla starts at a
    /// random one of 6 slots, walks them round, stops at the first slot the party may not reach and takes at most one
    /// recruit per notable. The walk now covers the slots in force; while it runs the volunteer model answers in AI
    /// terms (<see cref="InAiRecruiting"/>). With <c>mult</c> times the recruits a notable may give up to
    /// <c>mult</c> per call: after the call (and after every other patch's finalizer) the method runs again, up to
    /// mult − 1 times, while it still recruits and the game's own gate (party not full, wage limit) allows.
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "RecruitVolunteersFromNotable")]
    internal static class RecruitSlotsAiPatch
    {
        private const int Sixes = 3;

        [ThreadStatic] private static int _depth;
        [ThreadStatic] private static bool _extraPasses;

        private static Action<RecruitmentCampaignBehavior, MobileParty, Settlement> _recruit;
        private static bool _recruitResolved;

        /// <summary>True while the game's AI recruiting runs (also during other mods' prefixes on it).</summary>
        internal static bool InAiRecruiting => _depth > 0;

        private static bool Prepare(MethodBase original) => original == null || RecruitSlotLoops.CheckSixes(original, Sixes);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var result = RecruitSlotLoops.ReplaceSixes(instructions, Sixes, "AI recruiting", out var applied);
            RecruitSlotsState.RecruitLoopsPatched = applied;
            return result;
        }

        [HarmonyPriority(Priority.First)]
        private static void Prefix(Settlement settlement, out int __state)
        {
            _depth++;
            __state = RecruitSlotLoops.Enter(settlement);
        }

        [HarmonyPriority(Priority.Last)]
        private static void Finalizer(RecruitmentCampaignBehavior __instance, MobileParty mobileParty, Settlement settlement,
            Exception __exception, int __state)
        {
            if (_depth > 0) _depth--;
            RecruitSlotLoops.Exit(__state);
            if (__exception != null || _extraPasses) return;
            ExtraPasses(__instance, mobileParty, settlement);
        }

        private static void ExtraPasses(RecruitmentCampaignBehavior behavior, MobileParty party, Settlement settlement)
        {
            try
            {
                if (behavior == null || party == null || settlement == null || !NetworkRole.IsAuthority) return;
                var passes = RecruitSlots.AiPasses(RecruitSlotsState.Mult);
                if (passes <= 1) return;
                var recruit = Recruit();
                if (recruit == null) return;
                _extraPasses = true;
                for (var pass = 1; pass < passes; pass++)
                {
                    var members = party.Party.NumberOfAllMembers;
                    // The game's own gate before it recruits (RecruitmentCampaignBehavior.CheckRecruiting).
                    if (!party.IsActive || members >= party.Party.PartySizeLimit || party.IsWageLimitExceeded()) break;
                    recruit(behavior, party, settlement);
                    if (party.Party.NumberOfAllMembers <= members) break;
                }
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "AI recruiting passes");
            }
            finally
            {
                _extraPasses = false;
            }
        }

        /// <summary>The patched method itself (so each pass runs every mod's patches on it, Coop's included).</summary>
        private static Action<RecruitmentCampaignBehavior, MobileParty, Settlement> Recruit()
        {
            if (_recruitResolved) return _recruit;
            _recruitResolved = true;
            try
            {
                var method = AccessTools.Method(typeof(RecruitmentCampaignBehavior), "RecruitVolunteersFromNotable",
                    new[] { typeof(MobileParty), typeof(Settlement) });
                if (method != null)
                    _recruit = (Action<RecruitmentCampaignBehavior, MobileParty, Settlement>)Delegate.CreateDelegate(
                        typeof(Action<RecruitmentCampaignBehavior, MobileParty, Settlement>), method);
            }
            catch (Exception ex)
            {
                _recruit = null;
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "resolve RecruitVolunteersFromNotable");
            }

            if (_recruit == null)
                Log.Warn("[" + RecruitSlotsFeature.FeatureId + "] AI parties take one recruit per notable per call (RecruitVolunteersFromNotable not callable).");
            return _recruit;
        }
    }

    /// <summary>
    /// The player's recruitment list (<c>HeroHelper.GetVolunteerTroopsOfHeroForRecruitment</c>, vanilla's only caller is
    /// <c>RecruitmentVM.RefreshScreen</c>): vanilla lists slots 0–5; the rest of the slots in force follow, so a troop's
    /// place in the list stays its slot index (which the screen's purchase and Coop's server purchase use). Only when
    /// the screen shows them (<see cref="RecruitSlotsScreen.ShowsExtraSlots"/>). UI machine.
    /// </summary>
    [HarmonyPatch(typeof(HeroHelper), nameof(HeroHelper.GetVolunteerTroopsOfHeroForRecruitment))]
    internal static class RecruitSlotsListPatch
    {
        private static void Postfix(Hero hero, List<CharacterObject> __result)
        {
            try
            {
                if (__result == null || hero == null || !hero.IsAlive || __result.Count < RecruitSlots.VanillaSlots) return;
                if (!RecruitSlotsScreen.ShowsExtraSlots()) return;
                var slotCount = RecruitSlotsState.SlotCount;
                RecruitSlotsState.Ensure(hero, slotCount);
                var slots = hero.VolunteerTypes;
                if (slots == null) return;
                var end = Math.Min(slotCount, slots.Length);
                for (var i = __result.Count; i < end; i++) __result.Add(slots[i]);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "recruitment list");
            }
        }
    }

    /// <summary>
    /// AI settlement scoring (<c>AiVisitSettlementBehavior.GetApproximateVolunteersCanBeRecruitedDataFromSettlement</c>):
    /// vanilla counts the recruits in each notable's first 4 slots (2 in another realm) and their average wage; the
    /// window now covers the same groups of slots, in Middle-earth up to the first recruit who would desert that lord.
    /// Runs before the rights postfix, which zeroes it without rights.
    /// </summary>
    [HarmonyPatch(typeof(AiVisitSettlementBehavior), "GetApproximateVolunteersCanBeRecruitedDataFromSettlement")]
    internal static class RecruitSlotsAiVisitPatch
    {
        private const int OwnRealmWindow = 4;
        private const int OtherRealmWindow = 2;

        [HarmonyPriority(Priority.High)]
        private static void Postfix(Hero hero, Settlement settlement, ref ValueTuple<int, float> __result)
        {
            try
            {
                var mult = RecruitSlotsState.Mult;
                if (mult <= 1 || hero == null || settlement == null) return;
                var wages = Campaign.Current?.Models?.PartyWageModel;
                if (wages == null) return;
                var slotCount = RecruitSlots.VanillaSlots * mult;
                var vanillaWindow = hero.MapFaction == settlement.MapFaction ? OwnRealmWindow : OtherRealmWindow;
                var window = RecruitSlots.ScaleWindow(vanillaWindow, mult);
                var model = GameWorld.MiddleEarth ? SnsRecruitSlotsVolunteerModel.Instance : null;
                var count = 0;
                var wageSum = 0;
                foreach (var notable in settlement.Notables)
                {
                    if (notable == null || !notable.IsAlive) continue;
                    var slots = notable.VolunteerTypes;
                    if (slots == null) continue;
                    // A notable whose slots weren't enlarged yet counts as in vanilla (as the volunteer model treats him).
                    var end = slots.Length >= slotCount ? window : Math.Min(vanillaWindow, slots.Length);
                    if (model != null) end = model.EndBeforeDeserters(hero, notable, slots, end);
                    for (var i = 0; i < end; i++)
                    {
                        var troop = slots[i];
                        if (troop == null) continue;
                        count++;
                        wageSum += wages.GetCharacterWage(troop);
                    }
                }

                __result = new ValueTuple<int, float>(count, count > 0 ? wageSum / count : 0);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "AI visit volunteer estimate");
            }
        }
    }

    /// <summary>
    /// The recruitment screen (<c>GauntletMenuRecruitVolunteersView.OnInitialize</c> loads the movie
    /// "RecruitmentPopup"): with more than 6 slots it loads our SnsRecruitmentPopup, the same screen with each
    /// notable's recruits in a wrapping grid. UI machine.
    /// </summary>
    [HarmonyPatch(typeof(GauntletMenuRecruitVolunteersView), "OnInitialize")]
    internal static class RecruitSlotsScreenPatch
    {
        private static readonly MethodInfo MovieMethod = AccessTools.Method(typeof(RecruitSlotsScreenPatch), nameof(MovieName));

        private static bool Prepare(MethodBase original)
        {
            if (original == null) return true;
            var found = PatchProcessor.ReadMethodBody(original).Count(p => IsMovie(p.Key, p.Value));
            if (found != 1)
                throw new InvalidOperationException("GauntletMenuRecruitVolunteersView.OnInitialize loads \"" + RecruitSlotsScreen.VanillaMovie + "\" " + found +
                                                    " times instead of once (v1.5.7); the recruitment screen keeps vanilla's 6 slots per notable.");
            return true;
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var movies = list.Where(ci => IsMovie(ci.opcode, ci.operand)).ToList();
            RecruitSlotsState.ScreenPatched = movies.Count == 1;
            if (movies.Count != 1)
            {
                Log.Warn("[" + RecruitSlotsFeature.FeatureId + "] the recruitment screen code was changed by another mod; it keeps vanilla's 6 slots per notable.");
                return list;
            }

            movies[0].opcode = OpCodes.Call;
            movies[0].operand = MovieMethod;
            return list;
        }

        /// <summary>Called by the patched screen in place of the constant movie name.</summary>
        public static string MovieName() => RecruitSlotsScreen.ShowsExtraSlots() ? RecruitSlotsScreen.GridMovie : RecruitSlotsScreen.VanillaMovie;

        private static bool IsMovie(OpCode opcode, object operand)
            => opcode == OpCodes.Ldstr && operand is string text && text == RecruitSlotsScreen.VanillaMovie;
    }

    /// <summary>New heroes (the game's <c>Hero()</c> constructor, which the other constructors call) get the slots in force.</summary>
    [HarmonyPatch(typeof(Hero), MethodType.Constructor, new Type[0])]
    internal static class RecruitSlotsNewHeroPatch
    {
        private static void Postfix(Hero __instance)
        {
            try
            {
                var slotCount = RecruitSlotsState.SlotCount;
                if (slotCount > RecruitSlots.VanillaSlots) RecruitSlotsState.Ensure(__instance, slotCount);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "new hero");
            }
        }
    }

    /// <summary>
    /// Co-op clients: Coop creates a hero announced by the server without its constructor and gives it a 6-slot array
    /// in <c>HeroRegistry.OnClientCreated</c> (the same in v0.1.8 and v0.1.9, found by reflection). Coop's slot snapshots are
    /// applied only up to the client's array length, so the client's array gets the slots in force here.
    /// </summary>
    [HarmonyPatch]
    internal static class RecruitSlotsCoopHeroPatch
    {
        private static bool _resolved;
        private static MethodBase _target;

        private static bool Prepare()
        {
            // Module load, before any session exists: Coop being loaded is enough (see CoopChat's Prepare methods).
            if (!NetworkRole.CoopEnabled) return false;
            Resolve();
            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Postfix(object[] __args)
        {
            try
            {
                var hero = __args != null && __args.Length > 0 ? __args[0] as Hero : null;
                var slotCount = RecruitSlotsState.SlotCount;
                if (hero != null && slotCount > RecruitSlots.VanillaSlots) RecruitSlotsState.Ensure(hero, slotCount);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("Coop hero created on a client", ex, RecruitSlotsFeature.FeatureId);
            }
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                var type = AccessTools.TypeByName("GameInterface.Services.Registry.HeroRegistry");
                _target = type?.GetMethod("OnClientCreated", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null,
                    new[] { typeof(Hero), typeof(string) }, null);
            }
            catch (Exception ex)
            {
                _target = null;
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "resolve Coop's HeroRegistry.OnClientCreated");
            }

            if (_target == null)
                CoopChat.Unavailable("hero registry (HeroRegistry.OnClientCreated)",
                    "on clients, notables created during a session show their extra recruit slots after the next load", RecruitSlotsFeature.FeatureId);
        }
    }
}
