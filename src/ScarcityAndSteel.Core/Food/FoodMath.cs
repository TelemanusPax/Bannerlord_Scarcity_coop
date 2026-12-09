using System;

namespace ScarcityAndSteel.Core.Food
{
    /// <summary>How much food a village's work yields: farming villages (main product food or livestock) in full.</summary>
    public enum VillageFoodKind
    {
        Farming,
        Other,
    }

    /// <summary>How many animals a village raises for its town's herd.</summary>
    public enum HerdKind
    {
        None,

        /// <summary>Some animals besides the main product (wheat farms).</summary>
        Minor,

        /// <summary>Herding is the main product (cattle, sheep and swine farms).</summary>
        Major,
    }

    /// <summary>The food formulas. Pure: numbers in, numbers out.</summary>
    public static class FoodMath
    {
        /// <summary>
        /// Share of its hearths a village keeps after a complete raid in v1.5.7 (each raid tick takes half the tick's
        /// damage share of the hearth; a full raid leaves about 0.607). Used only to estimate the people lost when the
        /// raid's start wasn't seen (the mod was added during a raid).
        /// </summary>
        public const double FullRaidHearthKept = 0.607;

        public static double Clamp01(double value) => value < 0 || double.IsNaN(value) ? 0 : value > 1 ? 1 : value;

        /// <summary>Food a day a working village sends its town or castle, before raid damage.</summary>
        public static double VillageFood(double hearth, VillageFoodKind kind, FoodRules r)
        {
            var food = Math.Max(0, r.VillageBase) + Math.Max(0, r.VillagePerHearth) * Math.Max(0, hearth);
            return kind == VillageFoodKind.Farming ? food : food * Clamp01(r.VillageOtherFactor);
        }

        /// <summary>
        /// Share of its normal food a looted village yields <paramref name="daysSinceLoot"/> days after the looting:
        /// 1 - penalty right after, rising linearly to 1 at the recovery time. NaN (never looted) = 1.
        /// </summary>
        public static double RaidFactor(double daysSinceLoot, FoodRules r)
        {
            if (double.IsNaN(daysSinceLoot) || r.RaidRecoveryDays <= 0) return 1;
            if (daysSinceLoot < 0) daysSinceLoot = 0;
            if (daysSinceLoot >= r.RaidRecoveryDays) return 1;
            return 1 - Clamp01(r.RaidPenalty) * (1 - daysSinceLoot / r.RaidRecoveryDays);
        }

        /// <summary>Days until a looted village produces fully again (0 when recovered or never looted).</summary>
        public static double RaidDaysLeft(double daysSinceLoot, FoodRules r)
        {
            if (double.IsNaN(daysSinceLoot) || r.RaidRecoveryDays <= 0) return 0;
            return Math.Max(0, r.RaidRecoveryDays - Math.Max(0, daysSinceLoot));
        }

        /// <summary>
        /// The multiplier for market food: <see cref="FoodRules.MarketMult"/>, lowered when needed so the villages'
        /// peacetime food (<paramref name="villagePotential"/>) is at least <see cref="FoodRules.VillageMinShare"/> of
        /// villages + lands (already scaled) + market. 0 when lands alone use up the allowance.
        /// </summary>
        public static double MarketFactor(double villagePotential, double lands, double market, FoodRules r)
        {
            var mult = Math.Max(0, r.MarketMult);
            if (market <= 0 || mult <= 0) return mult;
            var share = Clamp01(r.VillageMinShare);
            if (share <= 0) return mult;
            if (share >= 1) return 0;
            var allowed = Math.Max(0, villagePotential) * (1 - share) / share - Math.Max(0, lands);
            if (market * mult <= allowed) return mult;
            return Math.Max(0, allowed) / market;
        }

        // ------------------------------------------------------------------ hoarding

        /// <summary>Share of the stocks hoarded a day at this approval: the most at 0, nothing from the threshold.</summary>
        public static double HoardRate(double approval, FoodRules r)
        {
            if (r.HoardStartApproval <= 0 || approval >= r.HoardStartApproval) return 0;
            var depth = (r.HoardStartApproval - Math.Max(0, approval)) / r.HoardStartApproval;
            return Clamp01(r.HoardMaxRate) * Clamp01(depth);
        }

        /// <summary>Food hoarded today out of <paramref name="stocks"/>.</summary>
        public static double Hoarded(double stocks, double approval, FoodRules r) => Math.Max(0, stocks) * HoardRate(approval, r);

        /// <summary>Hoarded food coming back today.</summary>
        public static double HoardReturn(double hoard, double approval, FoodRules r)
            => hoard > 0 && approval >= r.HoardReturnApproval ? hoard * Clamp01(r.HoardReturnRate) : 0;

