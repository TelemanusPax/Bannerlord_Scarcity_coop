using System;
using System.Collections.Generic;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI.BodyGenerator;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;
using TaleWorlds.Engine;

namespace ScarcityAndSteel.Features.Characters
{
    /// <summary>The game state behind the appearance editor, on top of the Clan screen's.</summary>
    public sealed class SnsAppearanceState : GameState
    {
        public SnsAppearanceState()
        {
        }

        public SnsAppearanceState(Hero hero)
        {
            Hero = hero;
        }

        public Hero Hero { get; }

        public override bool IsMenuState => true;

        internal static bool Open(Hero hero)
        {
            var manager = Game.Current?.GameStateManager;
            if (hero == null || manager == null || manager.ActiveState is SnsAppearanceState) return false;
            manager.PushState(manager.CreateState<SnsAppearanceState>(hero));
            return true;
        }
    }

    /// <summary>
    /// The game's own face editor (the one of character creation, all its pages) for any clan member, as the barber's
    /// screen shows it for the player. "Done" sends the result to the authority; nothing is written here.
    /// </summary>
    [GameStateScreen(typeof(SnsAppearanceState))]
    public sealed class SnsAppearanceScreen : ScreenBase, IGameStateListener
    {
        private readonly SnsAppearanceState _state;
        private readonly FaceEditor _editor;
        private bool _closed;

        public SnsAppearanceScreen(SnsAppearanceState state)
        {
            _state = state;
            LoadingWindow.EnableGlobalLoadingWindow();
            _editor = new FaceEditor(state.Hero, Close);
        }

        internal static SnsAppearanceScreen Shown => ScreenManager.TopScreen as SnsAppearanceScreen;

        internal FaceEditor Editor => _editor;

        private void Close()
        {
            if (_closed) return;
            _closed = true;
            if (Game.Current?.GameStateManager.ActiveState == _state) Game.Current.GameStateManager.PopState();
        }

        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);
            if (!_closed) _editor.OnTick(dt);
        }

        protected override void OnInitialize()
        {
            base.OnInitialize();
            Game.Current.GameStateManager.RegisterActiveStateDisableRequest(this);
            AddLayer(_editor.GauntletLayer);
            InformationManager.HideAllMessages();
        }

        protected override void OnFinalize()
        {
            base.OnFinalize();
            if (LoadingWindow.IsLoadingWindowActive) LoadingWindow.DisableGlobalLoadingWindow();
            Game.Current?.GameStateManager.UnregisterActiveStateDisableRequest(this);
        }

        protected override void OnActivate()
        {
            base.OnActivate();
            AddLayer(_editor.SceneLayer);
        }

        protected override void OnDeactivate()
        {
            base.OnDeactivate();
            _closed = true;
            _editor.SceneLayer.SceneView.SetEnable(false);
            _editor.OnFinalize();
            LoadingWindow.EnableGlobalLoadingWindow();
            MBInformationManager.HideInformations();
        }

        void IGameStateListener.OnActivate()
        {
        }

        void IGameStateListener.OnDeactivate()
        {
        }

        void IGameStateListener.OnInitialize()
        {
        }

        void IGameStateListener.OnFinalize()
        {
        }
    }

    /// <summary>
    /// The editor with its own "Done". The game's version writes the face to the player's own character, whoever is being
    /// edited, and the co-op mod passes that on as the player's face; so this one never calls it.
    /// </summary>
    internal sealed class FaceEditor : BodyGeneratorView, IFaceGeneratorHandler
    {
        private readonly Hero _hero;
        private readonly Action _close;

        internal FaceEditor(Hero hero, Action close)
            : base(() => { }, GameTexts.FindText("str_done"), () => { }, GameTexts.FindText("str_cancel"), hero.CharacterObject, false, null,
                faceGenHistory: new FaceGenHistory(new List<UndoRedoKey>(), new List<UndoRedoKey>(), new Dictionary<string, float>()))
        {
            _hero = hero;
            _close = close;
            DataSource.CanChangeGender = CharacterEdits.CanChangeGender(hero);
            DataSource.CanChangeRace = false; // a people is an origin, not a look
        }

        void IFaceGeneratorHandler.Done()
        {
            try
            {
                var problem = SnsNet.Send(CharacterEdits.TopicLook, _hero.StringId, CharacterEdits.LookOf(BodyGen.CurrentBodyProperties, BodyGen.IsFemale).Write());
                if (problem != null) InformationManager.DisplayMessage(new InformationMessage(problem, Colors.Red));
                if (_hero == Hero.MainHero) CampaignEventDispatcher.Instance.OnPlayerBodyPropertiesChanged();
            }
            catch (Exception ex)
            {
                Log.Error(CharacterAppearanceFeature.FeatureId, ex, "saving the face");
            }

            _close();
        }

        void IFaceGeneratorHandler.Cancel() => _close();
    }
}
