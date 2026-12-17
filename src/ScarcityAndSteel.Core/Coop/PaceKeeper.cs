using System;

namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>
    /// The speed of fast-forward in a co-op player's game (DECISIONS CO40). A player's calendar runs on its own and Coop
    /// corrects it by the server's: a little ahead it is slowed, about a second ahead it stands still until the server has
    /// caught up. When the server can't keep up with fast-forward, the player's map therefore runs for two seconds, stands
    /// for two, and so on. This finds the speed the server really has from the corrections themselves: what they take off
    /// the calendar lowers the player's speed, what they add raises it again, up to the speed that was asked for.
    /// </summary>
    public sealed class PaceKeeper
    {
        /// <summary>The campaign's normal speed. Below it, fast-forward would be none.</summary>
        public const double Lowest = 1;

        /// <summary>The part of the speed that is given up in a second in which the calendar stands still.</summary>
        private const double Gain = 1;

        public PaceKeeper(double full)
            : this(full, full)
        {
        }

        /// <param name="full">The speed that is asked for.</param>
        /// <param name="start">The speed to begin with: the one the server had until now is closer to what it can do than a higher one.</param>
        public PaceKeeper(double full, double start)
        {
            Full = full;
            Speed = Math.Max(Math.Min(Lowest, full), Math.Min(full, start));
        }

        /// <summary>The speed that was asked for, as a multiple of the normal one.</summary>
        public double Full { get; }

        /// <summary>The speed to run at.</summary>
        public double Speed { get; private set; }

        /// <summary>
        /// Takes in one frame: how long it was, the campaign time it would have added at this speed, and the campaign time
        /// it did add after Coop's correction. Returns the speed for the next frame.
        /// </summary>
        public double Frame(double seconds, double wanted, double passed)
        {
            if (seconds <= 0 || wanted <= 0 || Full <= Lowest) return Speed;
            var correction = Math.Max(-1, Math.Min(1, passed / wanted - 1));
            Speed = Math.Max(Lowest, Math.Min(Full, Speed * (1 + Gain * correction * Math.Min(seconds, 0.1))));
            return Speed;
        }
    }
}
