using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Middle-earth's castles (DECISIONS ME6). Tales from the Age of Men gives every castle notables with recruits and
    /// refills them by a daily roll of its own, which asks neither the volunteer model nor our refill window: a castle
    /// would offer new recruits within days while towns and villages take a season. This is the same daily update as the
    /// game's for a town (<c>RecruitmentCampaignBehavior.UpdateVolunteersOfNotablesInSettlement</c>), over the slots in
    /// force and through the same model, so both settings hold in castles too. With both off TAOM's own rule stays.
    /// </summary>
    internal static class CastleRecruits
    {
        /// <summary>
        /// Updates the recruits of a castle's notables for today. False when neither setting changes anything here, so the
        /// other mod's own rule should run.
        /// </summary>
        internal static bool Update(Settlement castle)
        {
            if (castle == null || !castle.IsCastle || !CampaignState.Started) return false;
            var slow = Settings.On(K.RecruitSlowRefill);
            if (!slow && RecruitSlotsState.Mult <= 1) return false;
            if (!NetworkRole.IsAuthority) return true; // a guest's castles follow the host's
            var model = Campaign.Current?.Models?.VolunteerModel;
            if (model == null) return false;

            var changed = new Dictionary<Hero, CharacterObject[]>();
            var previousSlots = RecruitSlotLoops.Enter(castle);
            var previousDay = RefillWindowState.Current;
            try
            {
                var slotCount = RecruitSlotLoops.Current();
                if (slow && CampaignState.Opening) StockUp(castle, model, slotCount, changed);
                RefillWindowState.Begin(castle, true);
                foreach (var notable in castle.Notables)
                {
                    if (!CanHoldRecruits(notable)) continue;
                    if (UpdateNotable(notable, castle, model, slotCount)) changed[notable] = notable.VolunteerTypes;
                }
            }
            finally
            {
                RefillWindowState.End(previousDay);
                RecruitSlotLoops.Exit(previousSlots);
            }

            CoopRecruitSlots.Send(changed);
            return true;
        }

        internal static bool CanHoldRecruits(Hero notable)
            => notable != null && notable.IsAlive && notable.CanHaveRecruits && notable.VolunteerTypes != null;

        /// <summary>The game's daily update of one notable: empty slots may fill, recruits may move up a tier, then he sorts them.</summary>
        private static bool UpdateNotable(Hero notable, Settlement castle, VolunteerModel model, int slotCount)
        {
            var slots = notable.VolunteerTypes;
            var end = Math.Min(slotCount, slots.Length);
            var changed = false;
            for (var i = 0; i < end; i++)
            {
                if (MBRandom.RandomFloat >= model.GetDailyVolunteerProductionProbability(notable, i, castle)) continue;
                var troop = slots[i];
                if (troop == null)
                {
                    slots[i] = model.GetBasicVolunteer(notable);
                    changed |= slots[i] != null;
                    continue;
                }

                var targets = troop.UpgradeTargets;
                if (targets == null || targets.Length == 0 || troop.Tier >= model.MaxVolunteerTier) continue;
                if (MBRandom.RandomFloat >= RecruitSlots.UpgradeChance(notable.Power, troop.Tier)) continue;
                slots[i] = targets[MBRandom.RandomInt(targets.Length)];
                changed = true;
            }

            if (changed) RecruitSlots.SortFilled(slots, end, Rank);
            return changed;
        }

        /// <summary>
        /// A new campaign gives towns and villages one day's recruits before it begins; TAOM's castles get their notables
        /// only on the first day. Each of those gets that one day's roll once, so that castles start like the others.
        /// </summary>
        private static void StockUp(Settlement castle, VolunteerModel model, int slotCount, Dictionary<Hero, CharacterObject[]> changed)
        {
            var refill = SnsVolunteerRefillModel.Instance;
            if (refill == null) return;
            foreach (var notable in castle.Notables)
            {
                if (!CanHoldRecruits(notable) || RefillWindowState.Schedule.Has(notable.StringId)) continue;
                var slots = notable.VolunteerTypes;
                var end = Math.Min(slotCount, slots.Length);
                if (Array.Exists(slots, troop => troop != null)) continue;
                for (var i = 0; i < end; i++)
                    if (MBRandom.RandomFloat < refill.BaseChance(notable, i, castle)) slots[i] = model.GetBasicVolunteer(notable);
                RecruitSlots.SortFilled(slots, end, Rank);
                changed[notable] = slots;
            }
        }

        /// <summary>The game's order of a notable's recruits: by level, a rider after a man on foot of the same level.</summary>
        internal static float Rank(CharacterObject troop) => troop.Level + (troop.IsMounted ? 0.5f : 0f);
    }

    /// <summary>
    /// TAOM's daily refill of a castle (<c>CastleNotableMaintainer.FillCastleVolunteers</c>, called after it made sure of
    /// the castle's notables): <see cref="CastleRecruits"/> takes its place while one of its settings is on.
    /// </summary>
    [HarmonyPatch]
    internal static class CastleRecruitsPatch
    {
        private static MethodBase _target;

        /// <summary>The castles' refill is in our hands (Middle-earth only).</summary>
        internal static bool Installed => _target != null;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth) return false;
            _target = _target ?? TaomMethods.Find("TAOM.Features.CastleRecruitment.Hooks.CastleNotableMaintainer", "FillCastleVolunteers",
                "castles refill their recruits within days, without the shortage", typeof(Settlement));
            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static bool Prefix(Settlement __0)
        {
            try
            {
                return !CastleRecruits.Update(__0);
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "a castle's recruits");
                return true;
            }
        }
    }

    /// <summary>
    /// TAOM lets AI lords weigh a castle as a place to recruit only if one of the first 4 slots of a notable holds a recruit
    /// (<c>CastleAiToggle.IsExcludedFromRecruitScoring</c>). Those 4 slots are 4 groups of slots here, the same window as
    /// <see cref="RecruitSlotsAiVisitPatch"/> counts.
    /// </summary>
    [HarmonyPatch]
    internal static class CastleRecruitScoringPatch
    {
        private const int Window = 4;

        private static MethodBase _target;
        private static FieldInfo _settings;
        private static PropertyInfo _enabled;
        private static PropertyInfo _aiEnabled;
        private static int _hour = int.MinValue;
        private static bool _allowed;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth) return false;
            _target = _target ?? TaomMethods.Find("TAOM.Features.CastleRecruitment.Hooks.CastleAiToggle", "IsExcludedFromRecruitScoring",
                "AI lords overlook some castles that have recruits", typeof(Settlement));
            _settings = _target?.DeclaringType?.GetField("_settings", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            _enabled = _settings?.FieldType.GetProperty("IsEnabled");
            _aiEnabled = _settings?.FieldType.GetProperty("IsAiEnabled");
            return _target != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Postfix(Settlement __0, ref bool __result)
        {
            try
            {
                var mult = RecruitSlotsState.Mult;
                if (!__result || mult <= 1 || __0 == null || !__0.IsCastle || !Allowed()) return;
                var window = RecruitSlots.ScaleWindow(Window, mult);
                foreach (var notable in __0.Notables)
                {
                    if (!CastleRecruits.CanHoldRecruits(notable)) continue;
                    var slots = notable.VolunteerTypes;
                    for (var i = 0; i < window && i < slots.Length; i++)
                    {
                        if (slots[i] == null) continue;
                        __result = false;
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("a castle's weight for recruiting lords", ex, RecruitSlotsFeature.FeatureId);
            }
        }

        /// <summary>TAOM's own switches for castle recruits and for AI lords there, read once per campaign hour.</summary>
        private static bool Allowed()
        {
            var hour = (int)CampaignTime.Now.ToHours;
            if (hour == _hour) return _allowed;
            var settings = _settings?.GetValue(null);
            _allowed = settings != null && _enabled?.GetValue(settings) is bool on && on && _aiEnabled?.GetValue(settings) is bool ai && ai;
            _hour = hour;
            return _allowed;
        }
    }

    /// <summary>
    /// A conquered fief that takes on its new lords' people (TAOM's culture conversion) loses its old people's recruits,
    /// and TAOM counts on its quick refill to bring the new people's. Under the refill window the place would stand empty
    /// for a season, so as many recruits as it had come from the new people: none are lost and none come for nothing.
    /// </summary>
    [HarmonyPatch]
    internal static class ConvertedFiefRecruitsPatch
    {
        private static MethodBase _target;
        private static PropertyInfo _settlementId;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth) return false;
            _target = _target ?? TaomMethods.Find("TAOM.Features.CultureConversion.CultureConversionService", "ApplyConversion",
                "a fief that changes its people stands without recruits until its slots refill");
            _settlementId = _target == null ? null : AccessTools.Property(_target.GetParameters()[0].ParameterType, "SettlementId");
            return _settlementId != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Prefix(object __0, out List<KeyValuePair<Settlement, int>> __state)
        {
            __state = null;
            try
            {
                if (!Settings.On(K.RecruitSlowRefill) || !CampaignState.Started || !NetworkRole.IsAuthority) return;
                var fief = Settlement.Find(_settlementId.GetValue(__0) as string ?? string.Empty);
                if (fief == null) return;
                var places = new List<KeyValuePair<Settlement, int>> { new KeyValuePair<Settlement, int>(fief, Count(fief)) };
                foreach (var village in fief.BoundVillages)
                    if (village?.Settlement != null) places.Add(new KeyValuePair<Settlement, int>(village.Settlement, Count(village.Settlement)));
                __state = places;
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "recruits of a converted fief (before)");
            }
        }

        private static void Postfix(List<KeyValuePair<Settlement, int>> __state)
        {
            if (__state == null) return;
            try
            {
                var model = Campaign.Current.Models.VolunteerModel;
                var changed = new Dictionary<Hero, CharacterObject[]>();
                var total = 0;
                foreach (var place in __state)
                {
                    var notables = new List<Hero>();
                    var slots = new List<CharacterObject[]>();
                    foreach (var notable in place.Key.Notables)
                    {
                        if (!CastleRecruits.CanHoldRecruits(notable)) continue;
                        RecruitSlotsState.Ensure(notable, RecruitSlotsState.SlotCount);
                        notables.Add(notable);
                        slots.Add(notable.VolunteerTypes);
                        changed[notable] = notable.VolunteerTypes;
                    }

                    total += RecruitSlots.Spread(slots, RecruitSlotsState.SlotCount, place.Value - Count(place.Key), i => model.GetBasicVolunteer(notables[i]));
                    foreach (var own in slots) RecruitSlots.SortFilled(own, own.Length, CastleRecruits.Rank);
                }

                CoopRecruitSlots.Send(changed);
                Log.Info("[" + SlowRefillFeature.FeatureId + "] " + __state[0].Key.Name + " took on its new lords' people: " + total + " recruits of theirs replace the old ones.");
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "recruits of a converted fief (after)");
            }
        }

        private static int Count(Settlement settlement)
        {
            var count = 0;
            foreach (var notable in settlement.Notables)
            {
                if (notable?.VolunteerTypes == null) continue;
                foreach (var troop in notable.VolunteerTypes)
                    if (troop != null) count++;
            }

            return count;
        }
    }

    /// <summary>The places in Tales from the Age of Men that the mod hooks, by name: nothing here refers to its files.</summary>
    internal static class TaomMethods
    {
        /// <param name="without">What happens in the game when the method isn't there (another TAOM version), for the log.</param>
        internal static MethodBase Find(string type, string method, string without, params Type[] parameters)
        {
            MethodBase found = null;
            try
            {
                var owner = AccessTools.TypeByName(type);
                found = owner == null ? null : parameters.Length > 0 ? AccessTools.DeclaredMethod(owner, method, parameters) : AccessTools.DeclaredMethod(owner, method);
            }
            catch (Exception ex)
            {
                Log.Error("world", ex, "looking for " + type + "." + method);
            }

            if (found == null) Log.Warn("[world] Tales from the Age of Men's " + type.Substring(type.LastIndexOf('.') + 1) + "." + method + " was not found (another version?): " + without + ".");
            return found;
        }
    }

    /// <summary>
    /// Coop 0.1.9 sends the guests a settlement's recruits after the game's own daily update, which does nothing in castles.
    /// The host's game tells Coop about changes made here with the message Coop itself publishes there
    /// (<c>VolunteersUpdated</c>, by reflection), and Coop sends the slots on.
    /// </summary>
    internal static class CoopRecruitSlots
    {
        private const string MessageType = "GameInterface.Services.MobileParties.Messages.VolunteersUpdated";

        private static bool _resolved;
        private static PropertyInfo _broker;
        private static MethodInfo _publish;
        private static ConstructorInfo _message;

        internal static void Send(Dictionary<Hero, CharacterObject[]> notables)
        {
            if (notables == null || notables.Count == 0 || !NetworkRole.IsCoopServer) return;
            try
            {
                if (!_resolved) Resolve();
                if (_message == null) return;
                _publish.Invoke(_broker.GetValue(null), new[] { null, _message.Invoke(new object[] { notables }) });
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("sending recruits to the guests", ex, RecruitSlotsFeature.FeatureId);
            }
        }

        private static void Resolve()
        {
            _resolved = true;
            var broker = AccessTools.TypeByName("Common.Messaging.MessageBroker");
            var message = AccessTools.TypeByName(MessageType);
            _broker = broker?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            MethodInfo publish = null;
            foreach (var method in broker?.GetMethods() ?? new MethodInfo[0])
                if (method.Name == "Publish" && method.IsGenericMethodDefinition && method.GetParameters().Length == 2) publish = method;
            var constructor = message?.GetConstructor(new[] { typeof(Dictionary<Hero, CharacterObject[]>) });
            if (_broker == null || publish == null || constructor == null)
            {
                CoopChat.Unavailable("message for changed recruits (VolunteersUpdated)", "guests see a castle's recruits as they were when they joined", RecruitSlotsFeature.FeatureId);
                return;
            }

            _publish = publish.MakeGenericMethod(message);
            _message = constructor;
        }
    }
}
