using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// Where looters may not go (DECISIONS CA17): within <see cref="TownRadius"/> of any town, and within
    /// <see cref="VillageRadius"/> of any village unless the party is large (<see cref="IsLarge"/>). Distances are
    /// straight-line map distances from each settlement's gate. Built once per campaign from the settlements' positions
    /// (they never move); queries scan every centre, a few hundred subtractions, and never allocate.
    /// </summary>
    public sealed class LooterZones
    {
        private readonly float[] _townX;
        private readonly float[] _townY;
        private readonly float[] _villageX;
        private readonly float[] _villageY;

        public LooterZones(IEnumerable<(float x, float y)> towns, IEnumerable<(float x, float y)> villages, double townRadius, double villageRadius)
        {
            var tx = new List<float>();
            var ty = new List<float>();
            foreach (var t in towns ?? Array.Empty<(float, float)>())
            {
                tx.Add(t.x);
                ty.Add(t.y);
            }

            var vx = new List<float>();
            var vy = new List<float>();
            foreach (var v in villages ?? Array.Empty<(float, float)>())
            {
                vx.Add(v.x);
                vy.Add(v.y);
            }

            _townX = tx.ToArray();
            _townY = ty.ToArray();
            _villageX = vx.ToArray();
            _villageY = vy.ToArray();
            TownRadius = Valid(townRadius);
            VillageRadius = Valid(villageRadius);
        }

        public double TownRadius { get; }

        public double VillageRadius { get; }

        public int Towns => _townX.Length;

        public int Villages => _villageX.Length;

        /// <summary>A party of this many healthy troops is large (may go near villages); threshold 0 means none is.</summary>
        public static bool IsLarge(int healthyTroops, int threshold) => threshold > 0 && healthyTroops >= threshold;

        /// <summary>
        /// Distance from the point to the nearest edge of a zone this party may not enter: negative inside one,
        /// <see cref="double.PositiveInfinity"/> when there is none.
        /// </summary>
        public double Clearance(double x, double y, bool large)
        {
            var best = double.PositiveInfinity;
            if (TownRadius > 0) best = Math.Min(best, Nearest(_townX, _townY, x, y) - TownRadius);
            if (!large && VillageRadius > 0) best = Math.Min(best, Nearest(_villageX, _villageY, x, y) - VillageRadius);
            return best;
        }

        /// <summary>The point lies inside a forbidden zone grown by <paramref name="margin"/>.</summary>
        public bool InZone(double x, double y, bool large, double margin = 0) => Clearance(x, y, large) < margin;

        /// <summary>The centre of the forbidden zone nearest to the point (by its edge), or false when there is none.</summary>
        public bool NearestZone(double x, double y, bool large, out double cx, out double cy, out double radius)
        {
            cx = cy = radius = 0;
            var best = double.PositiveInfinity;
            if (TownRadius > 0) Consider(_townX, _townY, x, y, TownRadius, ref best, ref cx, ref cy, ref radius);
            if (!large && VillageRadius > 0) Consider(_villageX, _villageY, x, y, VillageRadius, ref best, ref cx, ref cy, ref radius);
            return !double.IsPositiveInfinity(best);
        }

        private static void Consider(float[] xs, float[] ys, double x, double y, double r, ref double best, ref double cx, ref double cy,
            ref double radius)
        {
            for (var i = 0; i < xs.Length; i++)
            {
                var dx = xs[i] - x;
                var dy = ys[i] - y;
                var edge = Math.Sqrt(dx * dx + dy * dy) - r;
                if (edge >= best) continue;
                best = edge;
                cx = xs[i];
                cy = ys[i];
                radius = r;
            }
        }

        private static double Nearest(float[] xs, float[] ys, double x, double y)
        {
            var best = double.PositiveInfinity;
            for (var i = 0; i < xs.Length; i++)
            {
                var dx = xs[i] - x;
                var dy = ys[i] - y;
                var d2 = dx * dx + dy * dy;
                if (d2 < best) best = d2;
            }

            return double.IsPositiveInfinity(best) ? best : Math.Sqrt(best);
        }

        private static double Valid(double r) => double.IsNaN(r) || double.IsInfinity(r) || r < 0 ? 0 : r;
    }
}
