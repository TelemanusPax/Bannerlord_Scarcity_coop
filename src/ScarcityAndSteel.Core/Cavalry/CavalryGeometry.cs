using System;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>Positions used by the cycle charge (re-form line) and Follow Me (slots behind the player).</summary>
    public static class CavalryGeometry
    {
        /// <summary>
        /// Re-form point of a cycle: beyond the enemy along the charge axis by half the enemy's depth plus the
        /// re-form distance (the spec's "about 80 m beyond").
        /// </summary>
        public static V2 ReformPoint(V2 enemyCentre, V2 axis, float enemyDepth, float reformDistance)
        {
            return enemyCentre + axis.Normalized() * (Math.Max(0f, enemyDepth) * 0.5f + Math.Max(0f, reformDistance));
        }

        /// <summary>Number of files in a line of <paramref name="riders"/> riders.</summary>
        public static int Files(int riders, int maxFiles)
        {
            return Math.Max(1, Math.Min(Math.Max(1, maxFiles), riders));
        }

        /// <summary>
        /// Slot in the re-form line: files across the charge axis centred on the re-form point, ranks stacked further
        /// away from the enemy (rank 0 is the front rank, nearest the enemy).
        /// </summary>
        public static V2 ReformSlot(V2 reformPoint, V2 axis, int file, int rank, int files, float fileSpacing, float rankSpacing)
        {
            var a = axis.Normalized();
            var lateral = (file - (Math.Max(1, files) - 1) * 0.5f) * fileSpacing;
            return reformPoint + a.Right * lateral + a * (rank * rankSpacing);
        }

        /// <summary>
        /// Follow Me slot: behind the leader (back offset plus one rank spacing per rank), files across, shifted by
        /// <paramref name="lead"/> (the leader's velocity × lead time) so riders keep pace with a galloping leader.
        /// </summary>
        public static V2 FollowSlot(V2 leaderPos, V2 leaderDir, V2 lead, int file, int rank, int files, float fileSpacing,
            float rankSpacing, float backOffset)
        {
            var d = leaderDir.Normalized();
            var lateral = (file - (Math.Max(1, files) - 1) * 0.5f) * fileSpacing;
            return leaderPos + lead + d.Right * lateral - d * (backOffset + rank * rankSpacing);
        }

        /// <summary>Position along an axis relative to an origin (negative = before it).</summary>
        public static float Along(V2 pos, V2 origin, V2 axis) => V2.Dot(pos - origin, axis.Normalized());

        /// <summary>Signed lateral offset from an axis through an origin (positive = to the right).</summary>
        public static float Lateral(V2 pos, V2 origin, V2 axis) => V2.Dot(pos - origin, axis.Normalized().Right);
    }

    /// <summary>"Full gallop" gate with hysteresis, so riders do not flicker in and out of the gallop at the edge.</summary>
    public static class GallopGate
    {
        /// <summary>Approximate gap between the fronts of two formations from their centre distance and depths.</summary>
        public static float FrontGap(float centreDistance, float ownDepth, float enemyDepth)
        {
            return Math.Max(0f, centreDistance - 0.5f * Math.Max(0f, ownDepth) - 0.5f * Math.Max(0f, enemyDepth));
        }

        /// <summary>On when the gap is within the gallop distance; stays on until it exceeds it by the hysteresis.</summary>
        public static bool Update(bool wasOn, float gap, float gallopDistance, float hysteresis)
        {
            return wasOn ? gap <= gallopDistance + Math.Max(0f, hysteresis) : gap <= gallopDistance;
        }
    }

    /// <summary>Follow Me speed rules.</summary>
    public static class FollowMe
    {
        /// <summary>The leader counts as moving above this speed.</summary>
        public static bool LeaderMoving(float leaderSpeed, float movingSpeed) => leaderSpeed > movingSpeed;

        /// <summary>Spur on (never slow down) while further from the slot than the slow-down radius.</summary>
        public static bool Spur(float distanceToSlot, float slowRadius) => distanceToSlot > slowRadius;

        /// <summary>Lift the formation speed limit while the leader moves or the rider is far behind his slot.</summary>
        public static bool FullSpeed(bool leaderMoving, float distanceToSlot, float slowRadius) =>
            leaderMoving || Spur(distanceToSlot, slowRadius);
    }

    /// <summary>"Push through crowds" rule for riders riding through the enemy.</summary>
    public static class PushThrough
    {
        /// <summary>Hemmed in: slower than the push speed with at least <paramref name="crowdCount"/> enemies on foot close by.</summary>
        public static bool HemmedIn(float riderSpeed, int footEnemiesNear, float pushSpeed, int crowdCount)
        {
            return riderSpeed < pushSpeed && footEnemiesNear >= Math.Max(1, crowdCount);
        }
    }
}
