using System;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// Small, pure rules shared by the skill models: the XP multiplier for the player, companions and family, and the
    /// "no learning-rate decay" adjustment. Kept here so they are unit-tested and identical on every machine.
    /// </summary>
    public static class SkillXpRules
    {
        /// <summary>
        /// Skill XP multiplier for a hero. Player-like heroes (player, companions, family) get the configured boost on
        /// top of whatever the game (or another mod) already applies; everyone else keeps the base value. Level grants
        /// (character creation, education, cheats: "+N levels") are not XP gains and are never boosted.
        /// </summary>
        public static float Multiplier(float baseMultiplier, bool isPlayerLike, bool boostEnabled, double boost, bool isLevelGrant)
        {
            if (!isPlayerLike || !boostEnabled || isLevelGrant) return baseMultiplier;
            if (double.IsNaN(boost) || double.IsInfinity(boost) || boost <= 0) return baseMultiplier;
            return (float)(baseMultiplier * boost);
        }

        /// <summary>
        /// The extra skill XP multiplier for companions and family (1.5.0, DECISIONS SK41), applied on top of
        /// <see cref="Multiplier"/>: the player clan's heroes other than the human players. Level grants are never
        /// boosted; a value that is not a positive number leaves the multiplier as it is.
        /// </summary>
        public static float CompanionAndFamilyMultiplier(float multiplier, bool isCompanionOrFamily, bool enabled, double extra,
            bool isLevelGrant)
        {
            if (!isCompanionOrFamily || !enabled || isLevelGrant) return multiplier;
            if (double.IsNaN(extra) || double.IsInfinity(extra) || extra <= 0) return multiplier;
            return (float)(multiplier * extra);
        }

        /// <summary>
        /// The skill XP multiplier of companions and family who take their perks by themselves: <paramref name="percent"/> %
        /// of <paramref name="multiplier"/> (DECISIONS SK45). Level grants are left alone, like by the multipliers above.
        /// </summary>
        public static float AutoPerkMultiplier(float multiplier, bool applies, int percent, bool isLevelGrant)
            => !applies || isLevelGrant ? multiplier : (float)(multiplier * Share(percent));

        /// <summary>Their part of an XP award (victories, tournaments), rounded; at least 1 of an award that isn't empty.</summary>
        public static long AutoPerkAward(long xp, bool applies, int percent)
            => !applies || xp <= 0 ? xp : Math.Max(1, (long)Math.Round(xp * Share(percent), MidpointRounding.AwayFromZero));

        /// <summary>
        /// The share of the configured skill XP the whole player clan earns (SK48), the players' own characters included,
        /// on top of everything above. Level grants are left alone.
        /// </summary>
        public static float ClanMultiplier(float multiplier, int percent, bool isLevelGrant)
            => isLevelGrant ? multiplier : (float)(multiplier * Share(percent));

        /// <summary>The same share of an XP award, rounded; at least 1 of an award that isn't empty.</summary>
        public static long ClanAward(long xp, int percent)
            => xp <= 0 ? xp : Math.Max(1, (long)Math.Round(xp * Share(percent), MidpointRounding.AwayFromZero));

        /// <summary>
        /// The skill XP multiplier of an AI lord who learns like the players (SK49): <paramref name="percent"/> % of the
        /// multiplier configured for a player's character. Level grants are left alone.
        /// </summary>
        public static float LordMultiplier(float baseMultiplier, bool boostEnabled, double boost, int percent, bool isLevelGrant)
        {
            if (isLevelGrant) return baseMultiplier;
            var full = Multiplier(baseMultiplier, true, boostEnabled, boost, false);
            return (float)(full * Math.Max(0, Math.Min(200, percent)) / 100.0);
        }

        private static double Share(int percent) => Math.Max(0, Math.Min(100, percent)) / 100.0;

        /// <summary>Vanilla's base learning rate (before attributes, focus and the learning limit).</summary>
        public const float VanillaBaseLearningRate = 1.25f;

        /// <summary>
        /// The learning rate of player-like heroes with the skill tree's flat rate: the configured value whatever their
        /// attributes, focus or skill level (so no learning limit either). A value that is not a positive number falls
        /// back to vanilla's base rate rather than stopping all learning.
        /// </summary>
        public static float FlatLearningRate(double configured)
        {
            if (double.IsNaN(configured) || double.IsInfinity(configured) || configured <= 0) return VanillaBaseLearningRate;
            return (float)configured;
        }

        /// <summary>
        /// The skill value to hand to the game's learning-rate formula so that it never applies the penalty for being
        /// over the learning limit. In v1.5.7 the skill value is used ONLY for that penalty (rate falls by 0.1 x base
        /// per point over the limit until it reaches zero), so clamping it to the limit keeps the full rate at every
        /// level while attributes and focus still count. Uses the floor of the limit so the game's own rounding of the
        /// limit can never put the value above it.
        /// </summary>
        public static int SkillValueWithoutDecay(int skillValue, float learningLimit)
        {
            if (float.IsNaN(learningLimit) || learningLimit < 0) return skillValue < 0 ? skillValue : 0;
            var limit = (int)Math.Floor(learningLimit);
            return skillValue > limit ? limit : skillValue;
        }

        /// <summary>
        /// Reference model of the v1.5.7 learning rate (DefaultCharacterDevelopmentModel.CalculateLearningRate): base
        /// 1.25, factor +0.4 x average attribute, factor +1 x focus, and past the learning limit a factor of
        /// -1 - 0.1 x (skill - limit); never below zero. The game itself always calls its real model; this exists so
        /// tests can show what the decay looks like and that the clamp removes it.
        /// </summary>
        public static double ReferenceLearningRate(double averageAttribute, int focus, int skillValue, int learningLimit)
        {
            var factors = 0.4 * averageAttribute + focus;
            if (skillValue > learningLimit) factors += -1 - 0.1 * (skillValue - learningLimit);
            var rate = 1.25 * (1 + factors);
            return rate > 0 ? rate : 0;
        }

        /// <summary>Reference v1.5.7 learning limit: max(0, (average attribute - 1) x 10) + 30 x focus.</summary>
        public static double ReferenceLearningLimit(double averageAttribute, int focus)
        {
            var fromAttributes = (averageAttribute - 1) * 10;
            var limit = (fromAttributes > 0 ? fromAttributes : 0) + 30 * focus;
            return limit > 0 ? limit : 0;
        }
    }
}
