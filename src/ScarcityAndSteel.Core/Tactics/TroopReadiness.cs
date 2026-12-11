using System;

namespace ScarcityAndSteel.Core.Tactics
{
    /// <summary>
    /// Whether a soldier is battle-ready, from the engine's AI state bits (the game's Agent.AIStateFlags): the alert state
    /// in the low two bits (3 = alarmed) and the AI pause bit (8). When a battle's deployment ends the game alerts and
    /// un-pauses every AI soldier in a formation; soldiers who missed that are not ready. Unalerted ones keep their place
    /// in the formation (and their shields up in a shield wall) but never throw, charge or swing, even under Charge;
    /// paused ones do nothing at all.
    /// </summary>
    public static class TroopReadiness
    {
        public const int AlarmStateMask = 3;
        public const int Alarmed = 3;
        public const int Paused = 8;

        /// <summary>Shortest and longest time between two checks of a battle's soldiers.</summary>
        public const double MinIntervalSeconds = 0.25;
        public const double MaxIntervalSeconds = 10;

        public static bool IsAlerted(int aiStateFlags) => (aiStateFlags & AlarmStateMask) == Alarmed;

        public static bool IsPaused(int aiStateFlags) => (aiStateFlags & Paused) != 0;

        /// <summary>True when the soldier needs the game's start-of-battle wake: unalerted, or with the AI paused.</summary>
        public static bool NeedsWake(int aiStateFlags) => !IsAlerted(aiStateFlags) || IsPaused(aiStateFlags);

        /// <summary>Seconds between two checks for the setting's value (NaN and out-of-range values are clamped).</summary>
        public static double CheckInterval(double seconds)
        {
            if (double.IsNaN(seconds)) return 1;
            return Math.Max(MinIntervalSeconds, Math.Min(MaxIntervalSeconds, seconds));
        }
    }
}
