namespace ScarcityAndSteel.Core.Cavalry
{
    /// <summary>
    /// "Charge impact": galloping horses hit harder. The game's horse-charge blow magnitude is
    /// speed² × squareness × the horse's charge damage, so treating a galloping horse as <c>speedFactor</c> times
    /// faster multiplies the magnitude by speedFactor² (1.08 gives ×1.1664, "about 17 % more impact").
    /// Slow contacts are unchanged; the factor ramps in between the minimum speed and the gallop speed.
    /// </summary>
    public static class ChargeImpact
    {
        /// <summary>Speed factor at a horse speed: 1 up to <paramref name="minSpeed"/>, the full factor from
        /// <paramref name="gallopSpeed"/>, linear in between. Factors below 1 are treated as 1.</summary>
        public static float SpeedFactorAt(float speed, float fullFactor, float minSpeed, float gallopSpeed)
        {
            if (fullFactor <= 1f) return 1f;
            if (speed >= gallopSpeed) return fullFactor;
            if (speed <= minSpeed) return 1f;
            var t = (speed - minSpeed) / (gallopSpeed - minSpeed);
            return 1f + (fullFactor - 1f) * t;
        }

        /// <summary>Multiplier for the blow magnitude of a horse charge (magnitude grows with speed squared).</summary>
        public static float MagnitudeMultiplier(float speed, float fullFactor, float minSpeed, float gallopSpeed)
        {
            var f = SpeedFactorAt(speed, fullFactor, minSpeed, gallopSpeed);
            return f * f;
        }
    }
}
