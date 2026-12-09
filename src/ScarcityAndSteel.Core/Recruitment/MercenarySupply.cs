using System;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// Tavern mercenary supply (spec 1, DECISIONS F3; since playtest Imp #3 the defaults are vanilla's and the mod's
    /// lever is the price instead).
    ///
    /// Vanilla (RecruitmentCampaignBehavior, v1.5.7 IL): every town always holds one mercenary group. Each day a town
    /// whose group is gone, and every town on even days, rolls a fresh group whose size is
    /// <c>FindNumberOfMercenariesWillBeAdded(troop, false)</c> (about 12–30 for tier-1 troops); otherwise the existing
    /// group grows by <c>FindNumberOfMercenariesWillBeAdded(troop, true)</c> (1–3 a day). TavernMercenaryTroopsModel's
    /// RegularMercenariesSpawnChance only picks between the regular-mercenary and caravan-guard troop lines, so it is
    /// not the lever for rarity.
    ///
    /// The mod adjusts that count: a fresh group only appears with probability <c>chanceMult</c> (else the town has
    /// none until the next roll), and every count (fresh group or daily growth) is multiplied by <c>countMult</c> with
    /// randomised rounding.
    /// </summary>
    public static class MercenarySupply
    {
        /// <summary>True when the settings leave the supply exactly vanilla (the patch then draws no random numbers).</summary>
        public static bool IsVanilla(double chanceMult, double countMult)
            => chanceMult >= 1.0 && Math.Abs(countMult - 1.0) < 1e-9;

        /// <param name="vanillaCount">What vanilla would add.</param>
        /// <param name="dailyGrowth">True for the daily growth of an existing group, false for a fresh group.</param>
        /// <param name="chanceMult">Probability that a fresh group appears at all (1 = vanilla).</param>
        /// <param name="countMult">Multiplier on the number of mercenaries.</param>
        /// <param name="appearRoll">Uniform 0..1 roll for the appearance check.</param>
        /// <param name="roundRoll">Uniform 0..1 roll for randomised rounding.</param>
        public static int AdjustCount(int vanillaCount, bool dailyGrowth, double chanceMult, double countMult,
            double appearRoll, double roundRoll)
        {
            if (vanillaCount <= 0) return vanillaCount;
            if (!dailyGrowth && !(appearRoll < chanceMult)) return 0;
            return RoundRandomized(vanillaCount * Math.Max(0, countMult), roundRoll);
        }

        /// <summary>Floor plus one with probability equal to the fraction (the expected value is preserved).</summary>
        public static int RoundRandomized(double value, double roll)
        {
            if (!(value > 0)) return 0;
            if (value >= int.MaxValue) return int.MaxValue;
            var floor = Math.Floor(value);
            var fraction = value - floor;
            return (int)floor + (roll < fraction ? 1 : 0);
        }
    }
}
