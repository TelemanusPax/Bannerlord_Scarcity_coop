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

        // ---- Heroes of a player's party ------------------------------------------------------------------------
        // The player and his companions (in co-op every player's party) draw their arrows, bolts and throwing weapons
        // from the party's crates too, before the troops: heroes take full loads while the stock lasts, the troops
        // share what is left. AI lords' heroes keep their own kit (they pass heroes = 0 and get the old rule).

        /// <summary>Full loads a party's crates hold: crates x troops per crate.</summary>
        public static double LoadsInStock(int supplyItems, double troopsPerItem)
        {
            if (supplyItems <= 0 || troopsPerItem <= 0 || double.IsNaN(troopsPerItem) || double.IsInfinity(troopsPerItem)) return 0;
            return supplyItems * troopsPerItem;
        }

        /// <summary>
        /// Share of a full load each hero carries: the stock's loads over the heroes who need ammunition (capped at
        /// 100 %), never below <paramref name="minimumPercent"/>. 1 when no hero needs any.
        /// </summary>
        public static double HeroFraction(int supplyItems, double troopsPerItem, int heroes, double minimumPercent)
        {
            if (heroes <= 0) return 1;
            var f = LoadsInStock(supplyItems, troopsPerItem) / heroes;
            if (f > 1) f = 1;
            var min = Clamp01(minimumPercent / 100);
            return f < min ? min : f;
        }

        /// <summary>
        /// Share each ranged troop carries once the heroes have their full loads: the loads left over the ranged troops
        /// (capped at 100 %), never below <paramref name="minimumPercent"/>. With no heroes this is
        /// <see cref="CarriedFraction"/>. 1 when there are no ranged troops.
        /// </summary>
        public static double TroopFractionAfterHeroes(int supplyItems, double troopsPerItem, int heroes, int rangedTroops, double minimumPercent)
        {
            if (rangedTroops <= 0) return 1;
            var left = LoadsInStock(supplyItems, troopsPerItem) - Math.Max(0, heroes);
            var f = left <= 0 ? 0 : left / rangedTroops;
            if (f > 1) f = 1;
            var min = Clamp01(minimumPercent / 100);
            return f < min ? min : f;
        }

        /// <summary>Crates to buy so that the heroes and the ranged troops all carry full loads.</summary>
        public static int CratesToFillUp(int heroes, int rangedTroops, double troopsPerItem, int supplyItems)
        {
            var needed = ItemsNeeded(Math.Max(0, heroes) + Math.Max(0, rangedTroops), troopsPerItem, 100);
            return Math.Max(0, needed - Math.Max(0, supplyItems));
        }

        /// <summary>
        /// Exact crate accounting (player parties): the crates' worth used up in a battle (<paramref name="netItems"/>,
        /// see <see cref="NetItemsConsumed"/>) is added to what the party already owed, a fraction of a crate. Whole
        /// crates are removed, at most the stock; the fraction is carried to the next battle in
        /// <paramref name="owedAfter"/> (0 &lt;= owedAfter &lt; 1). Whole crates the stock cannot cover are forgiven.
        /// </summary>
        public static int CratesToRemoveWithDebt(int supplyItems, double owed, double netItems, out double owedAfter)
        {
            var total = (double.IsNaN(owed) || owed < 0 ? 0 : owed) + (double.IsNaN(netItems) || netItems < 0 ? 0 : netItems);
            if (double.IsInfinity(total) || total >= int.MaxValue) total = int.MaxValue;
            var whole = Math.Floor(total + 1e-9);
            owedAfter = total - whole;
            if (!(owedAfter > 1e-9) || owedAfter >= 1) owedAfter = 0;
            var remove = (int)whole;
            if (remove > supplyItems) remove = supplyItems;
            return remove < 0 ? 0 : remove;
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
