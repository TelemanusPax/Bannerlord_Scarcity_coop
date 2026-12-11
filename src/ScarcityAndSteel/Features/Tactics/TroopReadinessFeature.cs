using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Tactics
{
    /// <summary>
    /// Keeps the soldiers each machine simulates battle-ready in field battles (<see cref="TroopReadinessLogic"/>):
    /// soldiers the game's start-of-battle wake missed are woken the same way, so they obey Charge and fight. Runs on
    /// every machine for its own AI soldiers; nothing is saved.
    /// </summary>
    public sealed class TroopReadinessFeature : Feature
    {
        internal const string FeatureId = "tactics.troop_wake";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TacticsTroopWake;

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            mission.AddMissionBehavior(new TroopReadinessLogic());
        }
    }
}
