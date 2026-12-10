using System;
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

        public override void OnGameEnd(Game game) => _ready = false;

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
                return exclusive ? RecruitSlots.ScaleExclusiveMax(max, mult) : RecruitSlots.ScaleInclusiveMax(max, mult);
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
                return Math.Min(RecruitSlots.ScaleExclusiveMax(max, mult), slotCount);
            }
            catch (Exception ex)
            {
                Log.Error(RecruitSlotsFeature.FeatureId, ex, "MaximumIndexGarrisonCanRecruitFromHero");
                return max;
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
