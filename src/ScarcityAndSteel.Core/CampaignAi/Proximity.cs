using System;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// Allocation-free spatial queries over a <see cref="PointSet"/>. Straight-line map distances; groups are
    /// faction indices and "relations" are flattened square matrices (<c>relation[a * groupCount + b]</c>), e.g.
    /// "faction a is at war with faction b".
    /// </summary>
    public static class Proximity
    {
        /// <summary>Map distance a party moving <paramref name="speedPerHour"/> covers in <paramref name="days"/>.</summary>
        public static float DaysToDistance(float days, float speedPerHour, int hoursPerDay)
        {
            if (days <= 0f || speedPerHour <= 0f || hoursPerDay <= 0) return 0f;
            return days * speedPerHour * hoursPerDay;
        }

        public static float DistanceSq(float ax, float ay, float bx, float by)
        {
            var dx = ax - bx;
            var dy = ay - by;
            return dx * dx + dy * dy;
        }

        /// <summary>
        /// Squared distance from (x, y) to point <paramref name="i"/>; with <paramref name="useDest"/> the closer of
        /// its position and its destination (a party heading somewhere counts as being there too).
        /// </summary>
        public static float PointDistanceSq(PointSet s, int i, float x, float y, bool useDest)
        {
            var d = DistanceSq(s.X[i], s.Y[i], x, y);
            if (!useDest) return d;
            var dd = DistanceSq(s.DestX[i], s.DestY[i], x, y);
            return dd < d ? dd : d;
        }

        /// <summary>Total weight of the points of <paramref name="group"/> within <paramref name="radius"/>.</summary>
        public static int SumWeightInGroup(PointSet s, int group, float x, float y, float radius, bool useDest, int skip)
        {
            if (s == null || radius <= 0f || group < 0) return 0;
            var r2 = radius * radius;
            var sum = 0;
            var groups = s.Group;
            for (var i = 0; i < s.Count; i++)
            {
                if (i == skip || groups[i] != group) continue;
                if (PointDistanceSq(s, i, x, y, useDest) <= r2) sum += s.Weight[i];
            }

            return sum;
        }

        /// <summary>
        /// Total weight of the points (by current position) within <paramref name="radius"/> whose group g has
        /// <c>relation[row * groupCount + g]</c> set.
        /// </summary>
        public static int SumWeightInRelation(PointSet s, bool[] relation, int groupCount, int row, float x, float y,
            float radius, int skip)
        {
            if (s == null || relation == null || radius <= 0f || row < 0 || row >= groupCount) return 0;
            var r2 = radius * radius;
            var offset = row * groupCount;
            var sum = 0;
            var groups = s.Group;
            for (var i = 0; i < s.Count; i++)
            {
                if (i == skip) continue;
                var g = groups[i];
                if (g < 0 || g >= groupCount || !relation[offset + g]) continue;
                if (DistanceSq(s.X[i], s.Y[i], x, y) <= r2) sum += s.Weight[i];
            }

            return sum;
        }

        /// <summary>True when a point of <paramref name="group"/> weighing at least <paramref name="minWeight"/> is within <paramref name="radius"/>.</summary>
        public static bool AnyInGroup(PointSet s, int group, int minWeight, float x, float y, float radius, bool useDest, int skip)
        {
            if (s == null || radius <= 0f || group < 0) return false;
            var r2 = radius * radius;
            var groups = s.Group;
            for (var i = 0; i < s.Count; i++)
            {
                if (i == skip || groups[i] != group || s.Weight[i] < minWeight) continue;
                if (PointDistanceSq(s, i, x, y, useDest) <= r2) return true;
            }

            return false;
        }

        /// <summary>Index of the point nearest to (x, y) by position, or -1 when the set is empty.</summary>
        public static int Nearest(PointSet s, float x, float y)
        {
            if (s == null) return -1;
            var best = -1;
            var bestD = float.MaxValue;
            for (var i = 0; i < s.Count; i++)
            {
                var d = DistanceSq(s.X[i], s.Y[i], x, y);
                if (d < bestD)
                {
                    bestD = d;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Distance from (x, y) to the nearest point of <paramref name="group"/>, or +infinity when it has none.</summary>
        public static float NearestInGroupDistance(PointSet s, int group, float x, float y)
        {
            if (s == null || group < 0) return float.PositiveInfinity;
            var bestD = float.MaxValue;
            var found = false;
            for (var i = 0; i < s.Count; i++)
            {
                if (s.Group[i] != group) continue;
                var d = DistanceSq(s.X[i], s.Y[i], x, y);
                if (d < bestD)
                {
                    bestD = d;
                    found = true;
                }
            }

            return found ? (float)Math.Sqrt(bestD) : float.PositiveInfinity;
        }

        /// <summary>
        /// Distance from point <paramref name="index"/> to the nearest point whose group is related to its own group
        /// (e.g. the nearest settlement of a faction at war with this settlement's owner), or +infinity.
        /// </summary>
        public static float NearestRelatedDistance(PointSet s, bool[] relation, int groupCount, int index)
        {
            if (s == null || relation == null || index < 0 || index >= s.Count) return float.PositiveInfinity;
            var row = s.Group[index];
            if (row < 0 || row >= groupCount) return float.PositiveInfinity;
            var offset = row * groupCount;
            var x = s.X[index];
            var y = s.Y[index];
            var bestD = float.MaxValue;
            var found = false;
            for (var i = 0; i < s.Count; i++)
            {
                var g = s.Group[i];
                if (i == index || g < 0 || g >= groupCount || !relation[offset + g]) continue;
                var d = DistanceSq(s.X[i], s.Y[i], x, y);
                if (d < bestD)
                {
                    bestD = d;
                    found = true;
                }
            }

            return found ? (float)Math.Sqrt(bestD) : float.PositiveInfinity;
        }

        /// <summary>
        /// The point of <paramref name="group"/> carrying all <paramref name="requiredFlags"/>, weighing at least
        /// <paramref name="minWeight"/> and within <paramref name="maxDistance"/> of (x, y) that is best to ride to:
        /// the highest weight / (distance + <paramref name="radius"/>), i.e. big groups close by. -1 when none.
        /// Ties keep the earlier point, so the answer is deterministic for a given set.
        /// </summary>
        public static int BestToFollow(PointSet s, int group, int requiredFlags, int minWeight, float x, float y,
            float maxDistance, float radius, int skip)
        {
            if (s == null || group < 0 || maxDistance <= 0f) return -1;
            var max2 = maxDistance * maxDistance;
            var pad = radius > 0f ? radius : 1f;
            var best = -1;
            var bestValue = 0.0;
            for (var i = 0; i < s.Count; i++)
            {
                if (i == skip || s.Group[i] != group || s.Weight[i] < minWeight || s.Weight[i] <= 0) continue;
                if ((s.Flags[i] & requiredFlags) != requiredFlags) continue;
                var d2 = DistanceSq(s.X[i], s.Y[i], x, y);
                if (d2 > max2) continue;
                var value = s.Weight[i] / (Math.Sqrt(d2) + pad);
                if (value > bestValue)
                {
                    bestValue = value;
                    best = i;
                }
            }

            return best;
        }
    }
}
