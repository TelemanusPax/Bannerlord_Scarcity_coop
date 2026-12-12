namespace ScarcityAndSteel.Core.Armour
{
    /// <summary>The heavier thrown weapons that break shields faster (1.5.0, DECISIONS AT32).</summary>
    public enum HeavyThrowable
    {
        None = 0,

        /// <summary>A javelin or throwing spear (the game's javelin weapon class, thrown).</summary>
        Javelin = 1,

        /// <summary>A throwing axe (thrown).</summary>
        ThrowingAxe = 2,
    }

    /// <summary>
    /// Shield damage from heavy throwables: a thrown javelin or throwing axe that hits a shield does more damage to the
    /// shield, so a few of them break it. Throwing knives and stones, arrows, bolts and every melee hit are unchanged,
    /// and so is the damage that reaches the man behind the shield.
    /// </summary>
    public static class ShieldDamage
    {
        /// <summary>The multiplier on the damage a shield takes; 1 for anything that is not a heavy throwable.</summary>
        public static float Multiplier(HeavyThrowable kind, float javelinMult, float throwingAxeMult)
        {
            switch (kind)
            {
                case HeavyThrowable.Javelin:
                    return Clean(javelinMult);
                case HeavyThrowable.ThrowingAxe:
                    return Clean(throwingAxeMult);
                default:
                    return 1f;
            }
        }

        private static float Clean(float mult) => float.IsNaN(mult) || float.IsInfinity(mult) || mult < 0f ? 1f : mult;
    }
}
