using System;

namespace ScarcityAndSteel.Core.Siege
{
    /// <summary>
    /// How the besieged keep their gates shut and ladders off the walls (siege.watch.*, DECISIONS SG11, SG12). Pure functions.
    /// </summary>
    public static class SiegeWatchRules
    {
        /// <summary>Height counts this many times as much as distance: the way up or down a wall is long.</summary>
        public const double HeightWeight = 4;

        /// <summary>
        /// Men posted at a gate: the number set, but no more than one in ten of the defenders; twice as many once enemies are
        /// inside near it or it stands open, and three for every two enemies there if that is more, up to a third of the defenders.
        /// </summary>
        public static int Guards(int wanted, int defenders, bool alarm, int intruders)
        {
            var calm = Math.Max(0, Math.Min(wanted, Math.Max(0, defenders) / 10));
            if (!alarm) return calm;
            var all = Math.Max(0, defenders);
            var twice = Math.Min(Math.Max(calm, wanted) * 2, all / 2);
            return wanted <= 0 ? twice : Math.Max(twice, Math.Min((Math.Max(0, intruders) * 3 + 1) / 2, all / 3));
        }

        /// <summary>How far somebody has to go, roughly: the straight line with height counted several times.</summary>
        public static double Way(double dx, double dy, double dz) => Math.Sqrt(dx * dx + dy * dy) + HeightWeight * Math.Max(0, Math.Abs(dz) - 1);

        /// <summary>Speed at which a ladder is pushed off, as a multiple of the game's, within sane bounds.</summary>
        public static float PushSpeed(double setting) => double.IsNaN(setting) ? 1f : (float)Math.Max(1, Math.Min(4, setting));
    }
}
