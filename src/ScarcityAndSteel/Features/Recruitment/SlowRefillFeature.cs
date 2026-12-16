using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.GameMenu.Recruitment;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Spec 1.1 / playtest Imp: recruits replenish extremely slowly. Every empty volunteer slot of a notable refills no
    /// sooner than <c>recruit.slow_refill.min_days</c> (84, one in-game year) and no later than <c>max_days</c> (126) after
    /// it was emptied, on a uniformly random day of that window (Core: <see cref="RefillWindow"/>,
    /// <see cref="RefillSchedule"/>).
    /// <list type="bullet">
    /// <item>Authority only (the game's daily volunteer update runs only there; Coop replicates the slots it changes):
    ///   a prefix on <c>RecruitmentCampaignBehavior.UpdateVolunteersOfNotablesInSettlement</c> keeps one due day per
    ///   empty slot per notable and says how many slots may fill today; the volunteer model then lets exactly those
    ///   empty slots fill (chance 1) and no others (chance 0). Filled slots keep the game's chance (upgrade rolls).</item>
    /// <item>The due days are saved with the campaign (key <c>sns_refill_due_v1</c>, one string).</item>
    /// <item>The game's own modifiers of an empty slot's chance (the campaign's recruitment-rate option, the Cantons
    ///   policy as the game reads it) scale the window by the same factor.</item>
    /// </list>
    /// </summary>
    public sealed class SlowRefillFeature : Feature
    {
        internal const string FeatureId = "recruit.slow_refill";

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitSlowRefill;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            RefillWindowState.Reset();
            starter.AddModel(new SnsVolunteerRefillModel());
            starter.AddBehavior(new RefillWindowBehavior());
        }

        public override void OnGameEnd(Game game)
        {
            RefillWindowState.Reset();
            SnsVolunteerRefillModel.Forget();
        }

        public override string Describe()
        {
            RefillWindow.Bounds(Settings.Int(K.RecruitRefillMinDays), Settings.Int(K.RecruitRefillMaxDays), 1.0, out var low, out var high);
            var text = "an empty slot refills " + low + " to " + high + " days after it emptied";
            if (!RefillWindowPatch.Installed)
                return text + "; daily update NOT patched: a daily chance averaging "
                            + RefillWindow.MiddleDays(low, high).ToString("0") + " days applies instead";
            if (GameWorld.MiddleEarth) text += CastleRecruitsPatch.Installed ? ", in castles too" : ", but castles refill by their own rule";
            var schedule = RefillWindowState.Schedule;
            return text + "; " + (NetworkRole.IsAuthority
                ? schedule.TotalDue + " empty slots timed at " + schedule.Count + " notables"
                : "timed by the host");
        }
    }

    /// <summary>
    /// VolunteerModel decorator (outermost of the mod's): once the campaign has started, an empty slot fills only when
    /// the refill window allows it today (chance 1, else 0); filled slots keep the game's chance (upgrade rolls). Its
    /// only consumer is the authority's daily update, which our prefix prepares; any other caller sees 0 for empty
    /// slots. Vanilla while a new campaign is created (initial volunteers).
    /// </summary>
    public sealed class SnsVolunteerRefillModel : VolunteerModel
    {
        /// <summary>The decorator of the running campaign: its base model gives the game's chance for the window factor.</summary>
        internal static SnsVolunteerRefillModel Instance { get; private set; }

        internal static void Forget() => Instance = null;

        public SnsVolunteerRefillModel()
        {
            Instance = this;
        }

        public override int MaxVolunteerTier => BaseModel.MaxVolunteerTier;

        public override int MaximumIndexHeroCanRecruitFromHero(Hero buyerHero, Hero sellerHero, int useValueAsRelation = -101)
            => BaseModel.MaximumIndexHeroCanRecruitFromHero(buyerHero, sellerHero, useValueAsRelation);

        public override int MaximumIndexGarrisonCanRecruitFromHero(Settlement settlement, Hero sellerHero)
            => BaseModel.MaximumIndexGarrisonCanRecruitFromHero(settlement, sellerHero);

        public override CharacterObject GetBasicVolunteer(Hero hero) => BaseModel.GetBasicVolunteer(hero);

        public override bool CanHaveRecruits(Hero hero) => BaseModel.CanHaveRecruits(hero);

        public override float GetDailyVolunteerProductionProbability(Hero hero, int index, Settlement settlement)
        {
            var windowed = false;
            try
            {
                windowed = Settings.On(K.RecruitSlowRefill) && CampaignState.Started && IsEmptySlot(hero, index);
                if (windowed && RefillWindowPatch.Installed) return RefillWindowState.TryFill(hero) ? 1f : 0f;
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "GetDailyVolunteerProductionProbability");
                windowed = false;
            }

            var probability = BaseChance(hero, index, settlement);
            if (!windowed) return probability;
            try
            {
                // Fallback when the daily update isn't patched: the old scaled daily chance, averaging the window's middle.
                var num = VolunteerRefill.RealmNum(RefillWindowState.RealmScore(hero), hero.CurrentSettlement != null);
                var middle = RefillWindow.MiddleDays(Settings.Int(K.RecruitRefillMinDays), Settings.Int(K.RecruitRefillMaxDays));
                return VolunteerRefill.ScaleFillProbability(probability, VolunteerRefill.FillFactor(num, middle));
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "GetDailyVolunteerProductionProbability (fallback)");
                return probability;
            }
        }

        /// <summary>
        /// The game's chance (the models below this one) for a slot, without the refill window. The game's model only
        /// knows towns and villages and fails on a castle, so a castle's notable is asked about in one of its villages
        /// (<see cref="CastleRecruits.PlaceToAskAbout"/>); a castle without villages gets the game's plain chance.
        /// </summary>
        internal float BaseChance(Hero hero, int index, Settlement settlement)
        {
            var place = CastleRecruits.PlaceToAskAbout(settlement);
            if (place != null || settlement == null) return BaseModel.GetDailyVolunteerProductionProbability(hero, index, place);
            var num = VolunteerRefill.RealmNum(RefillWindowState.RealmScore(hero), hero?.CurrentSettlement != null);
            return (float)VolunteerRefill.VanillaSlotProbability(num, RecruitSlots.VanillaSlotOf(index, RecruitSlotsState.Mult));
        }

        private static bool IsEmptySlot(Hero hero, int index)
        {
            var slots = hero?.VolunteerTypes;
            return slots != null && index >= 0 && index < slots.Length && slots[index] == null;
        }
    }

    /// <summary>
    /// The daily volunteer update (<c>RecruitmentCampaignBehavior.UpdateVolunteersOfNotablesInSettlement</c>,
    /// authority only): the prefix reconciles each notable's due days with his empty slots and allows today's fills;
    /// the finalizer clears the allowances and puts back a due day that was allowed but didn't fill. Runs after the
    /// slots prefix (<see cref="RecruitSlotsRefillPatch"/>), which enlarges the arrays and sets the loop's slot count.
    /// Never skips the original (Coop's transpiler and snapshot on this method run unchanged).
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "UpdateVolunteersOfNotablesInSettlement")]
    internal static class RefillWindowPatch
    {
        private static int _installed; // 0 unknown, 1 installed, 2 missing

        /// <summary>
        /// This prefix is on the game's daily update (checked once through Harmony). Without it the volunteer model
        /// falls back to a scaled daily chance instead of refusing every empty slot.
        /// </summary>
        internal static bool Installed
        {
            get
            {
                var state = _installed;
                if (state != 0) return state == 1;
                var yes = false;
                try
                {
                    var original = AccessTools.Method(typeof(RecruitmentCampaignBehavior), "UpdateVolunteersOfNotablesInSettlement");
                    var info = original == null ? null : Harmony.GetPatchInfo(original);
                    yes = info != null && info.Prefixes.Any(p => p?.PatchMethod?.DeclaringType == typeof(RefillWindowPatch));
                }
                catch (Exception ex)
                {
                    Log.Error(SlowRefillFeature.FeatureId, ex, "patch check");
                }

                _installed = yes ? 1 : 2;
                if (!yes)
                    Log.Warn("[" + SlowRefillFeature.FeatureId + "] the game's daily volunteer update is not patched; empty slots refill "
                             + "by a daily chance averaging the window's middle instead of the refill window.");
                return yes;
            }
        }

        [HarmonyPriority(Priority.Low)]
        private static void Prefix(Settlement settlement, out RefillWindowState.Day __state)
        {
            __state = RefillWindowState.Current;
            try
            {
                RefillWindowState.Begin(settlement);
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "daily update (before)");
            }
        }

        // Returns nothing, so an exception of the original is rethrown unchanged.
        private static void Finalizer(RefillWindowState.Day __state)
        {
            try
            {
                RefillWindowState.End(__state);
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "daily update (after)");
            }
        }
    }

    /// <summary>The refill window's state on the authority: the schedule and the running daily update's allowances.</summary>
    internal static class RefillWindowState
    {
        internal static readonly RefillSchedule Schedule = new RefillSchedule();

        [ThreadStatic] private static Day _current;

        /// <summary>The running daily update's allowances (null outside one).</summary>
        internal static Day Current => _current;

        /// <summary>One daily update of one settlement: today's allowance per notable.</summary>
        internal sealed class Day
        {
            public int Today;
            public readonly Dictionary<Hero, Turn> Turns = new Dictionary<Hero, Turn>();
        }

        internal sealed class Turn
        {
            public string Id;
            public int Active;
            public int EmptyBefore;
            public int Allowed;
            public int Left;
        }

        internal static void Reset()
        {
            Schedule.Clear();
            _current = null;
        }

        internal static int Today()
        {
            var days = CampaignTime.Now.ToDays;
            return days > 0 && days < int.MaxValue / 2 ? (int)days : 0;
        }

        /// <summary>
        /// Prefix: reconciles the due days of the settlement's notables (those the game's loop updates: alive and able
        /// to have recruits) with their empty slots and records how many may fill today (the context
        /// <see cref="Current"/> until <see cref="End"/>). The game's own update comes by every castle without doing
        /// anything there; only <see cref="CastleRecruits"/> passes <paramref name="castles"/>.
        /// </summary>
        internal static void Begin(Settlement settlement, bool castles = false)
        {
            if (settlement == null || !NetworkRole.IsAuthority || !CampaignState.Started) return;
            if (!Settings.On(K.RecruitSlowRefill))
            {
                // Off: the game's daily chance applies; switching it on again starts a full window for every empty slot.
                if (Schedule.Count > 0) Schedule.Clear();
                return;
            }

            if (!(settlement.IsTown || settlement.IsVillage || (castles && settlement.IsCastle))) return;
            var day = new Day { Today = Today() };
            var minDays = Settings.Int(K.RecruitRefillMinDays);
            var maxDays = Settings.Int(K.RecruitRefillMaxDays);
            foreach (var notable in settlement.Notables)
            {
                if (notable == null || !notable.CanHaveRecruits || !notable.IsAlive) continue;
                var slots = notable.VolunteerTypes;
                if (slots == null) continue;
                // The slots the game's loop visits (the slots prefix has set them for this settlement); higher ones are hidden.
                var active = Math.Min(RecruitSlotLoops.Current(), slots.Length);
                var empty = CountEmpty(slots, active);
                var draw = new DelayDraw(notable, settlement, slots, active, minDays, maxDays);
                var allowed = Schedule.Reconcile(notable.StringId, empty, day.Today, draw.Next);
                day.Turns[notable] = new Turn { Id = notable.StringId, Active = active, EmptyBefore = empty, Allowed = allowed, Left = allowed };
            }

            _current = day;
        }

        /// <summary>The volunteer model, for an empty slot during the daily update: true (and one due day used) if it may fill.</summary>
        internal static bool TryFill(Hero hero)
        {
            var day = _current;
            if (day == null || hero == null || !day.Turns.TryGetValue(hero, out var turn) || turn.Left <= 0) return false;
            if (!Schedule.TryConsume(turn.Id, day.Today))
            {
                turn.Left = 0;
                return false;
            }

            turn.Left--;
            return true;
        }

        /// <summary>
        /// Finalizer: clears the allowances. A due day used without the slot filling (no basic volunteer, another mod
        /// changed the outcome, the update failed half-way) is put back for the next daily update.
        /// </summary>
        internal static void End(Day previous)
        {
            var day = _current;
            _current = previous;
            if (day == null || ReferenceEquals(day, previous)) return;
            foreach (var pair in day.Turns)
            {
                var turn = pair.Value;
                var used = turn.Allowed - turn.Left;
                if (used <= 0) continue;
                var filled = Math.Max(0, turn.EmptyBefore - CountEmpty(pair.Key.VolunteerTypes, turn.Active));
                if (used > filled) Schedule.Refund(turn.Id, used - filled, day.Today);
            }
        }

        /// <summary>
        /// Single-player hint for an empty, open slot: when a recruit should appear in it, assuming no lower slot empties
        /// first (the game fills a notable's empty slots in order). Null when there is nothing to say.
        /// </summary>
        internal static string HintFor(Hero notable, int index)
        {
            var slots = notable?.VolunteerTypes;
            if (slots == null || !notable.IsAlive || index < 0 || index >= slots.Length || slots[index] != null) return null;
            var active = Math.Min(RecruitSlotsState.SlotCount, slots.Length);
            if (index >= active) return null;
            var rank = 0;
            for (var i = 0; i < index; i++)
                if (slots[i] == null) rank++;
            var days = Schedule.DaysUntilDue(notable.StringId, rank, Today());
            if (days == null)
            {
                RefillWindow.Bounds(Settings.Int(K.RecruitRefillMinDays), Settings.Int(K.RecruitRefillMaxDays), 1.0, out var low, out var high);
                return "Scarcity & Steel: a new recruit should appear here " + low + " to " + high + " days from now.";
            }

            return days.Value <= 0
                ? "Scarcity & Steel: a new recruit should appear here within a day."
                : "Scarcity & Steel: a new recruit should appear here in about " + days.Value + (days.Value == 1 ? " day." : " days.");
        }

        /// <summary>The game's realm score for a notable (see <see cref="VolunteerRefill"/>).</summary>
        internal static int RealmScore(Hero hero)
        {
            var faction = hero?.CurrentSettlement?.MapFaction;
            if (faction == null) return 0;
            var score = 0;
            foreach (var fief in faction.Fiefs)
            {
                if (fief == null) continue;
                var villages = fief.Villages?.Count ?? 0;
                score += fief.IsTown ? VolunteerRefill.TownScore(fief.Prosperity, villages) : VolunteerRefill.CastleScore(villages);
            }

            return score;
        }

        private static int CountEmpty(CharacterObject[] slots, int active)
        {
            if (slots == null) return 0;
            var end = Math.Min(active, slots.Length);
            var empty = 0;
            for (var i = 0; i < end; i++)
                if (slots[i] == null) empty++;
            return empty;
        }

        /// <summary>
        /// Draws the delays of a notable's newly empty slots. The window factor (the game's own modifiers of an empty
        /// slot's chance) is worked out on the first draw only, so a quiet day costs nothing.
        /// </summary>
        private sealed class DelayDraw
        {
            private readonly Hero _notable;
            private readonly Settlement _settlement;
            private readonly CharacterObject[] _slots;
            private readonly int _active;
            private readonly int _minDays;
            private readonly int _maxDays;
            private bool _ready;
            private int _low;
            private int _high;

            public DelayDraw(Hero notable, Settlement settlement, CharacterObject[] slots, int active, int minDays, int maxDays)
            {
                _notable = notable;
                _settlement = settlement;
                _slots = slots;
                _active = active;
                _minDays = minDays;
                _maxDays = maxDays;
            }

            public int Next()
            {
                if (!_ready)
                {
                    _ready = true;
                    RefillWindow.Bounds(_minDays, _maxDays, Factor(), out _low, out _high);
                }

                return RefillWindow.DrawDelay(_low, _high, MBRandom.RandomFloat);
            }

            /// <summary>The game's chance for an empty slot over the plain vanilla chance of the same vanilla slot.</summary>
            private double Factor()
            {
                try
                {
                    var model = SnsVolunteerRefillModel.Instance;
                    var index = Array.IndexOf(_slots, null, 0, _active);
                    if (model == null || index < 0) return 1.0;
                    var vanillaSlot = RecruitSlots.VanillaSlotOf(index, RecruitSlotsState.Mult);
                    var num = VolunteerRefill.RealmNum(RealmScore(_notable), _notable.CurrentSettlement != null);
                    return RefillWindow.ModifierFactor(model.BaseChance(_notable, index, _settlement),
                        VolunteerRefill.VanillaSlotProbability(num, vanillaSlot));
                }
                catch (Exception ex)
                {
                    Log.Error(SlowRefillFeature.FeatureId, ex, "refill window factor");
                    return 1.0;
                }
            }
        }
    }

    /// <summary>
    /// Saves the due days (one string, key <c>sns_refill_due_v1</c>; dead heroes are left out). Without the mod the
    /// string is ignored; unreadable data is logged and the schedule starts fresh (empty slots get a full window at the
    /// next daily update).
    /// </summary>
    internal sealed class RefillWindowBehavior : CampaignBehaviorBase
    {
        internal const string SaveKey = "sns_refill_due_v1";

        public override void RegisterEvents()
        {
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                string text = null;
                if (dataStore.IsSaving)
                {
                    var alive = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var hero in Hero.AllAliveHeroes)
                        if (hero?.StringId != null) alive.Add(hero.StringId);
                    text = RefillWindowState.Schedule.Serialize(alive.Contains);
                }

                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (dataStore.IsLoading) Load(text);
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "SyncData");
            }
        }

        private static void Load(string text)
        {
            var loaded = RefillSchedule.Parse(text, out var problem);
            if (problem != null)
                Log.Warn("[" + SlowRefillFeature.FeatureId + "] saved refill days: " + problem
                         + "; those notables' empty slots start a full refill window at the next daily update.");
            RefillWindowState.Schedule.ReplaceWith(loaded);
            if (loaded.Count > 0)
                Log.Info("[" + SlowRefillFeature.FeatureId + "] refill days loaded: " + loaded.TotalDue + " empty slots at " + loaded.Count + " notables.");
        }
    }

    /// <summary>
    /// Single-player: an empty recruit slot's hint (the game's "new troops will come", and for a slot the relation still
    /// locks the game's relation line) also says roughly when, from the schedule. Only where the schedule lives
    /// (single-player); a co-op player's game keeps the game's hint. A slot locked by the recruiting rights gets the
    /// rights reason instead (<see cref="RightsLockedHintPatch"/>, applied after this one). UI only.
    /// </summary>
    [HarmonyPatch(typeof(RecruitVolunteerTroopVM), nameof(RecruitVolunteerTroopVM.ExecuteBeginHint))]
    internal static class RefillHintPatch
    {
        private const string NewTroopText = "str_recruit_volunteers_new_troop";
        // The game set its REL1 / REL2 text variables for this line just before (ExecuteBeginHint, v1.5.7).
        private const string NotEnoughRelationText = "str_recruit_volunteers_not_enough_relation";

        // Before the rights hint (normal priority), whose reason must win on a slot the rights lock.
        [HarmonyPriority(Priority.High)]
        private static void Postfix(RecruitVolunteerTroopVM __instance)
        {
            try
            {
                if (__instance == null || __instance.Character != null) return;
                if (NetworkRole.CoopActive || !NetworkRole.IsAuthority || !NetworkRole.HasLocalPlayer) return;
                if (!Settings.On(K.RecruitSlowRefill) || !CampaignState.Started || !RefillWindowPatch.Installed) return;
                // In Middle-earth a locked slot's hint gives TAOM's own reason, which may be another than the relation.
                if (GameWorld.MiddleEarth && !__instance.PlayerHasEnoughRelation) return;
                var line = RefillWindowState.HintFor(__instance.Owner?.OwnerHero, __instance.Index);
                if (line == null) return;
                var text = Join(Text(NewTroopText), __instance.PlayerHasEnoughRelation ? null : Text(NotEnoughRelationText));
                MBInformationManager.ShowHint(Join(text, line));
            }
            catch (Exception ex)
            {
                Log.Error(SlowRefillFeature.FeatureId, ex, "empty slot hint");
            }
        }

        private static string Text(string id) => GameTexts.FindText(id)?.ToString();

        private static string Join(string first, string second)
            => string.IsNullOrEmpty(first) ? second : string.IsNullOrEmpty(second) ? first : first + "\n" + second;
    }
}
