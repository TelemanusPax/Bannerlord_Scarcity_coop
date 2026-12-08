using System;

namespace ScarcityAndSteel.Core.Ammunition
{
    /// <summary>
    /// Arrow logistics (spec section 3). A party's ammunition supply is a stock of "Ammunition Supplies" crates in its
    /// inventory. One crate gives <c>troopsPerItem</c> ranged troops a full load; the party's supply percentage is the
    /// share of its ranged troops that its crates cover (capped at 100 %). Every ranged agent of the party enters
    /// battle with that share of its normal ammunition.
    ///
    /// Units: a "load" is one troop's full normal ammunition; one crate = troopsPerItem loads.
    /// All functions are pure and deterministic.
    /// </summary>
    public static class AmmoSupply
    {
        /// <summary>Share (0..1) of a full load each ranged troop carries. 1 when the party has no ranged troops.</summary>
        public static double SupplyFraction(int supplyItems, int rangedTroops, double troopsPerItem)
        {
            if (rangedTroops <= 0) return 1;
            if (supplyItems <= 0 || troopsPerItem <= 0 || double.IsNaN(troopsPerItem)) return 0;
            var f = supplyItems * troopsPerItem / rangedTroops;
            return f >= 1 ? 1 : f;
        }

        /// <summary>
        /// Share each ranged troop actually carries: the supply fraction, but never below <paramref name="minimumPercent"/>.
        /// </summary>
        public static double CarriedFraction(int supplyItems, int rangedTroops, double troopsPerItem, double minimumPercent)
        {
            var f = SupplyFraction(supplyItems, rangedTroops, troopsPerItem);
            var min = Clamp01(minimumPercent / 100);
            return f < min ? min : f;
        }

        /// <summary>
        /// Ammunition in one slot after scaling a full slot by <paramref name="fraction"/>: rounded half away from zero,
        /// never more than the full amount, never negative.
        /// </summary>
        public static int ScaleAmmo(int fullAmount, double fraction)
        {
            if (fullAmount <= 0) return 0;
            if (double.IsNaN(fraction) || fraction <= 0) return 0;
            if (fraction >= 1) return fullAmount;
            var v = (int)Math.Round(fullAmount * fraction, MidpointRounding.AwayFromZero);
            if (v < 0) return 0;
            return v > fullAmount ? fullAmount : v;
        }

        /// <summary>Crates needed so that <paramref name="targetPercent"/> of the ranged troops are fully supplied.</summary>
        public static int ItemsNeeded(int rangedTroops, double troopsPerItem, double targetPercent)
        {
            if (rangedTroops <= 0 || troopsPerItem <= 0 || targetPercent <= 0 || double.IsNaN(targetPercent)) return 0;
            var needed = rangedTroops * (targetPercent / 100) / troopsPerItem;
            return (int)Math.Ceiling(needed - 1e-9);
        }

        /// <summary>Estimated loads fired in a battle nobody measured: troops that fought x share carried x share used.</summary>
        public static double EstimateLoadsSpent(int rangedTroopsFought, double carriedFraction, double usedPercent)
        {
            if (rangedTroopsFought <= 0) return 0;
            return rangedTroopsFought * Clamp01(carriedFraction) * Clamp01(usedPercent / 100);
        }

        /// <summary>
        /// Measured loads one agent fired: (ammunition it entered battle with - ammunition left) / its full load.
        /// Picked-up ammunition can make "left" larger than "carried"; that counts as nothing fired.
        /// </summary>
        public static double LoadsSpentByAgent(int carriedAtStart, int remaining, int fullLoad)
        {
            if (fullLoad <= 0 || carriedAtStart <= remaining) return 0;
            var fired = carriedAtStart - Math.Max(0, remaining);
            return (double)Math.Min(fired, fullLoad) / fullLoad;
        }

        /// <summary>Crates' worth of ammunition fired: loads / loads per crate.</summary>
        public static double ItemsSpent(double loadsSpent, double troopsPerItem)
        {
            if (loadsSpent <= 0 || troopsPerItem <= 0 || double.IsNaN(loadsSpent)) return 0;
            return loadsSpent / troopsPerItem;
        }

        /// <summary>
        /// Crates actually lost. After a won battle the winners pick up <paramref name="winRecoveryPercent"/> of what they
        /// fired; after a lost battle or a retreat nothing is recovered.
        /// </summary>
        public static double NetItemsConsumed(double itemsSpent, bool won, double winRecoveryPercent)
        {
            if (itemsSpent <= 0 || double.IsNaN(itemsSpent)) return 0;
            if (!won) return itemsSpent;
            return itemsSpent * (1 - Clamp01(winRecoveryPercent / 100));
        }

        /// <summary>
        /// Whole crates to remove after a battle: <see cref="NetItemsConsumed"/> rounded by
        /// <see cref="RoundStochastic"/> (so small battles still cost something on average) and capped at the stock.
        /// </summary>
        public static int ItemsToRemove(int supplyItems, double itemsSpent, bool won, double winRecoveryPercent, uint hash)
        {
            if (supplyItems <= 0) return 0;
            var n = RoundStochastic(NetItemsConsumed(itemsSpent, won, winRecoveryPercent), hash);
            return n > supplyItems ? supplyItems : n;
        }

        /// <summary>
        /// Deterministic "random" rounding: floor(value) plus one with probability frac(value), where the dice roll is
        /// derived from a stable hash (e.g. ArmyTemplates.StableHash(partyId + day)). Same inputs, same result.
        /// </summary>
        public static int RoundStochastic(double value, uint hash)
        {
            if (double.IsNaN(value) || value <= 0) return 0;
            if (value >= int.MaxValue) return int.MaxValue;
            var whole = Math.Floor(value);
            var frac = value - whole;
            var roll = (hash % 10000u) / 10000.0;
            return (int)whole + (frac > roll ? 1 : 0);
        }

        /// <summary>Crates a town adds today: up to <paramref name="perDay"/>, never above <paramref name="targetStock"/>.</summary>
        public static int TownRestock(int currentStock, int targetStock, int perDay)
        {
            if (perDay <= 0 || currentStock >= targetStock) return 0;
            var missing = targetStock - Math.Max(0, currentStock);
            return missing < perDay ? missing : perDay;
        }

        /// <summary>
        /// Crates an AI party buys: enough to reach <paramref name="target"/>, limited by the market's stock and by the
        /// gold it can spend while keeping <paramref name="keepGold"/>.
        /// </summary>
        public static int ItemsToBuy(int have, int target, int available, int gold, int unitPrice, int keepGold)
        {
            if (target <= have || available <= 0) return 0;
            var want = target - have;
            if (want > available) want = available;
            if (unitPrice <= 0) return want;
            var spendable = gold - Math.Max(0, keepGold);
            if (spendable <= 0) return 0;
            var affordable = spendable / unitPrice;
            return want < affordable ? want : affordable;
        }

        private static double Clamp01(double v)
        {
            if (double.IsNaN(v) || v <= 0) return 0;
            return v >= 1 ? 1 : v;
        }
    }
}
