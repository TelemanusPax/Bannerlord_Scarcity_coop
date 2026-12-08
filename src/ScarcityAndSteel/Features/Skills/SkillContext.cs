using System;
using TaleWorlds.CampaignSystem;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Per-thread call context for the skill models. Some model methods do not receive the hero they are computing
    /// for (CalculateLearningRate gets only attributes, focus and skill value), so the calling vanilla method is
    /// patched to note the hero here for the duration of the call. Patches restore the previous value in a
    /// finalizer, so nesting and exceptions are safe.
    /// </summary>
    internal static class SkillContext
    {
        [ThreadStatic] private static Hero _learningHero;
        [ThreadStatic] private static int _levelGrantDepth;

        /// <summary>The hero whose learning rate is being computed (GetFocusFactor, character screen), or null.</summary>
        public static Hero LearningHero
        {
            get => _learningHero;
            set => _learningHero = value;
        }

        /// <summary>True inside HeroDeveloper.ChangeSkillLevel ("+N levels" grants): such XP is never boosted.</summary>
        public static bool InLevelGrant => _levelGrantDepth > 0;

        public static void EnterLevelGrant() => _levelGrantDepth++;

        public static void ExitLevelGrant()
        {
            if (_levelGrantDepth > 0) _levelGrantDepth--;
        }
    }
}
