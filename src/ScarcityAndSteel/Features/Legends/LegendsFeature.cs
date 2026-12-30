using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// The Chronicle of Calradia (1.14.0, DECISIONS LG1-LG9): the campaign writes down its own history, lords earn names,
    /// rivals remember, large battles open with a title card and every year ends with fireworks. The authority keeps the
    /// book (<see cref="ChronicleBehavior"/>); players' games ask for it (<see cref="LegendsClient"/>) and show it.
    /// Calradia only: in Middle-earth the settings give way (Editions).
    /// </summary>
    public sealed class LegendsFeature : Feature
    {
        internal const string FeatureId = "legends";

        public override string Id => FeatureId;

        public override string ToggleKey => K.Legends;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            LegendsClient.Reset();
            NewYear.Reset();
            if (GameWorld.MiddleEarth) return;
            starter.AddBehavior(new ChronicleBehavior());
            LegendsNet.Register();
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            if (Campaign.Current != null && NetworkRole.HasLocalPlayer && !GameWorld.MiddleEarth) mission.AddMissionBehavior(new BattleCardLogic());
        }

        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.HasLocalPlayer || Campaign.Current == null || GameWorld.MiddleEarth) return;
            NewYear.Tick();
            if (!Campaign.Current.GameStarted || Hero.MainHero == null) return;
            LegendsClient.Tick();
            if (Settings.On(K.Legends) && ScreenManager.TopScreen is MapScreen map && !map.IsEscapeMenuOpened && Hotkeys.Pressed(K.UiHotkeyChronicle))
                ModScreens.Toggle(ChronicleVM.MovieName, ChronicleWindow.Open);
        }

        public override void OnGameEnd(Game game)
        {
            LegendsClient.Reset();
            NewYear.Reset();
            ChronicleBehavior.Forget();
        }

        public override string Describe() => Settings.On(K.Legends) ? ChronicleBehavior.Describe() : "off";
    }
}
