using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// AI defenders keep watch over gates and ladders in a siege assault (<see cref="SiegeWatchMissionLogic"/>, DECISIONS
    /// SG11, SG12). Every machine does it for the soldiers it steers; nothing is patched and nothing is saved.
    /// </summary>
    public sealed class SiegeWatchFeature : Feature
    {
        internal const string FeatureId = "siege.watch";

        public override string Id => FeatureId;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new SiegeWatchMissionLogic());

        public override string Describe()
            => "gate guards " + (Settings.On(K.SiegeGateGuards) ? "on" : "off") + ": gates shut again " + SiegeWatchMissionLogic.GatesShut + "; ladders " +
               (Settings.On(K.SiegeLadderWatch) ? "on" : "off") + ": forks taken early " + SiegeWatchMissionLogic.ForksTaken + ", pushes begun " + SiegeWatchMissionLogic.PushesBegun;
    }
}
