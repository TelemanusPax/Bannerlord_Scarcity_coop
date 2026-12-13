using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Horse crashes: adds <see cref="HorseCrashLogic"/> to every mission on every machine. The logic reads its toggle
    /// and numbers every two seconds and only watches riders this machine simulates, in battles and tournament matches.
    /// </summary>
    public sealed class HorseCrashFeature : Feature
    {
        public override string Id => CavalryIds.Crash;

        public override string ToggleKey => K.CavCrash;

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            if (mission == null) return;

            // Multiplayer game types are not a target of this mod; campaign (incl. Coop) and custom battle are.
            var typeName = Game.Current?.GameType?.GetType().Name ?? string.Empty;
            if (typeName.IndexOf("Multiplayer", StringComparison.OrdinalIgnoreCase) >= 0) return;

            mission.AddMissionBehavior(new HorseCrashLogic());
        }

        public override string Describe()
        {
            var current = HorseCrashLogic.Current;
            var live = current != null && current.Stats.Watched;
            var stats = live ? current.Stats : HorseCrashLogic.LastBattle;
            return "crashes " + (Enabled ? "on" : "off") + " (men and horses count " + (Settings.On(K.CavCrashMen) ? "on" : "off") + ")" +
                   (stats == null ? "; no battle yet" : (live ? "; this " : "; last ") + stats.Where + ": " + stats.Describe());
        }
    }
}
