using System;
using Helpers;
using SandBox.GauntletUI;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.ControlGroups
{
    /// <summary>
    /// The "Control groups" button in the bottom-right corner of the party screen (campaign map, the player's own
    /// party: <see cref="PartyScreenHelper.PartyScreenMode.Normal"/>), below the party's troop list and right of the
    /// game's Done/Cancel bar. It opens the preset editor like the hotkey. Native Gauntlet only: its own small layer
    /// (movie SnsPartyButton) on the party screen, added while that screen is in front and removed as soon as it is
    /// not. The layer takes only the mouse, and only over the button (the movie's root takes no events), so the party
    /// screen keeps its keyboard, focus and every click elsewhere. Purely local UI on machines with a player.
    /// </summary>
    internal static class PartyScreenButton
    {
        public const string MovieName = "SnsPartyButton";
        private const string LayerName = "ScarcityAndSteelPartyButton";
        private const int LayerOrder = 50; // above the party screen's own layer (1), below the mod's windows (1000)

        private static ScreenBase _screen;
        private static GauntletLayer _layer;
        private static GauntletMovieIdentifier _movie;
        private static PartyButtonVM _viewModel;
        private static bool _failed;

        public static bool IsShown => _layer != null;

        /// <summary>Called every frame: shows the button on the party screen, removes it everywhere else.</summary>
        public static void Tick()
        {
            if (_layer == null && _failed) return;
            try
            {
                var top = ScreenManager.TopScreen;
                var wanted = Wanted(top);
                if (_layer != null && (!wanted || top != _screen || _screen.IsFinalized || !_screen.HasLayer(_layer))) Remove();
                if (wanted && _layer == null) Show(top);
            }
            catch (Exception ex)
            {
                // A broken button must not cost the party screen: drop it and stop trying until the next campaign.
                _failed = true;
                Log.Error("control-groups", ex, "party screen button");
                Remove();
            }
        }

        /// <summary>Removes the button (screen closed, setting off, campaign ended) and allows a new try.</summary>
        public static void Reset()
        {
            Remove();
            _failed = false;
        }

        private static bool Wanted(ScreenBase top)
        {
            if (!(top is GauntletPartyScreen) || top.IsFinalized) return false;
            if (!NetworkRole.HasLocalPlayer || Campaign.Current == null || MobileParty.MainParty == null) return false;
            if (!Settings.On(K.ControlGroups) || !Settings.On(K.ControlGroupsPartyButton)) return false;
            return Game.Current?.GameStateManager?.ActiveState is PartyState state
                   && state.PartyScreenMode == PartyScreenHelper.PartyScreenMode.Normal;
        }

        private static void Show(ScreenBase screen)
        {
            var layer = new GauntletLayer(LayerName, LayerOrder);
            var viewModel = new PartyButtonVM();
            try
            {
                var movie = layer.LoadMovie(MovieName, viewModel);
                layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
                screen.AddLayer(layer);
                _screen = screen;
                _layer = layer;
                _movie = movie;
                _viewModel = viewModel;
            }
            catch
            {
                try
                {
                    if (screen.HasLayer(layer)) screen.RemoveLayer(layer);
                }
                catch
                {
                    // the screen is going away anyway
                }

                viewModel.OnFinalize();
                throw;
            }
        }

        private static void Remove()
        {
            var layer = _layer;
            var screen = _screen;
            var movie = _movie;
            var viewModel = _viewModel;
            _layer = null;
            _screen = null;
            _movie = null;
            _viewModel = null;
            if (layer == null) return;
            try
            {
                layer.InputRestrictions.ResetInputRestrictions();
                if (movie != null) layer.ReleaseMovie(movie);
                if (screen != null && !screen.IsFinalized && screen.HasLayer(layer)) screen.RemoveLayer(layer);
            }
            catch (Exception ex)
            {
                // The party screen may have released its layers first when it closed.
                Log.Debug("control-groups: removing the party screen button: " + ex.Message);
            }

            try
            {
                viewModel?.OnFinalize();
            }
            catch (Exception ex)
            {
                Log.Debug("control-groups: finalizing the party screen button: " + ex.Message);
            }
        }
    }

    /// <summary>Data source of SnsPartyButton.xml: the button's label, its tooltip and the click.</summary>
    internal sealed class PartyButtonVM : ViewModel
    {
        private string _buttonText;
        private BasicTooltipViewModel _hint;

        public PartyButtonVM()
        {
            ButtonText = "Control groups";
            Hint = new BasicTooltipViewModel(HintText);
        }

        /// <summary>The tooltip: what the button does and the hotkey that does the same.</summary>
        internal static string HintText()
        {
            var key = Hotkeys.KeyName(K.UiHotkeyControlGroups);
            return "Give each troop type and tier of your party its own battle control group (1-8)"
                   + (key != null ? ". Shortcut: " + key : string.Empty)
                   + ". Works with any number of troops; presets apply from the next battle you command.";
        }

        /// <summary>Opens the preset editor on the next frame, once this click is handled (closes it if it is open).</summary>
        public void ExecuteOpen() =>
            ModScreens.Defer(() => ModScreens.Toggle(ModScreens.ControlGroupsMovie, ModScreens.OpenControlGroups));

        [DataSourceProperty]
        public string ButtonText
        {
            get => _buttonText;
            set
            {
                if (value == _buttonText) return;
                _buttonText = value;
                OnPropertyChangedWithValue(value, nameof(ButtonText));
            }
        }

        [DataSourceProperty]
        public BasicTooltipViewModel Hint
        {
            get => _hint;
            set
            {
                if (value == _hint) return;
                _hint = value;
                OnPropertyChangedWithValue(value, nameof(Hint));
            }
        }
    }
}
