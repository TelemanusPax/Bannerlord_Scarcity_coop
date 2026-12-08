using System;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>Where the horse came from, seen from the man it hit.</summary>
    public enum HitSide
    {
        Front = 0,
        Side = 1,
        Rear = 2,
    }

    /// <summary>Settings for "charge fear".</summary>
    public struct FearTuning
    {
        /// <summary>Chance for a recruit (tier 1 or lower) knocked down from the front.</summary>
        public float RecruitChance;

        /// <summary>Chance for a veteran (tier 6 or higher) knocked down from the front.</summary>
        public float VeteranChance;

        /// <summary>Multiplier for hits from the side.</summary>
        public float SideMult;

        /// <summary>Multiplier for hits from behind.</summary>
        public float RearMult;

        /// <summary>Multiplier when the man stands in a shield wall or a square.</summary>
        public float FormationMult;

        /// <summary>Multiplier when the man was only pushed back, not knocked down.</summary>
        public float PushOnlyMult;
    }

    /// <summary>
    /// Charge fear (experimental): a man on foot knocked down or pushed back by a charging horse may panic briefly.
    /// The chance falls from recruits to veterans, rises for side and rear hits, falls in shield walls and squares.
    /// Morale is never touched; the game side only makes the man run for a few seconds.
    /// </summary>
    public static class ChargeFear
    {
        /// <summary>Troop tier treated as a raw recruit (the game's tier 1 troops).</summary>
        public const int RecruitTier = 1;

        /// <summary>Troop tier treated as a veteran (the game's tier 6 troops).</summary>
        public const int VeteranTier = 6;

        /// <summary>Side of a hit from the cosine between the man's facing and the direction to the horse:
        /// within 60° of the facing is the front, within 60° of the back is the rear, the rest is the side.</summary>
        public static HitSide SideOf(float facingDotToHorse)
        {
            if (facingDotToHorse >= 0.5f) return HitSide.Front;
            if (facingDotToHorse <= -0.5f) return HitSide.Rear;
            return HitSide.Side;
        }

        /// <summary>Base chance by tier: the recruit chance at tier 1 or below, the veteran chance from tier 6, linear between.</summary>
        public static float TierChance(int tier, float recruitChance, float veteranChance)
        {
            if (tier <= RecruitTier) return recruitChance;
            if (tier >= VeteranTier) return veteranChance;
            var t = (tier - RecruitTier) / (float)(VeteranTier - RecruitTier);
            return recruitChance + (veteranChance - recruitChance) * t;
        }

        /// <summary>Chance (0..1) that the man panics.</summary>
        public static float Chance(int tier, HitSide side, bool inShieldWallOrSquare, bool knockedDown, in FearTuning t)
        {
            var chance = TierChance(tier, t.RecruitChance, t.VeteranChance);
            if (side == HitSide.Side) chance *= t.SideMult;
            else if (side == HitSide.Rear) chance *= t.RearMult;
            if (inShieldWallOrSquare) chance *= t.FormationMult;
            if (!knockedDown) chance *= t.PushOnlyMult;
            return Clamp01(chance);
        }

        /// <summary>Panic duration from a uniform random number in [0, 1).</summary>
        public static float Duration(float random01, float minSeconds, float maxSeconds)
        {
            if (maxSeconds < minSeconds)
            {
                var swap = minSeconds;
                minSeconds = maxSeconds;
                maxSeconds = swap;
            }

            return Math.Max(0f, minSeconds + (maxSeconds - minSeconds) * Clamp01(random01));
        }

        /// <summary>Who can panic: a man on foot, not a lord or hero, not controlled by a player.</summary>
        public static bool CanPanic(bool isHuman, bool isMounted, bool isHero, bool isPlayerControlled)
        {
            return isHuman && !isMounted && !isHero && !isPlayerControlled;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
