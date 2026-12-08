using System;

namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>Settings for the knock-back / knockdown decision of a charging horse against a man on foot.</summary>
    public struct KnockTuning
    {
        /// <summary>Half-angle of the cone (degrees, around the horse's heading) inside which a hit pushes a man back.</summary>
        public float PushAngleDeg;

        /// <summary>Knockdown strength; 1 is the game's own rule.</summary>
        public float Strength;

        /// <summary>Weight and speed decide the push-back cone and the knockdown.</summary>
        public bool WeightAndSpeed;

        /// <summary>Weight (horse + horse armour + rider's armour, kg) of the reference rider.</summary>
        public float RefWeightKg;

        /// <summary>Speed (m/s) of the reference rider.</summary>
        public float RefSpeed;

        /// <summary>Extra push-back degrees per unit of momentum above the reference rider's.</summary>
        public float AngleGainDeg;

        /// <summary>Widest push-back half-angle a heavy, fast rider can reach (degrees).</summary>
        public float MaxAngleDeg;

        /// <summary>Momentum (relative to the reference rider) needed to bowl a man over.</summary>
        public float KnockdownMomentum;
    }

    /// <summary>
    /// Knock-back ("push aside") and knockdown of men on foot by charging horses.
    ///
    /// The game pushes a man back when the line from the contact point to him lies within acos(0.7) ≈ 45.6° of the
    /// horse's heading, and knocks him down when he was pushed back and the blow's damage reaches
    /// health × max(0, knockdown resistance − charge penetration). This class widens the cone, scales the knockdown
    /// with a strength setting and, with "weight and speed", replaces the damage test by a momentum test
    /// (weight × speed relative to a reference rider). Charge damage itself is never changed here.
    /// </summary>
    public static class ChargeKnock
    {
        /// <summary>The game's push-back threshold on the contact cosine.</summary>
        public const float VanillaPushDot = 0.7f;

        /// <summary>The game's push-back half-angle in degrees (acos 0.7).</summary>
        public static readonly float VanillaPushAngleDeg = (float)(Math.Acos(VanillaPushDot) * 180.0 / Math.PI);

        /// <summary>Upper bound for any push-back half-angle; a hit from beside the contact point never pushes.</summary>
        public const float MaxPushAngleDeg = 89.9f;

        /// <summary>
        /// How squarely the horse hit: cosine between its heading and the line from the contact point to the
        /// victim, never below 0 (the game's own measure).
        /// </summary>
        public static float ContactDot(V2 victimPos, V2 contactPos, V2 heading)
        {
            var toVictim = (victimPos - contactPos).Normalized();
            return Math.Max(0f, V2.Dot(toVictim, heading));
        }

        /// <summary>Momentum of a rider relative to the reference rider: (weight / ref weight) × (speed / ref speed).</summary>
        public static float MomentumRatio(float weightKg, float speed, float refWeightKg, float refSpeed)
        {
            if (refWeightKg <= 0f || refSpeed <= 0f) return 1f;
            return Math.Max(0f, weightKg) / refWeightKg * (Math.Max(0f, speed) / refSpeed);
        }

        /// <summary>Push-back half-angle for this hit: the base angle, widened for riders heavier/faster than the reference.</summary>
        public static float PushAngleDeg(in KnockTuning t, float momentumRatio)
        {
            var angle = t.PushAngleDeg;
            if (t.WeightAndSpeed && momentumRatio > 1f)
            {
                var widened = Math.Min(t.MaxAngleDeg, angle + (momentumRatio - 1f) * t.AngleGainDeg);
                angle = Math.Max(angle, widened);
            }

            return Math.Max(0f, Math.Min(MaxPushAngleDeg, angle));
        }

        /// <summary>True if a contact with this squareness pushes the man back inside the given half-angle.</summary>
        public static bool PushesBack(float contactDot, float pushAngleDeg)
        {
            if (contactDot <= 0f) return false;
            var threshold = (float)Math.Cos(Math.Max(0f, Math.Min(MaxPushAngleDeg, pushAngleDeg)) * Math.PI / 180.0);
            return contactDot >= threshold;
        }

        /// <summary>
        /// The game's knockdown rule with a strength factor on the damage: damage × strength ≥
        /// health × max(0, resistance − penetration). Strength 1 reproduces the game exactly.
        /// </summary>
        public static bool KnocksDownByDamage(float damage, float healthLimit, float resistance, float penetration, float strength)
        {
            return damage * Math.Max(0f, strength) >= healthLimit * Math.Max(0f, resistance - penetration);
        }

        /// <summary>
        /// Weight-and-speed knockdown: momentum × squareness × strength must reach the knockdown momentum, raised by
        /// the man's resistance left after the charge's penetration (1 + max(0, resistance − penetration)).
        /// A heavy horse bowls men over even when slowed; a light one only when fast.
        /// </summary>
        public static bool KnocksDownByMomentum(float momentumRatio, float contactDot, float strength, float knockdownMomentum,
            float resistance, float penetration)
        {
            var push = Math.Max(0f, momentumRatio) * Math.Max(0f, contactDot) * Math.Max(0f, strength);
            var need = Math.Max(0f, knockdownMomentum) * (1f + Math.Max(0f, resistance - penetration));
            return push > 0f && push >= need;
        }
    }
}
