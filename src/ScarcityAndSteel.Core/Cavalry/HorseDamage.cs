namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>What kind of hit a horse took, for "horse vulnerability".</summary>
    public enum HorseHitKind
    {
        Other = 0,

        /// <summary>Spear, pike or lance point: a polearm thrust (including couched lances and braced spears).</summary>
        PolearmPoint = 1,

        /// <summary>An arrow or a bolt.</summary>
        ArrowOrBolt = 2,

        /// <summary>A thrown javelin or throwing spear (since 1.5.0; in melee a javelin is a polearm already).</summary>
        Javelin = 3,
    }

    /// <summary>
    /// Horse vulnerability: horses take extra damage from spear, pike and lance points, from thrown javelins and from
    /// arrows and bolts. Swung polearms (glaive cuts), other thrown weapons (axes, knives, stones), swords and
    /// horse-on-horse collisions are unchanged.
    /// </summary>
    public static class HorseDamage
    {
        /// <summary>Classify a hit from what the game reports about the weapon and the strike.</summary>
        /// <param name="isMissile">The hit came from a missile.</param>
        /// <param name="isArrowOrBolt">The weapon (or the missile) is an arrow, a bolt, a bow or a crossbow.</param>
        /// <param name="isPolearm">The weapon class is a one-handed, two-handed or low-grip polearm.</param>
        /// <param name="isThrust">The strike is a thrust.</param>
        /// <param name="isPierce">The damage type is pierce.</param>
        /// <param name="isPassive">The attacker made a passive attack (couched lance, braced spear).</param>
        public static HorseHitKind Classify(bool isMissile, bool isArrowOrBolt, bool isPolearm, bool isThrust, bool isPierce, bool isPassive) =>
            Classify(isMissile, isArrowOrBolt, false, isPolearm, isThrust, isPierce, isPassive);

        /// <summary>Classify a hit, telling thrown javelins apart.</summary>
        /// <param name="isJavelin">The missile is a javelin or throwing spear (the game's javelin weapon class).</param>
        public static HorseHitKind Classify(bool isMissile, bool isArrowOrBolt, bool isJavelin, bool isPolearm, bool isThrust, bool isPierce,
            bool isPassive)
        {
            if (isMissile)
            {
                if (isArrowOrBolt) return HorseHitKind.ArrowOrBolt;
                return isJavelin ? HorseHitKind.Javelin : HorseHitKind.Other;
            }

            if (isPolearm && (isThrust || isPierce || isPassive)) return HorseHitKind.PolearmPoint;
            return HorseHitKind.Other;
        }

        /// <summary>Damage multiplier for the hit; 1 for anything that is not a horse.</summary>
        public static float Multiplier(bool victimIsMount, HorseHitKind kind, float polearmMult, float missileMult) =>
            Multiplier(victimIsMount, kind, polearmMult, missileMult, 1f);

        /// <summary>Damage multiplier for the hit, with the javelins' own multiplier; 1 for anything that is not a horse.</summary>
        public static float Multiplier(bool victimIsMount, HorseHitKind kind, float polearmMult, float missileMult, float javelinMult)
        {
            if (!victimIsMount) return 1f;
            switch (kind)
            {
                case HorseHitKind.PolearmPoint:
                    return polearmMult < 0f ? 0f : polearmMult;
                case HorseHitKind.ArrowOrBolt:
                    return missileMult < 0f ? 0f : missileMult;
                case HorseHitKind.Javelin:
                    return javelinMult < 0f ? 0f : javelinMult;
                default:
                    return 1f;
            }
        }
    }
}
