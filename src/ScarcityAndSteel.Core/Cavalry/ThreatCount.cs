using System;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>
    /// Counts enemy riders near a point from positions read once per cavalry update (DECISIONS PF3). The game answers
    /// nearby-soldier searches up to 15 m from its proximity map; the cycle charge's threat check looks 35 m around a
    /// formation, which made each search walk every soldier on the field with an engine call per soldier. Gathering the
    /// riders once per update and counting from the arrays keeps the answer the same at a fraction of the cost.
    /// </summary>
    public static class ThreatCount
    {
        /// <summary>
        /// The riders within <paramref name="radius"/> of (<paramref name="x"/>, <paramref name="y"/>) whose team index
        /// <paramref name="isEnemy"/> marks, up to <paramref name="stopAt"/>. Team indexes outside the table never count.
        /// </summary>
        public static int CountWithin(float[] xs, float[] ys, int[] teams, int count, bool[] isEnemy, float x, float y,
            float radius, int stopAt)
        {
            if (xs == null || ys == null || teams == null || isEnemy == null || radius <= 0f || stopAt <= 0) return 0;
            var radiusSq = radius * radius;
            var found = 0;
            var n = Math.Min(count, Math.Min(xs.Length, Math.Min(ys.Length, teams.Length)));
            for (var i = 0; i < n; i++)
            {
                var team = teams[i];
                if (team < 0 || team >= isEnemy.Length || !isEnemy[team]) continue;
                var dx = xs[i] - x;
                var dy = ys[i] - y;
                if (dx * dx + dy * dy > radiusSq) continue;
                if (++found >= stopAt) break;
            }

            return found;
        }
    }
}
