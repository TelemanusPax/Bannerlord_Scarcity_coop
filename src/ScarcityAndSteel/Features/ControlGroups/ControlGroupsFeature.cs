using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.ControlGroups
{
    /// <summary>
    /// Spec 8 (part): control-group presets per troop type and tier. Edited in the party screen ("Control groups"
    /// button, <see cref="PartyScreenButton"/>, or the hotkey) or from the settings screen; stored per campaign and
    /// player on this machine (PresetStore); applied in battle by <see cref="ControlGroupMissionLogic"/> on the machine
    /// that runs the player's own troops.
    /// </summary>
    public sealed class ControlGroupsFeature : Feature
    {
        public override string Id => "control-groups";

        public override string ToggleKey => K.ControlGroups;

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            // Campaign battles only, and only where a local player (and so the player's own troops) exists.
            if (mission == null || Campaign.Current == null || !NetworkRole.HasLocalPlayer) return;
            mission.AddMissionBehavior(new ControlGroupMissionLogic());
        }

        public override void OnApplicationTick(float dt) => PartyScreenButton.Tick();

        public override void OnGameEnd(Game game)
        {
            PartyScreenButton.Reset();
            PresetStore.Reset();
        }

        public override string Describe()
        {
            var preset = Campaign.Current != null ? PresetStore.Current : null;
            return preset == null ? "no campaign" : preset.Count + " troop preset(s) in " + (PresetStore.CurrentPath ?? "-");
        }
    }
}
