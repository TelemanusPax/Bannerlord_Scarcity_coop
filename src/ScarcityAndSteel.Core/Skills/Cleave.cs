using System;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// The player's cleave: a master of the two-handed polearm (Polearm skill above a threshold) or of two-handed
    /// weapons (Two Handed skill above a threshold) swings through the first man and on into the next.
    ///
    /// The game carries a swing on to another man only while it has momentum left (it starts at 1, and a swing with
    /// less than 0.25 left stops). Vanilla gives momentum after a hit only to two-handed axes and maces (half of it,
    /// less what the armour absorbed); everything else stops at the first man. The cleave keeps a share of the
    /// momentum after each man, so the next man is hit with that share of the force, until the swing has gone
    /// through the most men allowed or the momentum falls below the game's cut-off.
    /// </summary>
    public static class Cleave
    {
        /// <summary>The game's cut-off: a swing with less momentum left stops.</summary>
        public const float MinMomentum = 0.25f;

        /// <summary>Lowest force kept: never less than the game's own carry-on (half the momentum).</summary>
        public const float MinForceKept = 0.5f;

        /// <summary>Highest force kept.</summary>
        public const float MaxForceKept = 0.95f;

        /// <summary>
        /// The weapon and the skill allow cleaving: a two-handed polearm with Polearm above its threshold, or a
        /// weapon of the Two Handed skill with Two Handed above its threshold.
        /// </summary>
        public static bool SkillQualifies(bool isTwoHandedPolearm, bool usesTwoHandedSkill, int polearmSkill, int twoHandedSkill,
            int polearmAbove, int twoHandedAbove)
        {
            return (isTwoHandedPolearm && polearmSkill > polearmAbove) || (usesTwoHandedSkill && twoHandedSkill > twoHandedAbove);
        }

        /// <summary>The force-kept setting within its bounds.</summary>
        public static float ForceKept(float setting) =>
            float.IsNaN(setting) ? MinForceKept : Math.Max(MinForceKept, Math.Min(MaxForceKept, setting));

        /// <summary>
        /// How many men this swing went through before the current one (0 for the first man), read from the momentum
        /// the cleave left it (each man keeps <paramref name="forceKept"/> of it).
        /// </summary>
        public static int MenBefore(float momentumBefore, float forceKept)
        {
            var keep = ForceKept(forceKept);
            if (momentumBefore >= 0.999f) return 0;
            if (momentumBefore <= 0f) return int.MaxValue;
            var n = Math.Log(momentumBefore) / Math.Log(keep);
            return n <= 0 ? 0 : (int)Math.Round(n);
        }

        /// <summary>
        /// Momentum the swing keeps after hitting a man. While the swing may go on to another man (fewer than
        /// <paramref name="maxMen"/> hit so far) it keeps <paramref name="forceKept"/> of what it had, if that stays at
        /// or above the game's cut-off; otherwise the game's own value. Never less than the game's own value.
        /// </summary>
        public static float RemainingMomentum(float momentumBefore, float vanillaRemaining, float forceKept, int maxMen)
        {
            if (maxMen < 2 || momentumBefore <= 0f) return vanillaRemaining;
            var keep = ForceKept(forceKept);
            var menSoFar = MenBefore(momentumBefore, keep) + 1;
            if (menSoFar >= maxMen) return vanillaRemaining;
            var kept = momentumBefore * keep;
            if (kept < MinMomentum) return vanillaRemaining;
            return Math.Max(vanillaRemaining, kept);
        }
    }
}
