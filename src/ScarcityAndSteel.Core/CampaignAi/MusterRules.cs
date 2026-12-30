using System;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// How a realm at war brings its garrisons to the front (ai.muster.*, DECISIONS CA25) and keeps its lords in few large
    /// armies (ai.armies.*, CA26). Pure functions.
    /// </summary>
    public static class MusterRules
    {
        /// <summary>
        /// Men a garrison can give up. Far from every enemy and with none near, all above <paramref name="keep"/>; anywhere else
        /// only what is above the garrison the game wants there.
        /// </summary>
        public static int Surplus(int garrison, int keep, int wanted, bool safe) => Math.Max(0, garrison - (safe ? keep : Math.Max(keep, wanted)));

        /// <summary>A place no enemy threatens: deep behind the front and nobody near who could take it.</summary>
        public static bool IsSafe(double frontDistance, double deep, double enemyNear, double garrison)
            => frontDistance > deep && enemyNear <= 0.25 * Math.Max(0, garrison);

        /// <summary>Men a lord has room for: up to a share of his party's real limit, no more than he can feed and pay.</summary>
        public static int Room(int men, int limit, int fillPercent, int canFeedAndPay)
        {
            var full = (int)(Math.Max(0, limit) * (long)Math.Max(0, Math.Min(100, fillPercent)) / 100);
            return Math.Max(0, Math.Min(full, canFeedAndPay) - Math.Max(0, men));
        }

        /// <summary>
        /// Men a lord leaves behind in a place near the front that has too few: what it lacks, but no more than a share of his
        /// own, and he keeps as many as a party of the game's own size.
        /// </summary>
        public static int LeaveBehind(int garrison, int wanted, int men, int gameLimit, double share)
        {
            var lacks = wanted - garrison;
            if (lacks <= 0 || men <= gameLimit) return 0;
            return Math.Max(0, Math.Min(lacks, Math.Min(men - gameLimit, (int)(men * Math.Max(0, Math.Min(1, share))))));
        }

        /// <summary>
        /// The game's weight for a visit that leaves men behind, for a party that is more than full by the game's sizes: the
        /// game's own weight for a full one. Its formula grows with (fullness - 0.5).
        /// </summary>
        public static float VisitToLeave(float weight, float fullness)
            => weight <= 1f || fullness <= 1f ? weight : 1f + (weight - 1f) * 0.5f / (fullness - 0.5f);

        /// <summary>How much a lord wants to fetch these men, as a multiple of the best thing he could do in the field.</summary>
        public static float FetchWeight(int gain, int men, float weight)
        {
            if (gain <= 0 || weight <= 0) return 0;
            var more = Math.Min(1f, gain / (float)Math.Max(1, men));
            return weight * (0.6f + 0.6f * more);
        }

        /// <summary>
        /// Armies a realm keeps in the field: one, and another for each further enemy realm on its border that is at least
        /// <paramref name="seriousShare"/> as strong as the strongest, never more than <paramref name="most"/>.
        /// </summary>
        public static int ArmiesWanted(double[] enemies, int count, double seriousShare, int most)
        {
            double strongest = 0;
            for (var i = 0; i < count; i++) strongest = Math.Max(strongest, enemies[i]);
            if (strongest <= 0) return 1;
            var serious = 0;
            for (var i = 0; i < count; i++)
                if (enemies[i] >= seriousShare * strongest) serious++;
            return Math.Max(1, Math.Min(Math.Max(1, most), serious));
        }

        /// <summary>Lords that may be in armies at once; the rest stay to guard the realm.</summary>
        public static int LordsForArmies(int lords, int percent) => Math.Max(0, (int)Math.Ceiling(Math.Max(0, lords) * Math.Max(0, Math.Min(100, percent)) / 100.0));
    }
}
