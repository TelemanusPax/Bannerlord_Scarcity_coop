using System;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>
    /// "Spread targets": in each charge every rider goes for the enemy in front of him instead of piling onto one
    /// man. Cost of a target = its lateral offset across the charge axis + depth weight × how far ahead it is;
    /// enemies behind the rider or too far to the side are not candidates. Riders whose best target is clearest
    /// choose first; each enemy takes at most a set number of riders.
    /// All buffers are supplied by the caller (no allocations).
    /// </summary>
    public static class TargetSpread
    {
        /// <summary>Cost of a rider charging an enemy, or +infinity if the enemy is not a candidate.</summary>
        public static float Cost(V2 rider, V2 enemy, V2 axis, float depthWeight, float maxLateral)
        {
            var d = enemy - rider;
            var forward = V2.Dot(d, axis);
            if (forward < 0f) return float.PositiveInfinity;
            var lateral = Math.Abs(V2.Dot(d, axis.Right));
            if (lateral > maxLateral) return float.PositiveInfinity;
            return lateral + Math.Max(0f, depthWeight) * forward;
        }

        /// <summary>Best enemy for one rider among those with spare capacity, or -1.</summary>
        public static int BestFor(V2 rider, V2[] enemies, int enemyCount, int[] load, int capPerTarget, V2 axis, float depthWeight,
            float maxLateral)
        {
            var best = float.PositiveInfinity;
            var bestIndex = -1;
            for (var j = 0; j < enemyCount; j++)
            {
                if (load[j] >= capPerTarget) continue;
                var c = Cost(rider, enemies[j], axis, depthWeight, maxLateral);
                if (c < best)
                {
                    best = c;
                    bestIndex = j;
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// Assign riders to enemies. <paramref name="load"/> holds riders already committed to each enemy (riders that
        /// keep their target) and is updated. <paramref name="result"/>[i] receives an enemy index or -1.
        /// </summary>
        /// <returns>Number of riders assigned.</returns>
        public static int Assign(V2[] riders, int riderCount, V2[] enemies, int enemyCount, V2 axis, int capPerTarget, float depthWeight,
            float maxLateral, int[] result, int[] load, float[] keyBuffer, int[] orderBuffer)
        {
            var a = axis.Normalized();
            if (capPerTarget < 1) capPerTarget = 1;

            for (var i = 0; i < riderCount; i++)
            {
                result[i] = -1;
                var best = float.PositiveInfinity;
                for (var j = 0; j < enemyCount; j++)
                {
                    var c = Cost(riders[i], enemies[j], a, depthWeight, maxLateral);
                    if (c < best) best = c;
                }

                keyBuffer[i] = best;
                orderBuffer[i] = i;
            }

            if (riderCount > 1) Array.Sort(keyBuffer, orderBuffer, 0, riderCount);

            var assigned = 0;
            for (var k = 0; k < riderCount; k++)
            {
                if (float.IsPositiveInfinity(keyBuffer[k])) break;
                var i = orderBuffer[k];
                var j = BestFor(riders[i], enemies, enemyCount, load, capPerTarget, a, depthWeight, maxLateral);
                if (j < 0) continue;
                result[i] = j;
                load[j]++;
                assigned++;
            }

            return assigned;
        }
    }

    /// <summary>
    /// Assigns riders to the slots of a line (re-form line or Follow Me column) so that they do not cross: riders are
    /// grouped into ranks by depth (smallest first), and within a rank ordered left to right by lateral offset.
    /// A short last rank is centred.
    /// </summary>
    public static class SlotAssignment
    {
        /// <param name="lateral">Lateral offset of each rider (positive = right).</param>
        /// <param name="depth">Depth key of each rider: the smallest values take rank 0.</param>
        /// <param name="count">Number of riders.</param>
        /// <param name="files">Files per rank (at least 1).</param>
        /// <param name="file">Receives each rider's file.</param>
        /// <param name="rank">Receives each rider's rank.</param>
        /// <param name="keyBuffer">Scratch, at least <paramref name="count"/> long.</param>
        /// <param name="orderBuffer">Scratch, at least <paramref name="count"/> long.</param>
        public static void Assign(float[] lateral, float[] depth, int count, int files, int[] file, int[] rank, float[] keyBuffer,
            int[] orderBuffer)
        {
            if (count <= 0) return;
            if (files < 1) files = 1;

            for (var i = 0; i < count; i++)
            {
                keyBuffer[i] = depth[i];
                orderBuffer[i] = i;
            }

            Array.Sort(keyBuffer, orderBuffer, 0, count);

            for (var start = 0; start < count; start += files)
            {
                var n = Math.Min(files, count - start);
                var r = start / files;

                // Order this rank by lateral offset (stable enough for small n: insertion sort on the order buffer).
                for (var x = start + 1; x < start + n; x++)
                {
                    var item = orderBuffer[x];
                    var y = x - 1;
                    while (y >= start && lateral[orderBuffer[y]] > lateral[item])
                    {
                        orderBuffer[y + 1] = orderBuffer[y];
                        y--;
                    }

                    orderBuffer[y + 1] = item;
                }

                var offset = (files - n) / 2;
                for (var x = 0; x < n; x++)
                {
                    var i = orderBuffer[start + x];
                    file[i] = x + offset;
                    rank[i] = r;
                }
            }
        }
    }
}
