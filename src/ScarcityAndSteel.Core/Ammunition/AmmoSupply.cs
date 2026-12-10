using System;

namespace ScarcityAndSteel.Core.Ammunition
{
    /// <summary>
    /// Arrow logistics (spec section 3). A party's ammunition is a stock of "Ammunition Supplies" in its inventory.
    /// One supply fills the quivers of <c>soldiersPerSupply</c> soldiers (ammo.soldiers_per_supply, 1 by default: one
    /// supply is one soldier's or hero's full load, priced at ammo.supply_price, 1 denar). The party's supply
    /// percentage is the share of its ranged troops its supplies cover (capped at 100 %); every ranged agent of the
    /// party enters battle with that share of its normal ammunition.
    ///
    /// Units: a "load" is one soldier's full normal ammunition; one supply = soldiersPerSupply loads.
    /// All functions are pure and deterministic.
    /// </summary>
    public static class AmmoSupply
    {
        /// <summary>Share (0..1) of a full load each ranged troop carries. 1 when the party has no ranged troops.</summary>
        public static double SupplyFraction(int supplies, int rangedTroops, double soldiersPerSupply)
        {
            if (rangedTroops <= 0) return 1;
            if (supplies <= 0 || soldiersPerSupply <= 0 || double.IsNaN(soldiersPerSupply)) return 0;
            var f = supplies * soldiersPerSupply / rangedTroops;
            return f >= 1 ? 1 : f;
        }

