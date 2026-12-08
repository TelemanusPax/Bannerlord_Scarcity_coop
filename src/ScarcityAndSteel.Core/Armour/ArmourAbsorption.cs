using System;

namespace ScarcityAndSteel.Core.Armour
{
    /// <summary>Damage types in the order of the game's DamageTypes enum (Cut = 0, Pierce = 1, Blunt = 2).</summary>
    public enum DamageKind
    {
        Cut = 0,
        Pierce = 1,
        Blunt = 2
    }

    /// <summary>
    /// The game's armour absorption formula (DefaultStrikeMagnitudeModel.ComputeRawDamage, v1.5.7), reproduced so the
    /// effect of the armour curve can be checked in unit tests and documented. The mod does not change the formula;
    /// it only raises the armour values that go into it.
    ///
    ///   share  = 50 / (50 + armour)
    ///   m      = magnitude * share
    ///   raw    = blunt * m + (1 - blunt) * max(0, m - armour * k)
    ///   blunt  = 0.1 (cut), 0.25 (pierce), 0.6 (blunt);  k = 0.5 (cut), 0.33 (pierce), 0.2 (blunt)
    ///
    /// The result is the damage of one hit before body-part multipliers and perks.
    /// </summary>
    public static class ArmourAbsorption
    {
        public static double BluntFactor(DamageKind kind)
        {
            switch (kind)
            {
                case DamageKind.Cut: return 0.1;
                case DamageKind.Pierce: return 0.25;
                case DamageKind.Blunt: return 0.6;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static double PenetrationFactor(DamageKind kind)
        {
            switch (kind)
            {
                case DamageKind.Cut: return 0.5;
                case DamageKind.Pierce: return 0.33;
                case DamageKind.Blunt: return 0.2;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>Damage of one hit of the given magnitude against the given armour value.</summary>
        public static double RawDamage(DamageKind kind, double magnitude, double armour, double absorbedDamageRatio = 1)
        {
            if (magnitude <= 0) return 0;
            if (armour < 0) armour = 0;
            var blunt = BluntFactor(kind);
            var m = magnitude * (50 / (50 + armour));
            var penetrating = m - armour * PenetrationFactor(kind);
            if (penetrating < 0) penetrating = 0;
            return (blunt * m + (1 - blunt) * penetrating) * absorbedDamageRatio;
        }

        /// <summary>Number of identical hits needed to take <paramref name="hitPoints"/> (int.MaxValue if none hurt).</summary>
        public static int HitsToKill(DamageKind kind, double magnitude, double armour, double hitPoints)
        {
            var perHit = RawDamage(kind, magnitude, armour);
            if (perHit <= 0) return int.MaxValue;
            var hits = Math.Ceiling(hitPoints / perHit - 1e-9);
            return hits >= int.MaxValue ? int.MaxValue : (int)Math.Max(1, hits);
        }
    }
}
