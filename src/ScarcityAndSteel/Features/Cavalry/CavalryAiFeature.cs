using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Cavalry behaviour in battle (full gallop, lance switch, cycle charge, spread targets, push through crowds,
    /// Follow Me) and charge fear: adds <see cref="CavalryMissionLogic"/> to every mission on every machine. The logic
    /// checks its toggles every tick and only steers agents this machine simulates.
    /// </summary>
    public sealed class CavalryAiFeature : Feature
    {
        public override string Id => CavalryIds.Ai;

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            if (mission == null) return;

            // Multiplayer game types are not a target of this mod; campaign (incl. Coop) and custom battle are.
            var typeName = Game.Current?.GameType?.GetType().Name ?? string.Empty;
            if (typeName.IndexOf("Multiplayer", StringComparison.OrdinalIgnoreCase) >= 0) return;

            mission.AddMissionBehavior(new CavalryMissionLogic());
        }

        public override string Describe()
        {
            var state = CavalryMissionLogic.Running
                ? "battle: " + CavalryMissionLogic.SteeredRiders + " riders steered, " + CavalryMissionLogic.PanickedMen + " men panicking"
                : "no battle";
            return state + "; gallop " + OnOff(K.CavGallop) + ", lance " + OnOff(K.CavLance) + ", cycle " + OnOff(K.CavCycle) + ", spread " +
                   OnOff(K.CavSpread) + ", push " + OnOff(K.CavPush) + ", follow " + OnOff(K.CavFollow) + ", fear " + OnOff(K.CavFear);
        }

        private static string OnOff(string key) => Settings.On(key) ? "on" : "off";
    }
}
