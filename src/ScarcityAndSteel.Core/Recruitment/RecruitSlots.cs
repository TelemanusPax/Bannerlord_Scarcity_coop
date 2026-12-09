using System;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// More recruit slots per notable (playtest Imp #4: "if there are 20 slots of recruits, there should now be 100").
    ///
    /// Vanilla (v1.5.7 IL) gives every notable 6 volunteer slots (<c>Hero.VolunteerTypes</c>, a 6-element array) and
    /// reads them in a few places: the daily refill (<c>RecruitmentCampaignBehavior.UpdateVolunteersOfNotablesInSettlement</c>,
    /// slot i fills with chance <c>p(i) = 0.75 * num^(i+1)</c>, then an ordering pass), AI recruiting
    /// (<c>RecruitVolunteersFromNotable</c>), the player's list (<c>HeroHelper.GetVolunteerTroopsOfHeroForRecruitment</c>),
    /// AI settlement scoring (first 4 slots, 2 in another realm) and relation-based access
    /// (<c>VolunteerModel.MaximumIndexHeroCanRecruitFromHero</c>, 0..6).
    ///
    /// The mod turns each vanilla slot into a group of <c>mult</c> slots: slot i belongs to vanilla slot
    /// <see cref="VanillaSlotOf"/> = i / mult, refills with that slot's chance, and opens when vanilla would open that
    /// slot. So a notable holds <c>6 * mult</c> recruits when full, and everything that depended on "slot i" scales by
    /// group.
    /// </summary>
    public static class RecruitSlots
    {
        public const int VanillaSlots = 6;
        public const int MinMult = 1;
        public const int MaxMult = 10;

        public static int ClampMult(int mult) => mult < MinMult ? MinMult : mult > MaxMult ? MaxMult : mult;

        /// <summary>The multiplier in force (1 when the feature is off).</summary>
        public static int MultFor(bool enabled, int mult) => enabled ? ClampMult(mult) : 1;

        /// <summary>Slots a notable has: 6 × the multiplier in force.</summary>
        public static int SlotCount(bool enabled, int mult) => VanillaSlots * MultFor(enabled, mult);

        /// <summary>The vanilla slot (0–5) whose daily chance slot <paramref name="index"/> uses.</summary>
        public static int VanillaSlotOf(int index, int mult)
        {
            if (index < 0 || mult <= 1) return index;
            var slot = index / mult;
            return slot >= VanillaSlots ? VanillaSlots - 1 : slot;
        }

        /// <summary>
        /// Scales a vanilla maximum index that is read inclusively (slot i open when i &lt;= max: the player's
        /// recruitment screen, <c>HeroHelper.HeroCanRecruitFromHero</c>). Vanilla slots 0..max become slots
        /// 0..(max + 1) × mult − 1; a negative maximum (nothing open) stays as it is.
        /// </summary>
        public static int ScaleInclusiveMax(int vanillaMax, int mult)
            => vanillaMax < 0 || mult <= 1 ? vanillaMax : SaturatingMul(vanillaMax + 1, mult) - 1;

        /// <summary>
        /// Scales a vanilla maximum index that is read exclusively (slot i open when i &lt; max: AI recruiting, garrison
        /// auto-recruitment). Vanilla slots 0..max − 1 become slots 0..max × mult − 1.
        /// </summary>
        public static int ScaleExclusiveMax(int vanillaMax, int mult)
            => vanillaMax <= 0 || mult <= 1 ? vanillaMax : SaturatingMul(vanillaMax, mult);

        /// <summary>A number of leading slots vanilla looks at (AI settlement scoring: 4, or 2 in another realm), scaled.</summary>
        public static int ScaleWindow(int vanillaWindow, int mult)
            => vanillaWindow <= 0 || mult <= 1 ? vanillaWindow : SaturatingMul(vanillaWindow, mult);

        /// <summary>
        /// Recruiting passes an AI party makes per recruiting call. Vanilla's pass takes at most one recruit per notable;
        /// with <c>mult</c> times the recruits a notable may give up to <c>mult</c>, the same share of his pool.
        /// </summary>
        public static int AiPasses(int mult) => mult < 1 ? 1 : mult;

        /// <summary>
        /// The slot array with room for <paramref name="slotCount"/> slots: the same array when it is long enough
        /// (arrays never shrink, so lowering the setting keeps the recruits in the higher slots for later), otherwise a
        /// copy padded with empty slots. Null stays null (dead heroes have no slots).
        /// </summary>
        public static T[] Enlarge<T>(T[] slots, int slotCount) where T : class
        {
            if (slots == null || slots.Length >= slotCount) return slots;
            var larger = new T[slotCount];
            Array.Copy(slots, larger, slots.Length);
            return larger;
        }

        /// <summary>
        /// How many slots a vanilla loop may visit: the slots in force, but never more than the shortest array it
        /// will index (vanilla's own count, 6, if an array is still short or missing).
        /// </summary>
        public static int LoopSlots(int slotCount, int shortestLength)
        {
            if (shortestLength < slotCount) return shortestLength < VanillaSlots ? VanillaSlots : shortestLength;
            return slotCount;
        }

        private static int SaturatingMul(int a, int b)
        {
            var product = (long)a * b;
            return product > int.MaxValue ? int.MaxValue : (int)product;
        }
    }
}
