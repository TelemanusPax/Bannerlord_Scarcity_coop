using System;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// The skill XP curve. Vanilla (v1.5.7, DefaultCharacterDevelopmentModel.InitializeXpRequiredForSkillLevel) builds a
    /// table for levels 1..1024: level 1 needs 30 XP and the step to the next level grows by 10 + level each time.
    /// Its closed form is <see cref="Formula"/>. Past level 1024 the game simply repeats the level-1024 value, so this
    /// class continues the same polynomial (scaled like the game's table, e.g. by 0.3 in fast-levelling campaigns).
    /// XP values are Int32 in the game; the polynomial stays below Int32.MaxValue up to level
    /// <see cref="HighestRepresentableLevel"/> (2334), which is why the maximum level setting stops there.
    /// </summary>
    public static class SkillXpCurve
    {
        /// <summary>Levels covered by the game's own XP table.</summary>
        public const int VanillaTableLevels = 1024;

        /// <summary>Highest level whose cumulative XP still fits into an Int32.</summary>
        public const int HighestRepresentableLevel = 2334;

        /// <summary>Vanilla's fast-levelling factor (Campaign option "Fast" acceleration).</summary>
        public const float FastModeFactor = 0.3f;

        /// <summary>
        /// Cumulative XP needed to reach <paramref name="level"/> on the normal-speed curve:
        /// 30 + 30n + 5n(n+1) + n(n+1)(n+2)/6 with n = level - 1. Exact for every level (no table limit).
        /// </summary>
        public static long Formula(int level)
        {
            if (level <= 0) return 0;
            long n = level - 1;
            return 30 + 30 * n + 5 * n * (n + 1) + n * (n + 1) * (n + 2) / 6;
        }

        /// <summary>
        /// What the unmodified game returns from GetXpRequiredForSkillLevel: the table value (level clamped to 1..1024),
        /// multiplied by 0.3 in float and truncated when the campaign uses fast levelling.
        /// </summary>
        public static int VanillaTable(int level, bool fastMode)
        {
            if (level <= 0) return 0;
            if (level > VanillaTableLevels) level = VanillaTableLevels;
            var value = (int)Formula(level);
            return fastMode ? (int)(float)((float)value * FastModeFactor) : value;
        }

        /// <summary>
        /// Continues the curve past level 1024 from the game's actual value at 1024 (<paramref name="valueAt1024"/>,
        /// which already includes fast mode or another mod's scaling). The increments follow <see cref="Formula"/>,
        /// scaled by the same ratio, so the curve has no step at 1024. Levels above 2334 return the 2334 value.
        /// </summary>
        public static int Continue(int level, int valueAt1024)
        {
            if (level <= VanillaTableLevels) throw new ArgumentOutOfRangeException(nameof(level), "Only levels above 1024 are continued.");
            if (level > HighestRepresentableLevel) level = HighestRepresentableLevel;
            var factor = ScaleOf(valueAt1024);
            var value = valueAt1024 + (Formula(level) - Formula(VanillaTableLevels)) * factor;
            if (value >= int.MaxValue) return int.MaxValue;
            if (value <= valueAt1024) return valueAt1024;
            return (int)Math.Round(value, MidpointRounding.AwayFromZero);
        }

        /// <summary>Scale of the game's table relative to the normal-speed curve (1 normally, 0.3 in fast mode).</summary>
        public static double ScaleOf(int valueAt1024)
        {
            if (valueAt1024 <= 0) return 1d;
            return valueAt1024 / (double)Formula(VanillaTableLevels);
        }

        /// <summary>
        /// The full curve as the mod serves it: the vanilla table up to 1024, the continuation above.
        /// Convenience for callers without a game model (tests, UI previews).
        /// </summary>
        public static int XpRequired(int level, bool fastMode)
        {
            if (level <= VanillaTableLevels) return VanillaTable(level, fastMode);
            return Continue(level, VanillaTable(VanillaTableLevels, fastMode));
        }

        /// <summary>Clamps a configured maximum level to what the game can represent (1..2334).</summary>
        public static int EffectiveMaxLevel(int configured)
        {
            if (configured < 1) return 1;
            return configured > HighestRepresentableLevel ? HighestRepresentableLevel : configured;
        }

        /// <summary>
        /// Levels gained from <paramref name="currentLevel"/> with <paramref name="xp"/> cumulative XP: every level whose
        /// requirement is met, without passing <paramref name="maxLevel"/>. Same rule as the game's GetSkillLevelChange
        /// (which stops at 1023), with a configurable ceiling.
        /// </summary>
        public static int LevelsGained(int currentLevel, double xp, int maxLevel, Func<int, double> xpRequired)
        {
            if (xpRequired == null) throw new ArgumentNullException(nameof(xpRequired));
            var level = currentLevel < 0 ? 0 : currentLevel;
            var gained = 0;
            while (level < maxLevel && xp >= xpRequired(level + 1))
            {
                level++;
                gained++;
            }

            return gained;
        }
    }
}