        /// <summary>Food a requisition brings back now: the seized share of the hoard, as much as fits in the stores.</summary>
        public static double RequisitionAmount(double hoard, double stocks, double limit, FoodRules r)
            => Math.Max(0, Math.Min(Math.Max(0, hoard) * Clamp01(r.RequisitionShare), limit - stocks));

        /// <summary>Days until the town can be requisitioned again (0 = now; never requisitioned = 0).</summary>
        public static int CooldownLeft(long lastDay, long today, FoodRules r)
        {
            if (lastDay < 0 || r.RequisitionCooldownDays <= 0) return 0;
            var left = lastDay + r.RequisitionCooldownDays - today;
            return left <= 0 ? 0 : left > int.MaxValue ? int.MaxValue : (int)left;
        }

        // ------------------------------------------------------------------ refugees

        /// <summary>
        /// Hearths a looting cost the village: the hearths at the raid's start minus now; when the start wasn't seen
        /// (<paramref name="startHearth"/> &lt; 0), estimated from a complete raid.
        /// </summary>
        public static double LostHearth(double startHearth, double currentHearth)
        {
            currentHearth = Math.Max(0, currentHearth);
            if (startHearth < 0 || double.IsNaN(startHearth)) return currentHearth * (1 / FullRaidHearthKept - 1);
            return Math.Max(0, startHearth - currentHearth);
        }

        /// <summary>People who flee to a town after the village lost <paramref name="lostHearth"/> hearths.</summary>
        public static double FleeingPeople(double lostHearth, FoodRules r)
            => Math.Max(0, lostHearth) * Clamp01(r.RefugeeShare) * Math.Max(0, r.PeoplePerHearth);

        public static double RefugeeFood(double people, FoodRules r) => Math.Max(0, people) * Math.Max(0, r.RefugeeFoodPer100) / 100;

        public static double RefugeeCap(double prosperity, FoodRules r) => Math.Max(0, prosperity) * Math.Max(0, r.RefugeeCapPerProsperity);

        /// <summary>
        /// Prosperity one refugee adds when joining the town: as much as eats the food they ate as a refugee
        /// (<paramref name="prosperityPerFood"/> is the game's "prosperity to eat one food", 40).
        /// </summary>
        public static double ProsperityPerSettler(double prosperityPerFood, FoodRules r)
            => Math.Max(0, r.RefugeeFoodPer100) / 100 * Math.Max(0, prosperityPerFood);

        /// <summary>Hearths one refugee going home adds to the village.</summary>
        public static double HearthPerReturner(FoodRules r) => r.PeoplePerHearth > 0 ? 1 / r.PeoplePerHearth : 0;

        // ------------------------------------------------------------------ livestock

        public static double HerdCap(double prosperity, FoodRules r) => Math.Max(0, prosperity) * Math.Max(0, r.HerdCapPerProsperity);

        /// <summary>Animals a working village sends a day (scaled by raid damage).</summary>
        public static double HerdFill(double hearth, HerdKind kind, double raidFactor, FoodRules r)
        {
            if (kind == HerdKind.None) return 0;
            var factor = kind == HerdKind.Major ? 1 : Clamp01(r.HerdMinorFactor);
            return Math.Max(0, hearth) * Math.Max(0, r.HerdFillPerHearth) * factor * Clamp01(raidFactor);
        }

        public static double Fodder(double herd, FoodRules r) => Math.Max(0, herd) * Math.Max(0, r.FodderPerHead);

        /// <summary>
        /// Animals slaughtered for <paramref name="fraction"/> of the herd: as many as asked, but only as much meat as
        /// fits in the stores.
        /// </summary>
        public static double SlaughterHeads(double herd, double fraction, double stocks, double limit, FoodRules r)
        {
            if (r.MeatPerHead <= 0) return 0;
            var heads = Math.Max(0, herd) * Clamp01(fraction);
            var room = Math.Max(0, limit - stocks) / r.MeatPerHead;
            return Math.Min(heads, room);
        }

        public static double MeatSpoil(double meat, FoodRules r) => Math.Max(0, meat) * Clamp01(r.MeatSpoilRate);

        // ------------------------------------------------------------------ shortage

        /// <summary>Days the stocks last at this daily change; infinity when they don't shrink.</summary>
        public static double DaysLeft(double stocks, double change)
            => change >= 0 ? double.PositiveInfinity : Math.Max(0, stocks) / -change;

        /// <summary>Starving, or the stocks last fewer than <see cref="FoodRules.ShortageDays"/> days.</summary>
        public static bool Shortage(double stocks, double change, bool starving, FoodRules r)
            => starving || stocks <= 0 || DaysLeft(stocks, change) < r.ShortageDays;
    }
}
