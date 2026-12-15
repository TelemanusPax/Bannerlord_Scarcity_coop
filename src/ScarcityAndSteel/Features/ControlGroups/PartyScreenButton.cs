using System;
using Helpers;
using SandBox.GauntletUI;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.ControlGroups
{
    /// <summary>
    /// The "Control groups" button at the bottom centre of the party screen (campaign map, the player's own party:
    /// <see cref="PartyScreenHelper.PartyScreenMode.Normal"/>), just above the game's Cancel/Done buttons. It opens the
    /// preset editor like the hotkey. Native Gauntlet only: its own small layer (movie SnsPartyButton) on the party
    /// screen, added while that screen is in front and removed as soon as it is not. The layer takes only the mouse,
    /// and only over the button (the movie's root takes no events), so the party screen keeps its keyboard, focus and
    /// every click elsewhere. Purely local UI on machines with a player.
    /// Placement: the bottom corners belong to the campaign's map bar (navigation icons left, gold/speed/morale right),
    /// a global layer drawn above every screen's layers, so a button there is hidden under it (it was, in 1.2.0's first
    /// build). The layer is drawn above the party screen's own, so the button hides while the screen's upgrade or
    /// recruit popup is open instead of covering it.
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
                var why = Unwanted(top);
                var wanted = why == null;
                if (_layer != null && (!wanted || top != _screen || _screen.IsFinalized || !_screen.HasLayer(_layer))) Remove();
                if (wanted && _layer == null) Show(top);
                if (_viewModel != null) _viewModel.IsShown = !PopUpOpen(top);
                Report(top, _layer != null ? "shown" : "not shown: " + (why ?? "no layer"));
            }
            catch (Exception ex)
            {
                // A broken button must not cost the party screen: drop it and stop trying until the next campaign.
                _failed = true;
                Log.Error("control-groups", ex, "party screen button");
                Remove();
            }
        }

        /// <summary>The button's layer and widgets, for the autotest's log (where it is and whether it is drawn).</summary>
        internal static string State()
        {
            var layer = _layer;
            if (layer == null) return "no layer";
            var text = new System.Text.StringBuilder();
            text.Append("layer active ").Append(layer.IsActive).Append(", order ").Append(layer.InputRestrictions.Order)
                .Append(", button shown ").Append(_viewModel?.IsShown);
            var screen = _screen;
            if (screen != null)
            {
                text.Append("; screen layers:");
                foreach (var each in screen.Layers)
                {
                    text.Append(' ').Append(each.Name).Append('/').Append(each.InputRestrictions.Order).Append(each.IsActive ? string.Empty : "(inactive)");
                }
            }

            var root = _movie?.Movie?.RootWidget;
            text.Append("; movie loaded ").Append(_movie?.Movie?.IsLoaded);
            Describe(root, 0, text);
            return text.ToString();
        }

        // Size and position are System.Numerics vectors, which this project does not reference; read them as text.
        private static string Prop(object target, string name)
        {
            try
            {
                return target.GetType().GetProperty(name)?.GetValue(target)?.ToString() ?? "?";
            }
            catch (Exception ex)
            {
                return "(" + ex.GetType().Name + ")";
            }
        }

        private static void Describe(TaleWorlds.GauntletUI.BaseTypes.Widget widget, int depth, System.Text.StringBuilder text)
        {
            if (widget == null || depth > 5) return;
            text.Append(" | ").Append(new string('>', depth)).Append(widget.GetType().Name)
                .Append(" size ").Append(Prop(widget, "Size")).Append(" at ").Append(Prop(widget, "GlobalPosition"))
                .Append(widget.IsVisible ? string.Empty : " hidden");
            for (var i = 0; i < widget.ChildCount; i++) Describe(widget.GetChild(i), depth + 1, text);
        }

        /// <summary>Removes the button (screen closed, setting off, campaign ended) and allows a new try.</summary>
        public static void Reset()
        {
            Remove();
            _failed = false;
            _reportedState = null;
            _reported = null;
        }

        /// <summary>Why the button is not wanted on this screen, or null when it is.</summary>
        private static string Unwanted(ScreenBase top)
        {
            if (top == null || top.IsFinalized) return "no screen";
            if (!(top is GauntletPartyScreen)) return "top screen is " + top.GetType().Name;
            if (!NetworkRole.HasLocalPlayer) return "no local player";
            if (Campaign.Current == null || MobileParty.MainParty == null) return "no campaign";
            if (!Settings.On(K.ControlGroups)) return K.ControlGroups + " is off";
            if (!Settings.On(K.ControlGroupsPartyButton)) return K.ControlGroupsPartyButton + " is off";
            var active = Game.Current?.GameStateManager?.ActiveState;
            if (!(active is PartyState state)) return "active state is " + (active?.GetType().Name ?? "none");
            return state.PartyScreenMode == PartyScreenHelper.PartyScreenMode.Normal ? null : "mode " + state.PartyScreenMode;
        }

        private static readonly System.Reflection.FieldInfo PartyDataSource =
            HarmonyLib.AccessTools.Field(typeof(GauntletPartyScreen), "_dataSource");

        /// <summary>The game's view model of a party screen, or null.</summary>
        internal static PartyVM PartyOf(ScreenBase screen)
        {
            try
            {
                return screen is GauntletPartyScreen ? PartyDataSource?.GetValue(screen) as PartyVM : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// The party screen's upgrade or recruit popup is open (false if the game's screen can't be read). The game's
        /// flag is set by its own open buttons; the popups' IsOpen also covers a popup opened any other way.
        /// </summary>
        private static bool PopUpOpen(ScreenBase screen)
        {
            var party = PartyOf(screen);
            if (party == null) return false;
            try
            {
                return party.IsAnyPopUpOpen || party.UpgradePopUp?.IsOpen == true || party.RecruitPopUp?.IsOpen == true;
            }
            catch
            {
                return party.IsAnyPopUpOpen;
            }
        }

        private static object _reportedState;
        private static string _reported;

        /// <summary>One log line per party screen and outcome (shown, or why not), so a missing button can be traced.</summary>
        private static void Report(ScreenBase top, string outcome)
        {
            var state = Game.Current?.GameStateManager?.ActiveState as PartyState;
            if (state == null && !(top is GauntletPartyScreen)) return;
            var key = (object)state ?? top;
            if (ReferenceEquals(key, _reportedState) && outcome == _reported) return;
            _reportedState = key;
            _reported = outcome;
            Log.Debug("control-groups: party screen button " + outcome);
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
        private bool _isShown = true;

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

        /// <summary>False while the party screen's upgrade or recruit popup is open (the button would cover it).</summary>
        [DataSourceProperty]
        public bool IsShown
        {
            get => _isShown;
            set
            {
                if (value == _isShown) return;
                _isShown = value;
                OnPropertyChangedWithValue(value, nameof(IsShown));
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
