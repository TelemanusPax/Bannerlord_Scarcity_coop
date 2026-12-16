using System;
using System.Collections.Generic;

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

        /// <summary>
        /// The first slot below <paramref name="end"/> holding a recruit the buyer may not have, or <paramref name="end"/>
        /// when there is none. Each kind of recruit is asked about once. (Tales from the Age of Men lets nobody reach past
        /// a recruit who would desert him, and looks for that recruit by his slot among the game's 6.)
        /// </summary>
        public static int FirstRefused<T>(T[] slots, int end, Func<T, bool> refused) where T : class
        {
            if (slots == null || refused == null) return end;
            List<T> welcome = null;
            for (var i = 0; i < end && i < slots.Length; i++)
            {
                var recruit = slots[i];
                if (recruit == null || (welcome != null && welcome.Contains(recruit))) continue;
                if (refused(recruit)) return i;
                (welcome ?? (welcome = new List<T>(4))).Add(recruit);
            }

            return end;
        }

        /// <summary>
        /// Orders the recruits in the first <paramref name="count"/> slots from the lowest rank to the highest, as the game
        /// does after its daily update: the empty slots stay where they are, and equals keep their order.
        /// </summary>
        public static void SortFilled<T>(T[] slots, int count, Func<T, float> rank) where T : class
        {
            if (slots == null || rank == null) return;
            var end = Math.Min(count, slots.Length);
            for (var i = 1; i < end; i++)
            {
                var recruit = slots[i];
                if (recruit == null) continue;
                var own = rank(recruit);
                var at = i;
                for (var j = i - 1; j >= 0; j--)
                {
                    if (slots[j] == null) continue;
                    if (rank(slots[j]) <= own) break;
                    slots[at] = slots[j];
                    at = j;
                }

                slots[at] = recruit;
            }
        }

        /// <summary>
        /// Hands <paramref name="count"/> recruits to the notables in turn, one each, into their lowest empty slots (the first
        /// <paramref name="slotsEach"/> of each). <paramref name="recruit"/> gives the recruit for the notable of that number,
        /// or null for none. Returns how many found a place.
        /// </summary>
        public static int Spread<T>(IReadOnlyList<T[]> notables, int slotsEach, int count, Func<int, T> recruit) where T : class
        {
            if (notables == null || recruit == null) return 0;
            var placed = 0;
            for (var slot = 0; slot < slotsEach && placed < count; slot++)
            {
                var room = false;
                for (var i = 0; i < notables.Count && placed < count; i++)
                {
                    var slots = notables[i];
                    var empty = slots == null ? -1 : Array.IndexOf(slots, null, 0, Math.Min(slotsEach, slots.Length));
                    if (empty < 0) continue;
                    room = true;
                    slots[empty] = recruit(i);
                    if (slots[empty] != null) placed++;
                }

                if (!room) break;
            }

            return placed;
        }

        /// <summary>
        /// The game's daily chance for a recruit to move up a tier: the better his notable stands, the likelier
        /// (<c>log2(power / tier) / 100</c>; 0 for a notable without standing).
        /// </summary>
        public static double UpgradeChance(double power, int tier)
        {
            if (tier <= 0 || !(power > tier)) return 0;
            return Math.Log(power / tier, 2) * 0.01;
        }

        private static int SaturatingMul(int a, int b)
        {
            var product = (long)a * b;
            return product > int.MaxValue ? int.MaxValue : (int)product;
        }
    }
}
