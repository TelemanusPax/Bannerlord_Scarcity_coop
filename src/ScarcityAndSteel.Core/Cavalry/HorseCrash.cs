using System;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>What stopped a galloping horse dead.</summary>
    public enum CrashCause
    {
        /// <summary>Nothing the rule recognises: the rider reined in, or the horse was held back by the game.</summary>
        None = 0,

        /// <summary>A spear, pike or lance point hit the horse just before it stopped (a braced pike, a couched lance).</summary>
        PolearmPoint = 1,

        /// <summary>An object (a tree, rock, wall or fence) right in front of the horse; never the ground.</summary>
        Obstacle = 2,

        /// <summary>Soldiers or horses right in front of it (only when that is switched on).</summary>
        MenOrHorses = 3,
    }

    /// <summary>The numbers of the horse-crash rule (a settings snapshot).</summary>
    public struct CrashTuning
    {
        /// <summary>A horse counts as galloping above this share of its top speed.</summary>
        public float GallopShare;

        /// <summary>From this share of its top speed a horse is at full gallop: the throw chance is at its highest.</summary>
        public float FullShare;

        /// <summary>Below this speed (m/s) the horse has stopped.</summary>
        public float StopSpeed;

        /// <summary>Longest time (s) from the last galloping moment to the stop that still counts as a dead stop.</summary>
        public float StopTime;

        /// <summary>Chance to throw the rider at full gallop with the worst horse, saddle and rider.</summary>
        public float MaxThrowChance;

        /// <summary>Multiplier on the crash damage (1 = the horse's own charge damage at that speed).</summary>
        public float DamageMult;

        /// <summary>Riding skill at or below which the rider gives no protection.</summary>
        public float RidingLow;

        /// <summary>Riding skill at or above which the rider gives full protection.</summary>
        public float RidingHigh;

        /// <summary>Dead stops against soldiers or horses count as crashes too.</summary>
        public bool CountMen;

        /// <summary>The catalogue defaults.</summary>
        public static CrashTuning Defaults => new CrashTuning
        {
            GallopShare = 0.6f,
            FullShare = 0.9f,
            StopSpeed = 1.5f,
            StopTime = 0.5f,
            MaxThrowChance = 0.95f,
            DamageMult = 1f,
            RidingLow = 25f,
            RidingHigh = 200f,
            CountMen = false,
        };
    }

    /// <summary>
    /// Horse crashes: a galloping horse with a rider that stops dead because it ran into something (a tree, rock or
    /// wall, a braced pike or a couched lance) is hurt, and its rider may be thrown.
    ///
    /// Protection is the average of three scores between 0 and 1: the horse's tier, the saddle's tier (the harness
    /// slot) and the rider's Riding skill. Tier 0 or 1 scores 0 and tier 6 scores 1; Riding at or below the low
    /// skill scores 0 and at or above the high skill scores 1, linear in between. A tier 6 horse with a tier 6 saddle
    /// and a rider above the high skill is fully protected: no damage and no throw.
    ///
    /// Damage is the damage the horse's charge would deal to an unarmoured man it hit squarely at that speed
    /// (the game's charge magnitude: speed² × the horse's charge damage), times (1 − protection) and the damage
    /// factor. The throw chance is the highest chance × (1 − protection) × severity, where severity is 1 at full
    /// gallop and falls with the square of the speed below it.
    /// </summary>
    public static class HorseCrash
    {
        /// <summary>Tier at or below which a horse or saddle gives no protection (tier 0 and tier 1).</summary>
        public const int LowTier = 1;

        /// <summary>Tier that gives full protection.</summary>
        public const int HighTier = 6;

        /// <summary>Slowest speed (m/s) that ever counts as a gallop, whatever the horse's top speed.</summary>
        public const float MinGallopSpeed = 5f;

        /// <summary>Top speed (m/s) assumed for a horse whose own top speed the game doesn't report.</summary>
        public const float FallbackTopSpeed = 12f;

        /// <summary>The horse's top speed, or the fallback when the game reports none.</summary>
        public static float TopSpeedOrFallback(float topSpeed) => topSpeed > 1f && !float.IsNaN(topSpeed) ? topSpeed : FallbackTopSpeed;

        /// <summary>Speed (m/s) above which this horse counts as galloping.</summary>
        public static float GallopSpeed(float topSpeed, in CrashTuning t)
        {
            return Math.Max(MinGallopSpeed, TopSpeedOrFallback(topSpeed) * Clamp01(t.GallopShare));
        }

        /// <summary>Speed (m/s) from which this horse is at full gallop (never below its gallop speed).</summary>
        public static float FullGallopSpeed(float topSpeed, in CrashTuning t)
        {
            return Math.Max(GallopSpeed(topSpeed, in t), TopSpeedOrFallback(topSpeed) * Clamp01(t.FullShare));
        }

        /// <summary>
        /// A dead stop: the horse is now below the stop speed and was galloping no longer than the stop time ago.
        /// </summary>
        public static bool IsDeadStop(float secondsSinceGallop, float speedNow, in CrashTuning t)
        {
            return secondsSinceGallop >= 0f && secondsSinceGallop <= t.StopTime && speedNow <= t.StopSpeed;
        }

        /// <summary>Protection score of a horse or saddle tier (0 to 6): 0 up to tier 1, 1 at tier 6, linear between.</summary>
        public static float TierScore(int tier)
        {
            return Clamp01((tier - LowTier) / (float)(HighTier - LowTier));
        }

        /// <summary>Protection score of the rider's Riding skill: 0 at or below the low skill, 1 at or above the high skill.</summary>
        public static float RidingScore(float riding, float low, float high)
        {
            if (high <= low) return riding > low ? 1f : 0f;
            return Clamp01((riding - low) / (high - low));
        }

        /// <summary>Protection from 0 (worst horse, saddle and rider) to 1 (tier 6 horse and saddle, a master rider).</summary>
        public static float Protection(int horseTier, int saddleTier, float riding, in CrashTuning t)
        {
            return (TierScore(horseTier) + TierScore(saddleTier) + RidingScore(riding, t.RidingLow, t.RidingHigh)) / 3f;
        }

        /// <summary>1 at full gallop, falling with the square of the speed below it.</summary>
        public static float Severity(float speed, float fullGallopSpeed)
        {
            if (fullGallopSpeed <= 0f) return 1f;
            var s = Clamp01(speed / fullGallopSpeed);
            return s * s;
        }

        /// <summary>
        /// The damage the horse's charge deals to an unarmoured man it hits squarely while he stands still: the game's
        /// charge magnitude speed² × charge damage (the horse's MountChargeDamage, its charge rating × 0.01). Without
        /// armour the game's raw damage equals the magnitude.
        /// </summary>
        public static float ChargeDamage(float speed, float chargeDamageProperty)
        {
            if (speed <= 0f || chargeDamageProperty <= 0f) return 0f;
            return speed * speed * chargeDamageProperty;
        }

        /// <summary>Damage the horse takes: its charge damage × (1 − protection) × the damage factor.</summary>
        public static float HorseDamage(float chargeDamage, float protection, float damageMult)
        {
            return Math.Max(0f, chargeDamage) * (1f - Clamp01(protection)) * Math.Max(0f, damageMult);
        }

        /// <summary>Chance to throw the rider: highest chance × (1 − protection) × severity.</summary>
        public static float ThrowChance(float severity, float protection, float maxChance)
        {
            return Clamp01(maxChance) * (1f - Clamp01(protection)) * Clamp01(severity);
        }

        /// <summary>
        /// What stopped the horse: a point hit first, then an obstacle, then (only when switched on) men or horses.
        /// </summary>
        public static CrashCause Cause(bool pointHitJustBefore, bool obstacleAhead, bool menOrHorsesAhead, bool countMen)
        {
            if (pointHitJustBefore) return CrashCause.PolearmPoint;
            if (obstacleAhead) return CrashCause.Obstacle;
            if (countMen && menOrHorsesAhead) return CrashCause.MenOrHorses;
            return CrashCause.None;
        }

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
