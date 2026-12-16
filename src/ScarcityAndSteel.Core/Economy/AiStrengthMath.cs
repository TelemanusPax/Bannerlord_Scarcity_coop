using System;

namespace ScarcityAndSteel.Core.Economy
{
    /// <summary>
    /// How AI lords judge their own strength once party limits are much larger than vanilla (spec 8 party size).
    ///
    /// The game's campaign AI reads MobileParty.PartySizeRatio (members / limit) to decide whether a lord is strong
    /// enough to found or join an army (ratio above ArmyManagementCalculationModel.AIMobilePartySizeRatioToCallToArmy),
    /// to engage, to keep patrolling or to go home and refill. With a limit of 1,391 or 3,250, a lord with a normal
    /// 150-troop party reads as 5–10% full, so armies never form and lords keep running home. The mod keeps the large
    /// limit as a hard cap (lords still recruit, take prisoners and buy mercenaries up to it) but lets AI lords judge
    /// "how full am I" against the limit the game would have given them: members / (limit − extra), where extra is
    /// what the mod's clan-tier curve adds over vanilla.
    ///
    /// The same judgement applies to garrisons. The actual transfer (GarrisonTroopsCampaignBehavior, v1.5.7) splits a
    /// lord's and its garrison's troops in proportion to their ideal sizes, and the lord's ideal is capped at the
    /// vanilla limit by a separate patch. The AI's wish to visit its own fief for troops reads
    /// DefaultSettlementGarrisonModel.FindNumberOfTroopsToTakeFromGarrison: take ≈ (min(11, r^1.5) − 1) × (garrison
    /// strength / ideal)^1.5 × (2 for a clan leader, else 1), with r = limit / members. Against a 1,391 limit even a
    /// full lord party rates every visit as worth ten or twenty troops; scaling the take by need(vanilla limit) /
    /// need(limit) restores the vanilla rating: full lords don't go looking, beaten lords do.
    /// </summary>
    public static class AiStrengthMath
    {
        /// <summary>A vanilla limit below this is treated as a bad reading (for example a stale cached limit).</summary>
        public const int MinVanillaLimit = 10;

        /// <summary>
        /// The limit vanilla would have given the party: <paramref name="limit"/> minus the mod's extra clan-tier
        /// effect. False when there is no extra or the result is not plausible, in which case callers keep the
        /// game's own value.
        /// </summary>
        public static bool TryVanillaLimit(int limit, int extraOverVanilla, out int vanillaLimit)
        {
            vanillaLimit = limit;
            if (extraOverVanilla <= 0 || limit <= 0) return false;
            var candidate = limit - extraOverVanilla;
            if (candidate < MinVanillaLimit || candidate >= limit) return false;
            vanillaLimit = candidate;
            return true;
        }

        /// <summary>
        /// The same where the world below has rules of its own (Tales from the Age of Men): <paramref name="withoutMod"/> is
        /// the limit that world gives the party with this mod's clan tiers left out, and <paramref name="extraPlaces"/> the
        /// places its heavy troops take beyond one each (an elf counts as 2 to 4 men, a mûmak as 20), which that world takes
        /// off the limit. A party that would fit is read exactly as that world reads it. A larger one, which only this mod's
        /// limit allows, gets the number of men of its own make-up that would fit: three times too many is three times full,
        /// instead of a limit below zero.
        /// </summary>
        public static int LimitByPlaces(int withoutMod, int extraPlaces, int members)
        {
            if (withoutMod <= 0) return 0;
            if (extraPlaces <= 0 || members <= 0) return withoutMod;
            var free = withoutMod - extraPlaces;
            if (free >= members) return free;
            return Math.Max(1, (int)Math.Round((double)withoutMod * members / (members + (double)extraPlaces)));
        }

        /// <summary>Members divided by the vanilla limit: how full an AI lord "feels".</summary>
        public static float JudgedRatio(int members, int vanillaLimit)
            => vanillaLimit <= 0 ? 0f : Math.Max(0, members) / (float)vanillaLimit;

        /// <summary>The limit-dependent factor of the vanilla garrison take: min(11, r^1.5) − 1, r = limit / members.</summary>
        public static double GarrisonNeed(int limit, int members)
        {
            if (members <= 0) return 10.0;
            var r = (double)limit / members;
            return Math.Min(11.0, r * Math.Sqrt(r)) - 1.0;
        }

        /// <summary>
        /// Factor to apply to the game's garrison take so it follows the vanilla limit instead of the large one:
        /// need(vanilla) / need(limit), clamped to [0, 1]. 1 when the party is empty or the vanilla take would not
        /// differ.
        /// </summary>
        public static double GarrisonTakeScale(int limit, int vanillaLimit, int members)
        {
            if (members <= 0 || vanillaLimit >= limit) return 1.0;
            var big = GarrisonNeed(limit, members);
            if (big <= 0) return 1.0;
            var small = GarrisonNeed(vanillaLimit, members);
            if (small <= 0) return 0.0;
            var scale = small / big;
            return scale >= 1.0 ? 1.0 : scale;
        }
    }
}
