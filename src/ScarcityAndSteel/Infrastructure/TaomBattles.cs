using System;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// What Tales from the Age of Men does itself in battles, where this mod then stands aside (DECISIONS ME11): the battles it
    /// stages, known by the names it opens them with, and two of its switches in the Mod Options that are off at first.
    /// Nothing here refers to TAOM's files.
    /// </summary>
    internal static class TaomBattles
    {
        private static Func<bool> _smartCavalry;
        private static Func<bool> _cultureDoctrine;

        /// <summary>The Long Defeat and the story's battles: TAOM decides who comes, when, and how strong they are.</summary>
        internal static bool Staged => Opened("TaomLongDefeat") || Opened("TaomStoryMission");

        /// <summary>The battles that use the camera or its keys themselves.</summary>
        internal static bool OwnCamera => Opened("TaomLongDefeat") || Opened("TaomFordsOfWar");

        /// <summary>"Smart cavalry charge": TAOM leads the charges of the player's cavalry.</summary>
        internal static bool SmartCavalry => GameWorld.MiddleEarth && (_smartCavalry ?? (_smartCavalry = Switch("EnableSmartCavalryCharge")))();

        /// <summary>"Culture doctrine": TAOM gives every people's army its own way of fighting.</summary>
        internal static bool CultureDoctrine => GameWorld.MiddleEarth && (_cultureDoctrine ?? (_cultureDoctrine = Switch("EnableCultureDoctrine")))();

        private static bool Opened(string name)
            => GameWorld.MiddleEarth && MissionState.Current?.MissionName?.StartsWith(name, StringComparison.Ordinal) == true;

        private static Func<bool> Switch(string name)
        {
            const string typeName = "TAOM.Features.TaomSettings";
            try
            {
                var type = AccessTools.TypeByName(typeName);
                var instance = type == null ? null : AccessTools.PropertyGetter(type, "Instance");
                var value = type == null ? null : AccessTools.PropertyGetter(type, name);
                if (instance != null && value != null && value.ReturnType == typeof(bool))
                {
                    return () =>
                    {
                        var settings = instance.Invoke(null, null);
                        return settings != null && (bool)value.Invoke(settings, null);
                    };
                }
            }
            catch (Exception ex)
            {
                Log.Error("world", ex, "looking for TAOM's setting " + name);
            }

            Log.Warn("[world] Tales from the Age of Men's setting " + name + " was not found (another version?): this mod takes it for off.");
            return () => false;
        }
    }
}
