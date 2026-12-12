using System;

namespace ScarcityAndSteel.Core.Armour
{
    /// <summary>Armour values of one troop by body part: the sums over everything it wears.</summary>
    public struct PartArmour
    {
        public double Head;
        public double Body;
        public double Arms;
        public double Legs;

        public PartArmour(double head, double body, double arms, double legs)
        {
            Head = head;
            Body = body;
            Arms = arms;
            Legs = legs;
        }
    }

    /// <summary>
    /// Auto-resolve weight of the armour curve (DECISIONS AT33). The game's battle simulation ignores armour: a
    /// troop's chance to fall from a simulated hit depends on the troops' tiers only, so the curve that makes good
    /// armour much stronger in real battles changed nothing in auto-resolve. The simulated damage a troop takes is
    /// multiplied by
    ///
    ///   factor = (damage of a typical hit against its armour now / against its vanilla armour) ^ strength,
    ///
    /// kept between <see cref="MinimumFactor"/> and 1. A typical hit is <see cref="ReferenceMagnitude"/> of cut or
    /// pierce damage (equally likely) on the head, body, arms or legs in the <see cref="HeadShare"/> ...
    /// <see cref="LegShare"/> proportions, through the game's absorption formula (<see cref="ArmourAbsorption"/>).
    /// Strength 1 carries the whole real-battle reduction over, 0 none. Troops in clothing keep factor 1; the better
    /// the armour, the bigger the curve's boost and the smaller the factor. Only the machine that simulates battles
    /// uses it (single player, or the Coop server), so Math.Pow is fine here.
    /// </summary>
    public static class AutoResolveArmour
    {
        /// <summary>Magnitude of the typical hit: a solid sword cut or spear thrust of an average soldier.</summary>
        public const double ReferenceMagnitude = 75;

        public const double HeadShare = 0.15;
        public const double BodyShare = 0.55;
        public const double ArmShare = 0.15;
        public const double LegShare = 0.15;

        /// <summary>The factor never drops below this, whatever the armour or the strength.</summary>
        public const double MinimumFactor = 0.25;

        /// <summary>Expected damage of one typical hit against these armour values.</summary>
        public static double ExpectedHitDamage(PartArmour armour)
        {
            return HeadShare * PartDamage(armour.Head) + BodyShare * PartDamage(armour.Body) + ArmShare * PartDamage(armour.Arms) +
                   LegShare * PartDamage(armour.Legs);
        }

        /// <summary>
        /// Factor on the simulated damage taken by a troop that wears <paramref name="now"/> and would wear
        /// <paramref name="vanilla"/> without the armour curve. 1 when the armour is unchanged or the strength is 0 or
        /// invalid; never above 1 and never below <see cref="MinimumFactor"/>.
        /// </summary>
        public static double DamageFactor(PartArmour vanilla, PartArmour now, double strength)
        {
            if (double.IsNaN(strength) || double.IsInfinity(strength) || strength <= 0) return 1;
            var before = ExpectedHitDamage(vanilla);
            var after = ExpectedHitDamage(now);
            if (!(before > 0) || !(after < before)) return 1;
            var factor = after <= 0 ? 0 : Math.Pow(after / before, strength);
            if (double.IsNaN(factor)) return 1;
            return factor < MinimumFactor ? MinimumFactor : factor > 1 ? 1 : factor;
        }

        private static double PartDamage(double armour)
        {
            if (double.IsNaN(armour) || armour < 0) armour = 0;
            return 0.5 * (ArmourAbsorption.RawDamage(DamageKind.Cut, ReferenceMagnitude, armour) +
                          ArmourAbsorption.RawDamage(DamageKind.Pierce, ReferenceMagnitude, armour));
        }
    }
}
