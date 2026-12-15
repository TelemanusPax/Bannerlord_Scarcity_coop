using System;

namespace ScarcityAndSteel.Core.Tactics
{
    /// <summary>
    /// Veteran infantry keep together (DECISIONS AT36). The user: "higher tier infantry should attempt to stay in formation,
    /// closer to their allies from the same unit, during battle, even when charging. When higher tier infantry charge, they
    /// should still attempt to charge as fast as possible even if they attempt to hold formation. For example, if its a
    /// single high tier unit among low tier recruits, the high tier avoids being far from its unit's allies so they don't
    /// get picked off." A veteran is slowed only while all of these hold: it has fewer allies of its formation within the
    /// radius than needed, it is moving, no enemy is within reach, and it leads: it is more than <see cref="LeadRadii"/>
    /// radii ahead of the centre of its formation's soldiers within <see cref="GroupRadii"/> radii, measured along its own
    /// movement (with none of them that near: it is outside the formation's middle and moving further from it). Any other
    /// time it runs at the speed the game gives it. The first 1.6.0 build measured every veteran from the formation's
    /// middle; in a line of 120 the flank soldiers are 15-30 m from it by design, so it slowed flank veterans advancing
    /// with the line, and the autotest found veterans isolated more often with it than without.
    /// </summary>
    public static class VeteranCohesion
    {
        /// <summary>Seconds between two looks at a battle's soldiers.</summary>
        public const double CheckSeconds = 0.5;

        /// <summary>Slower than this (m/s) a soldier counts as standing.</summary>
        public const double MovingSpeed = 0.5;

        /// <summary>An enemy this close (m) means the veteran is fighting: never slowed then.</summary>
        public const double FightingRange = 2.5;

        /// <summary>The soldiers of the veteran's formation within this many radii are the others around it.</summary>
        public const double GroupRadii = 4;

        /// <summary>More than this many radii ahead of the centre of the others around it, along its movement, is leading.</summary>
        public const double LeadRadii = 0.5;

        /// <summary>
        /// For the battle summary: fewer allies of its formation than needed within this many radii is isolated, the case the
        /// user wants avoided ("so they don't get picked off").
        /// </summary>
        public const double IsolatedRadii = 2;

        /// <summary>The speed share setting kept within (0.05, 1]; 1 (no change) if invalid.</summary>
        public static double ClampSpeed(double share)
        {
            if (double.IsNaN(share) || double.IsInfinity(share)) return 1;
            return Math.Max(0.05, Math.Min(1, share));
        }

        /// <summary>A formation this small is left alone: it can't give a veteran the allies needed.</summary>
        public static bool FormationLargeEnough(int units, int alliesNeeded) => units >= Math.Max(1, alliesNeeded) + 2;

        /// <summary>
        /// Whether the veteran should be slowed. <paramref name="groupOffsetX"/>/<paramref name="groupOffsetY"/>: its position
        /// minus the centre of its formation's soldiers within <see cref="GroupRadii"/> radii (<paramref name="hasGroup"/>
        /// false when there are none); <paramref name="formationOffsetX"/>/<paramref name="formationOffsetY"/>: its position
        /// minus the formation's average position; <paramref name="velocityX"/>/<paramref name="velocityY"/>: its velocity (m/s).
        /// </summary>
        public static bool ShouldSlow(int alliesNear, int alliesNeeded, bool hasGroup, double groupOffsetX, double groupOffsetY,
            double formationOffsetX, double formationOffsetY, double velocityX, double velocityY, double radius, bool fighting)
        {
            if (fighting || alliesNear >= Math.Max(1, alliesNeeded)) return false;
            var speedSq = velocityX * velocityX + velocityY * velocityY;
            if (double.IsNaN(speedSq) || speedSq < MovingSpeed * MovingSpeed) return false;
            if (hasGroup)
            {
                // Leading: ahead of the others around it, measured along its own movement.
                var ahead = (groupOffsetX * velocityX + groupOffsetY * velocityY) / Math.Sqrt(speedSq);
                return !double.IsNaN(ahead) && ahead > LeadRadii * radius;
            }

            // None of its formation around: outside the formation's middle and moving further from it.
            var distanceSq = formationOffsetX * formationOffsetX + formationOffsetY * formationOffsetY;
            if (double.IsNaN(distanceSq) || distanceSq <= radius * radius) return false;
            return formationOffsetX * velocityX + formationOffsetY * velocityY > 0;
        }

        /// <summary>
        /// For the battle summary (<see cref="IsolatedRadii"/>): fewer than the allies needed of its formation within that
        /// many radii.
        /// </summary>
        public static bool IsIsolated(int alliesWithinIsolatedRadius, int alliesNeeded)
            => alliesWithinIsolatedRadius < Math.Max(1, alliesNeeded);

        /// <summary>
        /// The speed limit for the game's formation movement while a veteran is slowed: the game's own limit when it is a
        /// share already lower than <paramref name="share"/>, otherwise <paramref name="share"/> as a share. An absolute limit
        /// (m/s, from a walking formation) is kept as it is. A negative <paramref name="desiredSpeed"/> means no limit.
        /// </summary>
        public static void Limit(double share, ref float desiredSpeed, ref bool limitIsMultiplier)
        {
            var cap = (float)ClampSpeed(share);
            if (cap >= 1f) return;
            if (desiredSpeed < 0f)
            {
                desiredSpeed = cap;
                limitIsMultiplier = true;
                return;
            }

            if (limitIsMultiplier && desiredSpeed > cap) desiredSpeed = cap;
        }

        /// <summary>A veteran's own formation around it: soldiers near, within the isolation radius, and the others' centre.</summary>
        public struct Around
        {
            public int Near;
            public int WithinIsolated;
            public int Group;
            public float SumX;
            public float SumY;
        }

        /// <summary>
        /// One look at the soldiers of a veteran's formation, from their positions read once per check (DECISIONS PF2): how
        /// many are within <paramref name="radius"/>, within <see cref="IsolatedRadii"/> radii, and the sum of the positions
        /// of those within <see cref="GroupRadii"/> radii. <paramref name="self"/> (the veteran's own index) is skipped.
        /// </summary>
        public static Around CountAround(float[] xs, float[] ys, int count, int self, float x, float y, float radius)
        {
            var around = new Around();
            var groupRadius = radius * (float)GroupRadii;
            var isolatedRadius = radius * (float)IsolatedRadii;
            var nearSq = radius * radius;
            var isolatedSq = isolatedRadius * isolatedRadius;
            var groupSq = groupRadius * groupRadius;
            for (var i = 0; i < count; i++)
            {
                if (i == self) continue;
                var dx = xs[i] - x;
                var dy = ys[i] - y;
                var distanceSq = dx * dx + dy * dy;
                if (distanceSq > groupSq) continue;
                around.Group++;
                around.SumX += xs[i];
                around.SumY += ys[i];
                if (distanceSq > isolatedSq) continue;
                around.WithinIsolated++;
                if (distanceSq <= nearSq) around.Near++;
            }

            return around;
        }
    }
}
