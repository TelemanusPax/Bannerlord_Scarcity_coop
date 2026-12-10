using System;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// Recruit regeneration maths (spec 1, slow replenishment).
    ///
    /// Vanilla, read from the IL of DefaultVolunteerModel.GetDailyVolunteerProductionProbability (v1.5.7):
    /// <code>
    ///   score = sum over the realm's fiefs of: town -> prosperity band (1 below 3000, 2 below 6000, else 3) + villages;
    ///                                          castle -> villages
    ///   n3    = score &lt; 46 ? (score / 46)^2 : 1
    ///   num   = 0.7 + (notable is in a settlement and n3 &lt; 1 ? (1 - n3) * 0.2 : 0)
    ///   p(i)  = 0.75 * clamp(num^(i + 1), 0, 1)      (then policy / perk / campaign-option factors)
    /// </code>
    /// RecruitmentCampaignBehavior rolls every one of a notable's 6 slots once a day: an empty slot is filled when the
    /// roll succeeds, a filled slot may be upgraded. Expected days to fill an empty slot i is 1 / p(i), so the vanilla
    /// mean over the 6 slots is about 5.6 days in a large realm and about 2 days in a one-town realm.
    ///
    /// The refill window (<see cref="RefillWindow"/>) replaced the scaled daily roll: <see cref="VanillaSlotProbability"/>
    /// now gives the plain chance that the game's modifier factor is measured against. <see cref="FillFactor"/> (the
    /// mean expected refill time over the 6 slots equals a target) remains as the fallback for a game whose daily
    /// update can't be patched.
    /// </summary>
    public static class VolunteerRefill
    {
        public const int SlotCount = 6;
        public const double BaseNum = 0.7;
        public const double SmallRealmBonus = 0.2;
        public const double FullRealmScore = 46;
        public const double SlotProbabilityScale = 0.75;

        /// <summary>A town's contribution to the realm score.</summary>
        public static int TownScore(float prosperity, int villageCount)
            => (prosperity < 3000f ? 1 : prosperity < 6000f ? 2 : 3) + villageCount;

        /// <summary>A castle's contribution to the realm score.</summary>
        public static int CastleScore(int villageCount) => villageCount;

        /// <summary>Vanilla "num" from the realm score. Small realms get up to +0.2.</summary>
        public static double RealmNum(double realmScore, bool notableInSettlement)
        {
            var n3 = realmScore < FullRealmScore ? Math.Pow(Math.Max(0, realmScore) / FullRealmScore, 2) : 1.0;
            var num = BaseNum;
            if (notableInSettlement && n3 < 1.0) num += (1.0 - n3) * SmallRealmBonus;
            return num;
        }

        /// <summary>Vanilla daily chance for slot <paramref name="index"/> before policy/perk/option factors.</summary>
        public static double VanillaSlotProbability(double num, int index)
            => SlotProbabilityScale * Clamp01(Math.Pow(num, index + 1));

        /// <summary>Vanilla expected days to refill an empty slot, averaged over the 6 slots.</summary>
        public static double MeanExpectedRefillDays(double num)
        {
            var sum = 0.0;
            for (var i = 0; i < SlotCount; i++)
            {
                var p = VanillaSlotProbability(num, i);
                if (p <= 0) return double.PositiveInfinity;
                sum += 1.0 / p;
            }
            return sum / SlotCount;
        }

        /// <summary>
        /// Factor for the fill roll so the mean expected refill time becomes <paramref name="targetDays"/>.
        /// Below 1 slows refilling down; above 1 (target shorter than vanilla) speeds it up.
        /// </summary>
        public static double FillFactor(double num, double targetDays)
        {
            if (!(targetDays > 0)) return 1.0;
            var vanilla = MeanExpectedRefillDays(num);
            if (double.IsInfinity(vanilla) || double.IsNaN(vanilla)) return 1.0;
            return vanilla / targetDays;
        }

        /// <summary>The fill chance the game should use: the vanilla chance times the factor, kept within 0..1.</summary>
        public static float ScaleFillProbability(float vanillaProbability, double factor)
            => (float)Clamp01(vanillaProbability * factor);

        /// <summary>Mean expected refill days over the 6 slots after scaling (used by tests and the status line).</summary>
        public static double MeanExpectedRefillDaysScaled(double num, double factor)
        {
            var sum = 0.0;
            for (var i = 0; i < SlotCount; i++)
            {
                var p = Clamp01(VanillaSlotProbability(num, i) * factor);
                if (p <= 0) return double.PositiveInfinity;
                sum += 1.0 / p;
            }
            return sum / SlotCount;
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}
