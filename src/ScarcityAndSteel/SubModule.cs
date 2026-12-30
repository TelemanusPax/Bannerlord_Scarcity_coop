using System;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel
{
    /// <summary>
    /// Module entry point. Loads after Coop when Coop is enabled (optional dependency in SubModule.xml), so Coop's
    /// Harmony and role information are already in place. Everything else lives in features (see Feature).
    /// </summary>
    public sealed class SubModule : MBSubModuleBase
    {
        public const string ModuleId = "ScarcityAndSteel";

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            try
            {
                GameWorld.Detect();
                NetworkRole.Refresh();
                Log.Init();
                Log.Info("World: " + GameWorld.Edition.Name + ".");
                SettingsService.LoadLocalDefaults();
                FeatureHost.Load();
            }
            catch (Exception ex)
            {
                Log.Error("startup", ex, "OnSubModuleLoad");
            }

            try
            {
                // Before the RTS submodules, which SubModule.xml lists after this one (DECISIONS RT1). Apart from the
                // features, so a failure here leaves the RTS parts off and everything else running.
                Features.Rts.RtsBridge.Configure();
            }
            catch (Exception ex)
            {
                Log.Error("startup", ex, "starting the built-in RTS camera");
            }
        }

        protected override void OnBeforeInitialModuleScreenSetAsRoot()
        {
            base.OnBeforeInitialModuleScreenSetAsRoot();
            NetworkRole.Refresh();
            FeatureHost.ForEach("OnBeforeInitialModuleScreenSetAsRoot", f => f.OnBeforeInitialModuleScreenSetAsRoot());
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            NetworkRole.Refresh();
            FeatureHost.ApplyWaitingPatches();
            Log.Info("Game start: " + game?.GameType?.GetType().Name + ", role " + NetworkRole.Name + ".");
            if (game?.GameType is Campaign && gameStarterObject is CampaignGameStarter starter)
            {
                SettingsService.BeginCampaign();
                starter.AddBehavior(new SnsCampaignBehavior());
                FeatureHost.ForEach("OnCampaignGameStart", f => f.OnCampaignGameStart(game, starter));
            }

            FeatureHost.ForEach("OnGameStart", f => f.OnGameStart(game, gameStarterObject));
        }

        public override void OnNewGameCreated(Game game, object initializerObject)
        {
            base.OnNewGameCreated(game, initializerObject);
            FeatureHost.ForEach("OnNewGameCreated", f => f.OnNewGameCreated(game));
        }

        public override void RegisterSubModuleObjects(bool isSavedCampaign)
        {
            base.RegisterSubModuleObjects(isSavedCampaign);
            FeatureHost.ForEach("OnRegisterObjects", f => f.OnRegisterObjects(isSavedCampaign));
        }

        public override void OnGameLoaded(Game game, object initializerObject)
        {
            base.OnGameLoaded(game, initializerObject);
            FeatureHost.ForEach("OnGameLoaded", f => f.OnGameLoaded(game));
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);
            FeatureHost.ForEach("OnGameInitializationFinished", f => f.OnGameInitializationFinished(game));
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            FeatureHost.ApplyMissionPatches();
            FeatureHost.ForEach("OnMissionBehaviorInitialize", f => f.OnMissionBehaviorInitialize(mission));
        }

        public override void OnGameEnd(Game game)
        {
            FeatureHost.ForEach("OnGameEnd", f => f.OnGameEnd(game));
            if (game?.GameType is Campaign) SettingsService.EndCampaign();
            base.OnGameEnd(game);
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            Log.FlushToScreen();
            FeatureHost.TickAll(dt);
        }
    }
}