        /// <summary>
        /// Share each ranged troop actually carries: the supply fraction, but never below <paramref name="minimumPercent"/>.
        /// </summary>
        public static double CarriedFraction(int supplies, int rangedTroops, double soldiersPerSupply, double minimumPercent)
        {
            var f = SupplyFraction(supplies, rangedTroops, soldiersPerSupply);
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

        /// <summary>Supplies needed so that <paramref name="targetPercent"/> of the ranged troops are fully supplied.</summary>
        public static int SuppliesNeeded(int rangedTroops, double soldiersPerSupply, double targetPercent)
        {
            if (rangedTroops <= 0 || soldiersPerSupply <= 0 || targetPercent <= 0 || double.IsNaN(targetPercent)) return 0;
            var needed = rangedTroops * (targetPercent / 100) / soldiersPerSupply;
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

        /// <summary>Supplies' worth of ammunition fired: loads / loads per supply.</summary>
        public static double SuppliesSpent(double loadsSpent, double soldiersPerSupply)
        {
            if (loadsSpent <= 0 || soldiersPerSupply <= 0 || double.IsNaN(loadsSpent)) return 0;
            return loadsSpent / soldiersPerSupply;
        }

        /// <summary>
        /// Supplies actually lost. After a won battle the winners pick up <paramref name="winRecoveryPercent"/> of what
        /// they fired; after any other end (a lost battle, a retreat, fleeing, surrendering, capture, or leaving a battle
        /// that goes on) nothing is recovered.
        /// </summary>
        public static double NetSuppliesConsumed(double suppliesSpent, bool won, double winRecoveryPercent)
        {
            if (suppliesSpent <= 0 || double.IsNaN(suppliesSpent)) return 0;
            if (!won) return suppliesSpent;
            return suppliesSpent * (1 - Clamp01(winRecoveryPercent / 100));
        }

        /// <summary>
        /// Whole supplies to remove after a battle (AI lords): <see cref="NetSuppliesConsumed"/> rounded by
        /// <see cref="RoundStochastic"/> (so small battles still cost something on average) and capped at the stock.
        /// </summary>
        public static int SuppliesToRemove(int supplies, double suppliesSpent, bool won, double winRecoveryPercent, uint hash)
        {
            if (supplies <= 0) return 0;
            var n = RoundStochastic(NetSuppliesConsumed(suppliesSpent, won, winRecoveryPercent), hash);
            return n > supplies ? supplies : n;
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
        // from the party's supplies too, before the troops: heroes take full loads while the stock lasts, the troops
        // share what is left. AI lords' heroes keep their own kit (they pass heroes = 0 and get the old rule).

        /// <summary>Full loads a party's supplies hold: supplies x soldiers per supply.</summary>
        public static double LoadsInStock(int supplies, double soldiersPerSupply)
        {
            if (supplies <= 0 || soldiersPerSupply <= 0 || double.IsNaN(soldiersPerSupply) || double.IsInfinity(soldiersPerSupply)) return 0;
            return supplies * soldiersPerSupply;
        }

        /// <summary>
        /// Full loads still in the stock once <paramref name="loadsAlreadySpent"/> of it were shot in the same battle
        /// (an earlier mission of a battle that is not over, still to be deducted when it ends). Never negative.
        /// </summary>
        public static double LoadsLeft(int supplies, double soldiersPerSupply, double loadsAlreadySpent)
        {
            var spent = double.IsNaN(loadsAlreadySpent) || loadsAlreadySpent < 0 ? 0 : loadsAlreadySpent;
            var left = LoadsInStock(supplies, soldiersPerSupply) - spent;
            return left > 0 ? left : 0;
        }

        /// <summary>
        /// <see cref="LoadsLeft(int,double,double)"/> once the fraction of a supply a player's party has already used and
        /// still owes (<see cref="AmmoDebts"/>) is taken off as well: the document's archer whose one supply is "down to
        /// 50% usage" after a battle goes into the next one with half a quiver (DECISIONS AT26).
        /// </summary>
        public static double LoadsLeft(int supplies, double soldiersPerSupply, double loadsAlreadySpent, double owedSupplies)
        {
            var spent = double.IsNaN(loadsAlreadySpent) || loadsAlreadySpent < 0 ? 0 : loadsAlreadySpent;
            var owed = double.IsNaN(owedSupplies) || owedSupplies < 0 ? 0 : owedSupplies;
            var perSupply = soldiersPerSupply > 0 && !double.IsInfinity(soldiersPerSupply) ? soldiersPerSupply : 0;
            return LoadsLeft(supplies, soldiersPerSupply, spent + owed * perSupply);
        }

        /// <summary>Full loads in one crate of a save from before 1.2.0 (ammo.troops_per_supply's default then).</summary>
        public const double OldLoadsPerCrate = 5;

        /// <summary>
        /// Supplies holding as many full loads as <paramref name="crates"/> crates of a save from before 1.2.0, which
        /// held <paramref name="oldLoadsPerCrate"/> loads each (that save's ammo.troops_per_supply; anything outside
        /// 1 to 1000 counts as <see cref="OldLoadsPerCrate"/>), one supply now holding <paramref name="soldiersPerSupply"/>
        /// loads. Rounded to the nearest whole supply; a crate never becomes nothing (DECISIONS AT28).
        /// </summary>
        public static int SuppliesFromOldCrates(int crates, double oldLoadsPerCrate, double soldiersPerSupply)
        {
            if (crates <= 0) return 0;
            var supplies = Math.Round(crates * OldCrateRatio(oldLoadsPerCrate, soldiersPerSupply), MidpointRounding.AwayFromZero);
            if (supplies < 1) supplies = 1;
            return supplies >= int.MaxValue / 4 ? int.MaxValue / 4 : (int)supplies;
        }

        /// <summary>An old save's carried-over fraction of a crate, in today's supplies (<see cref="SuppliesFromOldCrates"/>).</summary>
        public static double OwedFromOldCrates(double owedCrates, double oldLoadsPerCrate, double soldiersPerSupply)
        {
            if (double.IsNaN(owedCrates) || owedCrates <= 0 || double.IsInfinity(owedCrates)) return 0;
            return owedCrates * OldCrateRatio(oldLoadsPerCrate, soldiersPerSupply);
        }

        private static double OldCrateRatio(double oldLoadsPerCrate, double soldiersPerSupply)
        {
            var oldPer = oldLoadsPerCrate >= 1 && oldLoadsPerCrate <= 1000 ? oldLoadsPerCrate : OldLoadsPerCrate;
            var newPer = soldiersPerSupply > 0 && !double.IsInfinity(soldiersPerSupply) ? soldiersPerSupply : 1;
            return oldPer / newPer;
        }

        /// <summary>
        /// Share of a full load each hero carries: the stock's loads over the heroes who need ammunition (capped at
        /// 100 %), never below <paramref name="minimumPercent"/>. 1 when no hero needs any.
        /// </summary>
        public static double HeroFraction(int supplies, double soldiersPerSupply, int heroes, double minimumPercent)
        {
            return HeroFractionOfLoads(LoadsInStock(supplies, soldiersPerSupply), heroes, minimumPercent);
        }

        /// <summary><see cref="HeroFraction"/> for a number of full loads (e.g. <see cref="LoadsLeft"/>).</summary>
        public static double HeroFractionOfLoads(double loads, int heroes, double minimumPercent)
        {
            if (heroes <= 0) return 1;
            var f = loads > 0 ? loads / heroes : 0;
            if (f > 1) f = 1;
            var min = Clamp01(minimumPercent / 100);
            return f < min ? min : f;
        }

        /// <summary>
        /// Share each ranged troop carries once the heroes have their full loads: the loads left over the ranged troops
        /// (capped at 100 %), never below <paramref name="minimumPercent"/>. With no heroes this is
        /// <see cref="CarriedFraction"/>. 1 when there are no ranged troops.
        /// </summary>
        public static double TroopFractionAfterHeroes(int supplies, double soldiersPerSupply, int heroes, int rangedTroops, double minimumPercent)
        {
            return TroopFractionOfLoads(LoadsInStock(supplies, soldiersPerSupply), heroes, rangedTroops, minimumPercent);
        }

        /// <summary><see cref="TroopFractionAfterHeroes"/> for a number of full loads (e.g. <see cref="LoadsLeft"/>).</summary>
        public static double TroopFractionOfLoads(double loads, int heroes, int rangedTroops, double minimumPercent)
        {
            if (rangedTroops <= 0) return 1;
            var left = (loads > 0 ? loads : 0) - Math.Max(0, heroes);
            var f = left <= 0 ? 0 : left / rangedTroops;
            if (f > 1) f = 1;
            var min = Clamp01(minimumPercent / 100);
            return f < min ? min : f;
        }

        /// <summary>Supplies to buy so that the heroes and the ranged troops all carry full loads.</summary>
        public static int SuppliesToFillUp(int heroes, int rangedTroops, double soldiersPerSupply, int supplies)
        {
            var needed = SuppliesNeeded(Math.Max(0, heroes) + Math.Max(0, rangedTroops), soldiersPerSupply, 100);
            return Math.Max(0, needed - Math.Max(0, supplies));
        }

        /// <summary>
        /// Exact accounting (player parties): the supplies' worth used up in a battle (<paramref name="netSupplies"/>,
        /// see <see cref="NetSuppliesConsumed"/>) is added to what the party already owed, a fraction of a supply. Whole
        /// supplies are removed, at most the stock; the fraction is carried to the next battle in
        /// <paramref name="owedAfter"/> (0 &lt;= owedAfter &lt; 1). Whole supplies the stock cannot cover are forgiven.
        /// </summary>
        public static int SuppliesToRemoveWithDebt(int supplies, double owed, double netSupplies, out double owedAfter)
        {
            var total = (double.IsNaN(owed) || owed < 0 ? 0 : owed) + (double.IsNaN(netSupplies) || netSupplies < 0 ? 0 : netSupplies);
            if (double.IsInfinity(total) || total >= int.MaxValue) total = int.MaxValue;
            var whole = Math.Floor(total + 1e-9);
            owedAfter = total - whole;
            if (!(owedAfter > 1e-9) || owedAfter >= 1) owedAfter = 0;
            var remove = (int)whole;
            if (remove > supplies) remove = supplies;
            return remove < 0 ? 0 : remove;
        }

        /// <summary>Supplies a town adds today: up to <paramref name="perDay"/>, never above <paramref name="targetStock"/>.</summary>
        public static int TownRestock(int currentStock, int targetStock, int perDay)
        {
            if (perDay <= 0 || currentStock >= targetStock) return 0;
            var missing = targetStock - Math.Max(0, currentStock);
            return missing < perDay ? missing : perDay;
        }

        /// <summary>
        /// Supplies an AI party buys: enough to reach <paramref name="target"/>, limited by the market's stock and by the
        /// gold it can spend while keeping <paramref name="keepGold"/>.
        /// </summary>
        public static int SuppliesToBuy(int have, int target, int available, int gold, int unitPrice, int keepGold)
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

        // ---- "Restock ammunition" in a town ----------------------------------------------------------------------

        /// <summary>
        /// What the Restock ammunition option charges: supplies x the exact price of one supply (ammo.supply_price),
        /// not the market's price. 0 for nothing; capped at int.MaxValue.
        /// </summary>
        public static int RestockCost(int supplies, int pricePerSupply)
        {
            if (supplies <= 0 || pricePerSupply <= 0) return 0;
            var cost = (long)supplies * pricePerSupply;
            return cost >= int.MaxValue ? int.MaxValue : (int)cost;
        }

        /// <summary>
        /// Supplies the Restock option buys: what was asked, but never more than the party needs, the market holds, or
        /// the gold pays for at <paramref name="pricePerSupply"/> each (fewer if the market has fewer).
        /// </summary>
        public static int RestockCount(int asked, int needed, int marketStock, int gold, int pricePerSupply)
        {
            var count = Math.Min(asked, Math.Min(needed, marketStock));
            if (count <= 0) return 0;
            if (pricePerSupply > 0) count = Math.Min(count, Math.Max(0, gold) / pricePerSupply);
            return count > 0 ? count : 0;
        }

        private static double Clamp01(double v)
        {
            if (double.IsNaN(v) || v <= 0) return 0;
            return v >= 1 ? 1 : v;
        }
    }
}
