using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Tactics
{
    /// <summary>
    /// Spec 5 (battle tactics part): in field battles every AI-led team gets one extra tactic option,
    /// <see cref="TemplateTactic"/>, which fights the way the commander's culture army template describes (template
    /// chosen from the commander's culture and the army actually on the field). Runs on every machine for the teams
    /// whose agents it simulates; nothing is saved.
    /// </summary>
    public sealed class TacticsFeature : Feature
    {
        internal const string FeatureId = "tactics.templates";

        public override string Id => FeatureId;

        public override string ToggleKey => K.Tactics;

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            mission.AddMissionBehavior(new TacticsMissionLogic());
        }
    }
}
