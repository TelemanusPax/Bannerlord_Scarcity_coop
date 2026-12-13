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
    ///
    /// Since 1.6.0 (DECISIONS RE43) the chance comes from a rarity: at rarity r a tavern has a group on 1/r of the days
    /// (vanilla: every day). With a roll in every town on even days and in towns without a group on odd days, a chance
    /// c leaves a group after an even day with probability c and after an odd day with c + (1 - c)c, so the share of
    /// days with a group is c(3 - c)/2; <see cref="ChanceForRarity"/> solves that for c.
    /// </summary>
    public static class MercenarySupply
    {
        /// <summary>Highest rarity the settings allow.</summary>
        public const double MaxRarity = 50;

        /// <summary>
        /// Share of days a tavern has a mercenary group when each roll finds one with <paramref name="chance"/>
        /// (ignoring hires): c(3 - c)/2, 1 at chance 1.
        /// </summary>
        public static double PresenceShare(double chance)
        {
            if (double.IsNaN(chance) || chance <= 0) return 0;
            if (chance >= 1) return 1;
            return chance * (3 - chance) / 2;
        }

        /// <summary>
        /// Chance a roll finds a fresh group so that a tavern has one on 1/<paramref name="rarity"/> of the days:
        /// the root of c(3 - c)/2 = 1/r in [0, 1], c = (3 - sqrt(9 - 8/r))/2. Rarity 1 or less (or invalid) is vanilla, 1.
        /// </summary>
        public static double ChanceForRarity(double rarity)
        {
            if (double.IsNaN(rarity) || double.IsInfinity(rarity) || rarity <= 1) return 1;
            var share = 1 / Math.Min(rarity, MaxRarity);
            var chance = (3 - Math.Sqrt(9 - 8 * share)) / 2;
            return chance < 0 ? 0 : chance > 1 ? 1 : chance;
        }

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
