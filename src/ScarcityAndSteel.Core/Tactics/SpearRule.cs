using System;

namespace ScarcityAndSteel.Core.Tactics
{
    /// <summary>
    /// Spears first (DECISIONS AT35). A soldier who carries a polearm (spear, pike, glaive, lance) and another melee weapon
    /// (the sidearm: sword, axe, mace, dagger) fights with the polearm. The user's rule for the sidearm: "Troops can switch
    /// to their sidearms if the number of dismounted enemies who are closer than 2m is greater than the number of mounted
    /// enemies who are closer than 50m." The ranges are settings.
    /// </summary>
    public static class SpearRule
    {
        public const double MinWeight = 1;
        public const double MaxWeight = 10;

        /// <summary>Seconds between two looks at a battle's soldiers.</summary>
        public const double CheckSeconds = 0.5;

        /// <summary>Shortest time between two times one soldier is made to take the polearm back up.</summary>
        public const double RewieldSeconds = 3;

        /// <summary>The user's rule: more enemies on foot close by than mounted enemies near.</summary>
        public static bool SidearmAllowed(int footEnemiesClose, int mountedEnemiesNear) => footEnemiesClose > mountedEnemiesNear;

        /// <summary>
        /// Whether the sidearm is allowed now: by the rule, or because the rule allowed it less than
        /// <paramref name="holdSeconds"/> ago (<paramref name="lastAllowedAt"/>, negative for never).
        /// </summary>
        public static bool AllowedWithHold(bool ruleAllows, double lastAllowedAt, double now, double holdSeconds)
        {
            if (ruleAllows) return true;
            if (lastAllowedAt < 0 || double.IsNaN(holdSeconds) || holdSeconds <= 0) return false;
            return now - lastAllowedAt < holdSeconds;
        }

        /// <summary>The weight setting kept between <see cref="MinWeight"/> and <see cref="MaxWeight"/> (1 if invalid).</summary>
        public static double ClampWeight(double weight)
        {
            if (double.IsNaN(weight) || double.IsInfinity(weight)) return MinWeight;
            return Math.Max(MinWeight, Math.Min(MaxWeight, weight));
        }

        /// <summary>The game's weight for the sidearm while the sidearm is not allowed (the game's own value is 1).</summary>
        public static float SidearmFavour(double weight) => (float)(1 / ClampWeight(weight));

        /// <summary>
        /// The game's weight for the polearm while the sidearm is not allowed: the weight setting, or the game's own 1
        /// for a soldier who also carries a ranged weapon (so the choice between shooting and the polearm stays the game's).
        /// </summary>
        public static float PolearmFavour(double weight, bool carriesRanged) => carriesRanged ? 1f : (float)ClampWeight(weight);
    }
}
