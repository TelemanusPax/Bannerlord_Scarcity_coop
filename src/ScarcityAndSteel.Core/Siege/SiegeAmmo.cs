using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Siege
{
    /// <summary>
    /// The defenders' ammunition in a siege assault (DECISIONS SG7): a multiplier set by the walls' level, the
    /// ammunition a stone pile or siege engine starts with, and how a soldier's arrows, bolts and throwing weapons are
    /// topped up from the extra supply. Pure, deterministic functions: every machine of a co-op battle reaches the same
    /// numbers from the same scene and settings.
    /// </summary>
    public static class SiegeAmmo
    {
        /// <summary>Most ammunition a stone pile or siege engine is given, whatever the settings.</summary>
        public const int MaxMachineAmmo = 999;

        /// <summary>Highest multiplier a setting can ask for.</summary>
        public const double MaxMultiplier = 50;

        /// <summary>
        /// The walls' level a siege scene was opened with: the game names it in the scene's levels as "level_1" to
        /// "level_3" (the campaign adds " siege", custom battles likewise). 0 when there is none.
        /// </summary>
        public static int WallLevel(string sceneLevels)
        {
            if (string.IsNullOrEmpty(sceneLevels)) return 0;
            const string tag = "level_";
            var best = 0;
            var i = sceneLevels.IndexOf(tag, StringComparison.OrdinalIgnoreCase);
            while (i >= 0)
            {
                var digit = i + tag.Length;
                var end = digit;
                while (end < sceneLevels.Length && char.IsDigit(sceneLevels[end])) end++;
                if (end > digit && end - digit <= 2) best = Math.Max(best, int.Parse(sceneLevels.Substring(digit, end - digit)));
                i = sceneLevels.IndexOf(tag, digit, StringComparison.OrdinalIgnoreCase);
            }

            return best;
        }

        /// <summary>
        /// The multiplier for a wall level: level 1 gets <paramref name="level1"/>, level 3 (and above)
        /// <paramref name="level3"/>, level 2 halfway between. An unknown level (0) counts as level 1.
        /// </summary>
        public static double Multiplier(int wallLevel, double level1, double level3)
        {
            var low = Clean(level1);
            var high = Clean(level3);
            var level = Math.Max(1, Math.Min(3, wallLevel));
            return low + (high - low) * (level - 1) / 2.0;
        }

        /// <summary>
        /// The ammunition a stone pile or siege engine that starts with <paramref name="startingAmmo"/> gets: rounded,
        /// never less than it had, at most <see cref="MaxMachineAmmo"/> (unless it had more already).
        /// </summary>
        public static int MachineAmmo(int startingAmmo, double multiplier)
        {
            if (startingAmmo <= 0) return startingAmmo;
            var raised = Math.Round(startingAmmo * Clean(multiplier), MidpointRounding.AwayFromZero);
            return Math.Max(startingAmmo, (int)Math.Min(MaxMachineAmmo, raised));
        }

        /// <summary>
        /// The extra items a soldier's stack (a quiver, a bag of bolts, a stack of javelins) of <paramref name="maxAmount"/>
        /// gets over the battle: (multiplier - 1) full stacks, rounded, so the soldier has the multiplier's worth in all.
        /// </summary>
        public static int ExtraSupply(int maxAmount, double multiplier)
        {
            if (maxAmount <= 0) return 0;
            var extra = Math.Round((Clean(multiplier) - 1) * maxAmount, MidpointRounding.AwayFromZero);
            return (int)Math.Min(short.MaxValue, extra);
        }

        /// <summary>
        /// How many items to put back into a stack holding <paramref name="amount"/> of <paramref name="maxAmount"/>,
        /// with <paramref name="supplyLeft"/> extra items left: none until it is down to a third of a full stack (one
        /// item for stacks of two to five, empty for a stack of one), then as many as fill it.
        /// </summary>
        public static int TopUp(int amount, int maxAmount, int supplyLeft)
        {
            if (maxAmount <= 0 || supplyLeft <= 0 || amount < 0 || amount > TopUpBelow(maxAmount)) return 0;
            return Math.Min(maxAmount - amount, supplyLeft);
        }

        /// <summary>A stack is topped up once it holds this many items or fewer.</summary>
        public static int TopUpBelow(int maxAmount)
        {
            if (maxAmount <= 1) return 0;
            return Math.Max(1, maxAmount / 3);
        }

        private static double Clean(double multiplier)
        {
            if (double.IsNaN(multiplier) || double.IsInfinity(multiplier) || multiplier < 1) return 1;
            return Math.Min(multiplier, MaxMultiplier);
        }
    }

    /// <summary>
    /// Stones thrown by hand from the walls (DECISIONS SG8): the game hurts everyone within about a metre of where one
    /// lands. This keeps the men closest to that point: the one hit directly, if any, counts towards the limit.
    /// </summary>
    public static class HandStones
    {
        /// <summary>How many men in the splash, besides the one hit directly, a stone may still hurt.</summary>
        public static int SplashVictims(int maxHurt, bool hitSomeoneDirectly)
        {
            var most = Math.Max(1, maxHurt);
            return hitSomeoneDirectly ? most - 1 : most;
        }

        /// <summary>
        /// Keeps the <paramref name="keep"/> items of <paramref name="items"/> with the smallest
        /// <paramref name="distance"/>, in order of distance (ties keep their order), and returns how many were removed.
        /// </summary>
        public static int KeepClosest<T>(List<T> items, Func<T, float> distance, int keep)
        {
            if (items == null || keep < 0 || items.Count <= keep) return 0;
            var ranked = new List<KeyValuePair<float, int>>(items.Count);
            for (var i = 0; i < items.Count; i++) ranked.Add(new KeyValuePair<float, int>(distance(items[i]), i));
            ranked.Sort((a, b) =>
            {
                var byDistance = a.Key.CompareTo(b.Key);
                return byDistance != 0 ? byDistance : a.Value.CompareTo(b.Value);
            });
            var kept = new List<T>(keep);
            for (var i = 0; i < keep; i++) kept.Add(items[ranked[i].Value]);
            var removed = items.Count - keep;
            items.Clear();
            items.AddRange(kept);
            return removed;
        }
    }
}
