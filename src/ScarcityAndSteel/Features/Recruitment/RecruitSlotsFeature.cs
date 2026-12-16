using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Playtest Imp #4: every notable offers <c>recruit.slots.mult</c> (5) times vanilla's 6 recruit slots, 30 by default.
    /// Each vanilla slot becomes a group of slots that refill with that slot's chance and open when vanilla opens that
    /// slot (<see cref="RecruitSlots"/>); with slow refill every empty slot refills on its own day of the refill window
    /// (<c>recruit.slow_refill.min_days</c> to <c>max_days</c>, <see cref="SlowRefillFeature"/>).
    ///
    /// Parts (see RecruitSlotsPatches.cs): the slot arrays (<c>Hero.VolunteerTypes</c>) are enlarged on every machine
    /// (loaded and new games, new heroes, heroes Coop creates on clients, settings changes); the game's loops over 6
    /// slots in the daily refill and in AI recruiting run over the slots in force; the player's list, AI settlement
    /// scoring and the garrison's reach scale with the groups; the recruitment screen loads our grid prefab
    /// (SnsRecruitmentPopup) instead of the one-row vanilla layout. If the game's loops can't be patched, everything
    /// stays vanilla (6 slots).
    /// </summary>
    public sealed class RecruitSlotsFeature : Feature
    {
        internal const string FeatureId = "recruit.slots";

        private static bool _subscribed;
        private static bool _ready;

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitSlots;

        /// <summary>Innermost VolunteerModel decorator: the others (refill, rights, rarity) see real slot indices.</summary>
        public override int Order => -10;

        public override void OnLoad(Harmony harmony)
        {
            if (_subscribed) return;
            _subscribed = true;
            Settings.Changed += OnSettingsChanged;
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsRecruitSlotsVolunteerModel());

        public override void OnGameInitializationFinished(Game game)
        {
            if (Campaign.Current == null) return;
            _ready = true;
            var enlarged = RecruitSlotsState.EnsureAll();
            if (enlarged > 0)
                Log.Info("[" + FeatureId + "] " + enlarged + " heroes now have " + RecruitSlotsState.SlotCount + " recruit slots.");
            if (!RecruitSlotsState.LoopsPatched)
                Log.Warn("[" + FeatureId + "] the game's recruiting loops are not patched; notables keep vanilla's 6 recruit slots.");
        }

        public override void OnGameEnd(Game game)
        {
            _ready = false;
            SnsRecruitSlotsVolunteerModel.Forget();
        }

        public override string Describe()
        {
            if (!RecruitSlotsState.LoopsPatched) return "off: the game's recruiting loops could not be patched";
            var slots = RecruitSlotsState.SlotCount;
            if (slots <= RecruitSlots.VanillaSlots) return "6 slots per notable (vanilla)";
            return slots + " slots per notable; screen " + (RecruitSlotsScreen.ShowsExtraSlots() ? "grid" : "vanilla (grid prefab not loaded)");
        }

        private static void OnSettingsChanged()
        {
            if (!_ready || Campaign.Current == null) return;
            try
            {
                RecruitSlotsState.EnsureAll();
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "settings changed");
            }
        }
    }

    /// <summary>The slots in force and the slot arrays.</summary>
    internal static class RecruitSlotsState
    {
        // Set by the transpilers (module load, and again whenever Harmony rebuilds the patched method).
        internal static volatile bool RefillLoopsPatched;
        internal static volatile bool RecruitLoopsPatched;
        internal static volatile bool ScreenPatched;

        /// <summary>Both of the game's slot loops run over the slots in force; without them the extra slots stay off.</summary>
        internal static bool LoopsPatched => RefillLoopsPatched && RecruitLoopsPatched;

        /// <summary>The multiplier in force: the settings' while the feature is on and patched, otherwise 1.</summary>
        internal static int Mult => LoopsPatched ? RecruitSlots.MultFor(Settings.On(K.RecruitSlots), Settings.Int(K.RecruitSlotsMult)) : 1;

        /// <summary>Recruit slots per notable in force (6 when off).</summary>
        internal static int SlotCount => RecruitSlots.VanillaSlots * Mult;

        /// <summary>Gives the hero room for <paramref name="slotCount"/> slots (never shrinks); true if the array was replaced.</summary>
        internal static bool Ensure(Hero hero, int slotCount)
        {
            var slots = hero?.VolunteerTypes;
            if (slots == null || slots.Length >= slotCount) return false;
            hero.VolunteerTypes = RecruitSlots.Enlarge(slots, slotCount);
            return true;
        }

        /// <summary>Enlarges every hero's slot array to the slots in force. Every machine: each enlarges its own copy.</summary>
        internal static int EnsureAll()
        {
            var slotCount = SlotCount;
            if (slotCount <= RecruitSlots.VanillaSlots) return 0;
            var enlarged = 0;
            foreach (var hero in Hero.AllAliveHeroes)
                if (Ensure(hero, slotCount)) enlarged++;
            foreach (var hero in Hero.DeadOrDisabledHeroes)
                if (Ensure(hero, slotCount)) enlarged++;
            return enlarged;
        }

        /// <summary>
        /// Enlarges the slot arrays of a settlement's notables and returns how many slots the game's loops may visit
        /// there (the slots in force, or fewer if an array somehow stayed short).
        /// </summary>
        internal static int PrepareSettlement(Settlement settlement)
        {
            var slotCount = SlotCount;
            if (slotCount <= RecruitSlots.VanillaSlots || settlement == null) return RecruitSlots.VanillaSlots;
            var shortest = int.MaxValue;
            foreach (var notable in settlement.Notables)
            {
                if (notable == null) continue;
                Ensure(notable, slotCount);
                var slots = notable.VolunteerTypes;
                if (slots != null && slots.Length < shortest) shortest = slots.Length;
            }

            return shortest == int.MaxValue ? slotCount : RecruitSlots.LoopSlots(slotCount, shortest);
        }
    }

    /// <summary>Which recruitment screen layout is used.</summary>
    internal static class RecruitSlotsScreen
    {
        internal const string VanillaMovie = "RecruitmentPopup";
        internal const string GridMovie = "SnsRecruitmentPopup";

        private static bool _missingReported;

        /// <summary>
        /// True when the recruitment screen shows more than 6 slots per notable: the slots are in force, the screen is
        /// patched and our grid prefab is loaded. The player's list and the screen layout both follow this.
        /// </summary>
        internal static bool ShowsExtraSlots()
        {
            if (!RecruitSlotsState.ScreenPatched || RecruitSlotsState.SlotCount <= RecruitSlots.VanillaSlots) return false;
            try
            {
                var factory = UIResourceManager.WidgetFactory;
                if (factory == null) return false;
                if (factory.IsCustomType(GridMovie)) return true;
                if (!_missingReported)
                {
                    _missingReported = true;
                    Log.Warn("[" + RecruitSlotsFeature.FeatureId + "] the prefab " + GridMovie + " is not loaded; the recruitment screen shows vanilla's 6 slots per notable.");
                }
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "recruitment screen prefab");
            }

            return false;
        }
    }

    /// <summary>
    /// VolunteerModel decorator mapping the game's slot questions to slot groups (<see cref="RecruitSlots"/>). The
    /// innermost of the mod's decorators, so the game's model (or another mod's) answers for the vanilla slot while
    /// the outer ones (slow refill, rights) see the real slot. Deterministic; every machine.
    /// </summary>
    public sealed class SnsRecruitSlotsVolunteerModel : VolunteerModel
    {
        /// <summary>The game's "use the real relation" value for <c>useValueAsRelation</c>.</summary>
        private const int RealRelation = -101;

        /// <summary>A relation at which the game opens slots to anybody, for asking about a recruit alone.</summary>
        private const int BestRelation = 100;

        private static readonly CharacterObject[] NoRecruits = new CharacterObject[0];

        private readonly Dictionary<ValueTuple<object, object>, bool> _deserts = new Dictionary<ValueTuple<object, object>, bool>();
        private readonly CharacterObject[] _alone = new CharacterObject[1];
        private int _desertsDay = int.MinValue;

        public SnsRecruitSlotsVolunteerModel()
        {
            Instance = this;
        }

        /// <summary>The decorator of the running campaign.</summary>
        internal static SnsRecruitSlotsVolunteerModel Instance { get; private set; }

        internal static void Forget() => Instance = null;

        public override int MaxVolunteerTier => BaseModel.MaxVolunteerTier;

        public override CharacterObject GetBasicVolunteer(Hero hero) => BaseModel.GetBasicVolunteer(hero);

        public override bool CanHaveRecruits(Hero hero) => BaseModel.CanHaveRecruits(hero);

        public override int MaximumIndexHeroCanRecruitFromHero(Hero buyerHero, Hero sellerHero, int useValueAsRelation = -101)
        {
            var max = BaseModel.MaximumIndexHeroCanRecruitFromHero(buyerHero, sellerHero, useValueAsRelation);
            try
            {
                var mult = RecruitSlotsState.Mult;
                var slots = sellerHero?.VolunteerTypes;
                if (mult <= 1 || slots == null || slots.Length < RecruitSlots.VanillaSlots * mult) return max;
                // AI recruiting reads the maximum as "slot < max", and so does the recruitment screen's relation hint,
                // which asks with hypothetical relations; the screen's lock (HeroHelper.HeroCanRecruitFromHero) reads
                // "slot <= max". Either way a whole group opens when vanilla opens its slot.
                var exclusive = RecruitSlotsAiPatch.InAiRecruiting || useValueAsRelation != RealRelation;
                var scaled = exclusive ? RecruitSlots.ScaleExclusiveMax(max, mult) : RecruitSlots.ScaleInclusiveMax(max, mult);
                if (!GameWorld.MiddleEarth || scaled < 0) return scaled;
                var end = exclusive ? scaled : scaled + 1;
                var open = EndBeforeDeserters(buyerHero, sellerHero, slots, end);
                return open >= end ? scaled : exclusive ? open : open - 1;
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "MaximumIndexHeroCanRecruitFromHero");
                return max;
            }
        }

        public override int MaximumIndexGarrisonCanRecruitFromHero(Settlement settlement, Hero sellerHero)
        {
            var max = BaseModel.MaximumIndexGarrisonCanRecruitFromHero(settlement, sellerHero);
            try
            {
                var mult = RecruitSlotsState.Mult;
                var slots = sellerHero?.VolunteerTypes;
                if (mult <= 1 || slots == null) return max;
                var slotCount = RecruitSlots.VanillaSlots * mult;
                // Garrison auto-recruitment reads VolunteerTypes[i] for every i < max without a length check.
                if (slots.Length < slotCount) return Math.Min(max, slots.Length);
                var scaled = Math.Min(RecruitSlots.ScaleExclusiveMax(max, mult), slotCount);
                return GameWorld.MiddleEarth ? EndBeforeDeserters(settlement, sellerHero, slots, scaled) : scaled;
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "MaximumIndexGarrisonCanRecruitFromHero");
                return max;
            }
        }

        /// <summary>
        /// Middle-earth: how many of a notable's first <paramref name="end"/> slots a buyer may go through (a hero, or a
        /// settlement for its garrison). Tales from the Age of Men lets nobody reach past the first recruit whose people
        /// would desert his side, and compares that recruit's slot with the game's 6; here it is compared with the slots in
        /// force. Its own model says who would desert: it is asked about a notable who offers only that recruit.
        /// </summary>
        internal int EndBeforeDeserters(object buyer, Hero seller, CharacterObject[] slots, int end)
            => buyer == null || end <= 0 ? end : RecruitSlots.FirstRefused(slots, end, troop => WouldDesert(buyer, seller, troop));

        /// <summary>The answer depends on the buyer's side and the recruit's people; it is kept for the campaign day.</summary>
        private bool WouldDesert(object buyer, Hero seller, CharacterObject troop)
        {
            var day = (int)CampaignTime.Now.ToDays;
            if (day != _desertsDay)
            {
                _deserts.Clear();
                _desertsDay = day;
            }

            var key = new ValueTuple<object, object>(buyer, troop.Culture);
            if (_deserts.TryGetValue(key, out var known)) return known;
            var without = MaxWhenOffering(buyer, seller, NoRecruits);
            if (without <= 0) return false; // closed to this buyer for another reason, so this says nothing about the recruit
            _alone[0] = troop;
            var refused = MaxWhenOffering(buyer, seller, _alone) < without;
            _deserts[key] = refused;
            return refused;
        }

        private int MaxWhenOffering(object buyer, Hero seller, CharacterObject[] offer)
        {
            var slots = seller.VolunteerTypes;
            seller.VolunteerTypes = offer;
            try
            {
                return buyer is Settlement garrison
                    ? BaseModel.MaximumIndexGarrisonCanRecruitFromHero(garrison, seller)
                    : BaseModel.MaximumIndexHeroCanRecruitFromHero((Hero)buyer, seller, BestRelation);
            }
            finally
            {
                seller.VolunteerTypes = slots;
            }
        }

        public override float GetDailyVolunteerProductionProbability(Hero hero, int index, Settlement settlement)
        {
            var slot = index;
            CharacterObject[] slots = null;
            CharacterObject own = null;
            CharacterObject head = null;
            var swap = false;
            try
            {
                slot = RecruitSlots.VanillaSlotOf(index, RecruitSlotsState.Mult);
                slots = hero?.VolunteerTypes;
                if (slot != index && slots != null && index >= 0 && index < slots.Length && slot < slots.Length)
                {
                    own = slots[index];
                    head = slots[slot];
                    swap = !ReferenceEquals(own, head);
                }
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "GetDailyVolunteerProductionProbability");
                slot = index;
                swap = false;
            }

            if (!swap) return BaseModel.GetDailyVolunteerProductionProbability(hero, slot, settlement);

            // The game's model also looks at the troop in the slot it is asked about (Cavalry Tactics speeds up mounted
            // volunteers): for the call, its vanilla slot holds this slot's troop. Restored before returning; nothing
            // else runs in between, and the write is outside Coop's synchronised methods.
            slots[slot] = own;
            try
            {
                return BaseModel.GetDailyVolunteerProductionProbability(hero, slot, settlement);
            }
            finally
            {
                slots[slot] = head;
            }
        }
    }
}
