using System;

namespace ScarcityAndSteel.Core.Diplomacy
{
    /// <summary>
    /// One kingdom's losses and gains in one war, as the game's own war statistics count them (StanceLink: sieges
    /// won, of which town sieges, raids won, troop casualties, war start date).
    /// </summary>
    public struct WarStats
    {
        /// <summary>The kingdom's towns the enemy took in sieges.</summary>
        public int TownsLost;

        /// <summary>The kingdom's castles the enemy took in sieges.</summary>
        public int CastlesLost;

        /// <summary>The kingdom's villages the enemy looted.</summary>
        public int VillagesLooted;

        /// <summary>The kingdom's troops killed or wounded in this war's battles.</summary>
        public int Casualties;

        /// <summary>Towns and castles the kingdom took from this enemy in sieges.</summary>
        public int FortificationsTaken;

        /// <summary>Days since the war started.</summary>
        public float Days;
    }

    /// <summary>
    /// War exhaustion: 0 (fresh) to 100 (spent), per kingdom per war. Towns dominate, so wars end with borders moved:
    /// each town lost adds 25 (default), each castle 10, each looted village 1, every 1,000 men lost 1, each week of war
    /// 0.5, and each town or castle taken from the enemy removes 10.
    /// </summary>
    public static class WarExhaustion
    {
        public const float Max = 100f;

        /// <summary>
        /// Maps the game's per-war statistics for one side to <see cref="WarStats"/>. The game counts a besieger's won
        /// siege battle (and a besieger's win against a sally) as a successful siege, and town sieges separately.
        /// </summary>
        public static WarStats FromGameStats(int ownCasualties, int ownSuccessfulSieges, int enemySuccessfulSieges,
            int enemySuccessfulTownSieges, int enemySuccessfulRaids, float daysAtWar)
        {
            var towns = Math.Max(0, enemySuccessfulTownSieges);
            return new WarStats
            {
                TownsLost = towns,
                CastlesLost = Math.Max(0, enemySuccessfulSieges - towns),
                VillagesLooted = Math.Max(0, enemySuccessfulRaids),
                Casualties = Math.Max(0, ownCasualties),
                FortificationsTaken = Math.Max(0, ownSuccessfulSieges),
                Days = float.IsNaN(daysAtWar) ? 0f : Math.Max(0f, daysAtWar),
            };
        }

        /// <summary>Exhaustion for the stats, 0 to 100; 0 when exhaustion is switched off.</summary>
        public static float Compute(in WarStats s, WarTuning t)
        {
            if (t == null || !t.Exhaustion) return 0f;
            var e = s.TownsLost * t.TownLost
                    + s.CastlesLost * t.CastleLost
                    + s.VillagesLooted * t.VillageLooted
                    + s.Casualties / 1000f * t.Per1000Casualties
                    + s.Days / DaysPerWeek * t.PerWeek
                    - s.FortificationsTaken * t.FortTaken;
            return Clamp(e);
        }

        /// <summary>Exhaustion a war left behind, <paramref name="daysSinceEnd"/> days after it ended.</summary>
        public static float Residual(float finalExhaustion, float daysSinceEnd, float recoveryPerWeek)
        {
            if (!(finalExhaustion > 0f)) return 0f;
            var days = float.IsNaN(daysSinceEnd) ? 0f : Math.Max(0f, daysSinceEnd);
            return Clamp(finalExhaustion - days / DaysPerWeek * Math.Max(0f, recoveryPerWeek));
        }

        public static float Clamp(float e) => float.IsNaN(e) ? 0f : Math.Max(0f, Math.Min(Max, e));

        /// <summary>The game's week (CampaignTime.DaysInWeek).</summary>
        public const float DaysPerWeek = 7f;
    }
}
