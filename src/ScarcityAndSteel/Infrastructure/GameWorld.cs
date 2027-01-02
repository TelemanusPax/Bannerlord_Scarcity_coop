using System;
using System.Linq;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// The world this game runs (DECISIONS ME1): the game's own Calradia, or Middle-earth when the module of Tales from
    /// the Age of Men (TAOM) runs. Decided once, at module load, from the modules the game was started with; Coop lets
    /// only players with the same modules join, so every machine of a session decides the same.
    /// </summary>
    public static class GameWorld
    {
        /// <summary>The main module of Tales from the Age of Men.</summary>
        public const string TaomModule = "TAOM";

        /// <summary>The War Sails expansion.</summary>
        public const string WarSailsModule = "NavalDLC";

        /// <summary>War Sails runs: its own map, ships, sea battles and the Nords (DECISIONS WS1).</summary>
        public static bool WarSails { get; private set; }

        public static Edition Edition { get; private set; } = Edition.Calradia;

        public static bool MiddleEarth => ReferenceEquals(Edition, Edition.MiddleEarth);

        /// <summary>First thing at module load: the settings, the features and the patches ask for the world.</summary>
        internal static void Detect()
        {
            if (HasModule(TaomModule)) Edition = Edition.MiddleEarth;
            WarSails = HasModule(WarSailsModule);
            ArmyTemplates.Use(Edition);
        }

        private static bool HasModule(string id)
        {
            try
            {
                return TaleWorlds.Engine.Utilities.GetModulesNames().Any(m => string.Equals(m, id, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                // engine not ready (unit tests, tools)
                return false;
            }
        }
    }
}
