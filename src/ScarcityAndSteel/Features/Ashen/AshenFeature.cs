using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// The Ashen Host (1.15.0, DECISIONS AH1-AH14): an invasion from the sea with a warlord to beat, fire on the map and in
    /// battle, relics to win and beacons to light. The authority leads the war (<see cref="AshenBehavior"/>); each player's
    /// game knows it from there (<see cref="AshenClient"/>) and draws it. Calradia only (Editions).
    /// </summary>
    public sealed class AshenFeature : Feature
    {
        internal const string FeatureId = "ashen";

        public override string Id => FeatureId;

        public override string ToggleKey => K.Ashen;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            AshenClient.Reset();
            if (GameWorld.MiddleEarth) return;
            starter.AddBehavior(new AshenBehavior());
            starter.AddModel(new AshenSightModel());
            starter.AddModel(new AshenPartySizeModel());
            starter.AddModel<AgentApplyDamageModel>(new AshenDamageModel());
            AshenNet.Register();
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            if (Campaign.Current == null || GameWorld.MiddleEarth || !NetworkRole.HasLocalPlayer) return;
            mission.AddMissionBehavior(new AshenBattle());
        }

        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.HasLocalPlayer || Campaign.Current == null || GameWorld.MiddleEarth || !Campaign.Current.GameStarted || Hero.MainHero == null) return;
            AshenClient.Tick();
            if (AshenClient.IsKnown && ScreenManager.TopScreen is MapScreen map && !map.IsEscapeMenuOpened && Hotkeys.Pressed(K.UiHotkeyWarTable))
                ModScreens.Toggle(WarTableVM.MovieName, WarTable.Open);
        }

        public override void OnGameEnd(Game game)
        {
            AshenClient.Reset();
            AshenBehavior.Forget();
        }

        public override string Describe() => (Settings.On(K.Ashen) ? "" : "off; ") + AshenBehavior.Describe();
    }
}
