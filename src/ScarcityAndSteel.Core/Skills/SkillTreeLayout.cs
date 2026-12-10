using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// Where things sit on the skill tree's trunk, in pixels from the bottom of the tree area. The trunk runs from level 0
    /// at the bottom to the level cap at the top. The perk tiers are evenly spaced nodes; the mastery stretch above the
    /// last tier takes the rest of the height and is linear in levels. One piecewise-linear mapping places the current
    /// level, the progress fill and the milestones, so they always line up with the nodes. Pure maths for the window.
    /// </summary>
    public sealed class SkillTreeLayout
    {
        private readonly int[] _values;
        private readonly double[] _positions;

        /// <param name="tierValues">Required values of the perk tiers, ascending.</param>
        /// <param name="maxLevel">The level cap (top of the trunk when it is above the last tier).</param>
        /// <param name="bottom">Position of level 0.</param>
        /// <param name="top">Position of the cap (or of the last tier when the cap is not above it).</param>
        /// <param name="minMastery">Height the mastery stretch keeps at least (when the cap is above the last tier).</param>
        /// <param name="maxSpacing">Largest distance between two tier nodes.</param>
        public SkillTreeLayout(IReadOnlyList<int> tierValues, int maxLevel, double bottom, double top, double minMastery, double maxSpacing)
        {
            var tiers = new List<int>();
            var last = 0;
            if (tierValues != null)
            {
                foreach (var value in tierValues)
                {
                    if (value <= last) continue; // keeps the nodes strictly ascending (and above level 0)
                    tiers.Add(value);
                    last = value;
                }
            }

            if (top < bottom) top = bottom;
            var hasMastery = maxLevel > last;
            var room = top - bottom - (hasMastery ? Math.Max(0, minMastery) : 0);
            double spacing;
            if (tiers.Count == 0) spacing = 0;
            else
            {
                spacing = room / tiers.Count;
                if (maxSpacing > 0 && spacing > maxSpacing) spacing = maxSpacing;
                if (spacing <= 0) spacing = (top - bottom) / (tiers.Count + (hasMastery ? 1 : 0));
            }

            var count = 1 + tiers.Count + (hasMastery ? 1 : 0);
            _values = new int[count];
            _positions = new double[count];
            _values[0] = 0;
            _positions[0] = bottom;
            for (var i = 0; i < tiers.Count; i++)
            {
                _values[i + 1] = tiers[i];
                _positions[i + 1] = bottom + (i + 1) * spacing;
            }

            if (hasMastery)
            {
                _values[count - 1] = maxLevel;
                _positions[count - 1] = top;
            }

            Spacing = spacing;
            TierCount = tiers.Count;
            MaxLevel = maxLevel;
            Bottom = bottom;
            Top = hasMastery || tiers.Count == 0 ? top : _positions[count - 1];
        }

        /// <summary>Distance between two tier nodes.</summary>
        public double Spacing { get; }

        /// <summary>Number of tier nodes kept (values above 0, strictly ascending).</summary>
        public int TierCount { get; }

        public int MaxLevel { get; }

        public double Bottom { get; }

        /// <summary>Top of the trunk: the cap, or the last tier when the cap is not above it.</summary>
        public double Top { get; }

        /// <summary>Position of the last tier node (level 0 when there are no tiers).</summary>
        public double LastTierPosition => _positions[TierCount];

        /// <summary>Position of tier node <paramref name="index"/> (0 = first tier).</summary>
        public double TierPosition(int index)
        {
            if (index < 0 || index >= TierCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _positions[index + 1];
        }

        /// <summary>Position of a level on the trunk: linear between neighbouring nodes, clamped to the trunk's ends.</summary>
        public double PositionOf(int level)
        {
            if (level <= _values[0]) return _positions[0];
            for (var i = 1; i < _values.Length; i++)
            {
                if (level > _values[i]) continue;
                var from = _values[i - 1];
                var to = _values[i];
                return _positions[i - 1] + (_positions[i] - _positions[i - 1]) * (level - from) / (double)(to - from);
            }

            return _positions[_positions.Length - 1];
        }

        /// <summary>
        /// Where to put a label of half-height <paramref name="halfHeight"/> that marks <paramref name="position"/> on the
        /// trunk without covering a node: <paramref name="obstacles"/> are node centres with their half-heights. The
        /// label stays on the position when it clears every node; otherwise it moves just past the node it would cover
        /// (above it when the position is at or above the node's centre, else below), repeating until it clears them all,
        /// never below <paramref name="floor"/>. Moves at most once per node, so it always ends.
        /// </summary>
        public static double Clear(double position, double halfHeight, IReadOnlyList<KeyValuePair<double, double>> obstacles, double floor)
        {
            if (obstacles == null || obstacles.Count == 0) return Math.Max(position, floor);
            var y = Math.Max(position, floor);
            var preferUp = true;
            var decided = false;
            for (var pass = 0; pass <= obstacles.Count; pass++)
            {
                var moved = false;
                foreach (var obstacle in obstacles)
                {
                    var centre = obstacle.Key;
                    var reach = obstacle.Value + halfHeight;
                    if (Math.Abs(y - centre) >= reach - 1e-9) continue;
                    if (!decided)
                    {
                        preferUp = position >= centre;
                        decided = true;
                    }

                    var up = centre + reach;
                    var down = centre - reach;
                    y = preferUp || down < floor ? up : down;
                    moved = true;
                }

                if (!moved) return y;
            }

            return y;
        }

        /// <summary>
        /// Which of a set of markers (positions ascending) to show so none comes closer than <paramref name="minGap"/> to
        /// the one above it: the top marker always shows (unless it is below <paramref name="floor"/>), then going down
        /// each marker shows if it keeps the gap to the last one shown and is not below the floor.
        /// </summary>
        public static bool[] Thin(IReadOnlyList<double> positions, double minGap, double floor)
        {
            if (positions == null) throw new ArgumentNullException(nameof(positions));
            var show = new bool[positions.Count];
            var lastShown = double.PositiveInfinity;
            for (var i = positions.Count - 1; i >= 0; i--)
            {
                var p = positions[i];
                if (p < floor) continue;
                if (lastShown - p < minGap) continue;
                show[i] = true;
                lastShown = p;
            }

            return show;
        }
    }
}
