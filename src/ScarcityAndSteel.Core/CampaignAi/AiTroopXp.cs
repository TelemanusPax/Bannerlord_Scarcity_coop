using System;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// The daily drill of AI lords' troops (ai.troop_xp.*, DECISIONS CA20): XP for every regular soldier of the lord's own
    /// party, more under a lord with Leadership and Tactics and of a high clan, and less the higher the soldier's tier, so an
    /// army fills up with trained men without ending up all elite.
    /// </summary>
    public static class AiTroopXp
    {
        /// <summary>What a point of Leadership adds (350: +140%).</summary>
        public const double PerLeadership = 0.004;

        /// <summary>What a point of Tactics adds (350: +105%).</summary>
        public const double PerTactics = 0.003;

        /// <summary>What a clan tier adds.</summary>
        public const double PerClanTier = 0.10;

        /// <summary>XP a day for one soldier of this tier. Tier 1 and below get the full amount.</summary>
        public static double PerSoldier(double basis, int leadership, int tactics, int clanTier, int troopTier, double keptPerTier, double difficulty)
        {
            if (!(basis > 0) || !(difficulty > 0)) return 0;
            var lord = 1 + PerLeadership * Math.Max(0, leadership) + PerTactics * Math.Max(0, tactics);
            var clan = 1 + PerClanTier * Math.Max(0, clanTier);
            var kept = double.IsNaN(keptPerTier) ? 0 : Math.Max(0, Math.Min(1, keptPerTier));
            return basis * lord * clan * Math.Pow(kept, Math.Max(0, troopTier - 1)) * difficulty;
        }

        /// <summary>The same for a whole stack, rounded; 0 for an empty one.</summary>
        public static int ForStack(double perSoldier, int soldiers)
        {
            if (soldiers <= 0 || !(perSoldier > 0)) return 0;
            return (int)Math.Min(int.MaxValue / 4, Math.Round(perSoldier * soldiers, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// 0 easy, 1 normal, 2 hard. <paramref name="choice"/> is the setting (0: like the campaign, then easy, normal, hard),
        /// <paramref name="campaign"/> the campaign's own difficulty (0 very easy, 1 easy, 2 realistic).
        /// </summary>
        public static int Difficulty(int choice, int campaign)
            => choice >= 1 && choice <= 3 ? choice - 1 : Math.Max(0, Math.Min(2, campaign));
    }
}
