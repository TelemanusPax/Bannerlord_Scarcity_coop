using System;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>
    /// Shows one of the mod's Gauntlet movies (module/ScarcityAndSteel/GUI/Prefabs) as an overlay layer on top of
    /// whatever screen is in front (main menu, campaign map, party screen). Only one overlay at a time. The layer takes
    /// focus and all input; Esc or the movie's close button removes it. If the screen underneath goes away the overlay
    /// is cleaned up on the next tick. Purely local UI: nothing here touches campaign state.
    /// </summary>
    internal static class OverlayHost
    {
        private const string LayerName = "ScarcityAndSteelOverlay";
        private const int LayerOrder = 1000;

        private static ScreenBase _screen;
        private static GauntletLayer _layer;
        private static GauntletMovieIdentifier _movie;
        private static ViewModel _viewModel;
        private static Action _onClosed;
        private static string _movieName;
        private static bool _closeRequested;

        public static bool IsOpen => _layer != null;

        public static ViewModel Current => _viewModel;

        /// <summary>Name of the movie shown, or null.</summary>
        public static string MovieName => _layer != null ? _movieName : null;

        public static bool Open(string movieName, ViewModel viewModel, Action onClosed = null, bool pauseCampaign = true)
        {
            Close();
            var screen = ScreenManager.TopScreen;
            if (screen == null || viewModel == null)
            {
                viewModel?.OnFinalize();
                return false;
            }

            GauntletLayer layer = null;
            try
            {
                layer = new GauntletLayer(LayerName, LayerOrder);
                var movie = layer.LoadMovie(movieName, viewModel);
                layer.InputRestrictions.SetInputRestrictions();
                layer.IsFocusLayer = true;
                screen.AddLayer(layer);
                ScreenManager.TrySetFocus(layer);
                _screen = screen;
                _layer = layer;
                _movie = movie;
                _viewModel = viewModel;
                _onClosed = onClosed;
                _movieName = movieName;
                _closeRequested = false;
                if (pauseCampaign) PauseCampaign();
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "opening " + movieName);
                try
                {
                    if (layer != null && screen.HasLayer(layer)) screen.RemoveLayer(layer);
                }
                catch
                {
                    // ignored
                }

                _screen = null;
                _layer = null;
                _viewModel = null;
                _onClosed = null;
                viewModel.OnFinalize(); // nobody else will: it was made for this window
                return false;
            }
        }

        public static void Close()
        {
            var layer = _layer;
            if (layer == null) return;
            var screen = _screen;
            var viewModel = _viewModel;
            var onClosed = _onClosed;
            _layer = null;
            _screen = null;
            _viewModel = null;
            _onClosed = null;
            _movieName = null;
            _closeRequested = false;
            try
            {
                layer.InputRestrictions.ResetInputRestrictions();
                layer.IsFocusLayer = false;
                ScreenManager.TryLoseFocus(layer);
                if (_movie != null) layer.ReleaseMovie(_movie);
                if (screen != null && screen.HasLayer(layer)) screen.RemoveLayer(layer);
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "closing overlay");
            }

            _movie = null;
            try
            {
                viewModel?.OnFinalize();
                onClosed?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "overlay closed handler");
            }
        }

        /// <summary>
        /// Called every frame: Esc closes; a vanished screen drops the overlay. The close after Esc happens one frame
        /// later, so the screen underneath (which gets the keyboard back) never sees that Esc as its own.
        /// </summary>
        public static void Tick()
        {
            var layer = _layer;
            if (layer == null) return;
            try
            {
                if (_screen == null || _screen.IsFinalized || !_screen.HasLayer(layer) || ScreenManager.TopScreen != _screen)
                {
                    Close();
                    return;
                }

                if (_closeRequested)
                {
                    Close();
                    return;
                }

                if (layer.Input.IsKeyReleased(InputKey.Escape)) _closeRequested = true;
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "overlay tick");
                Close();
            }
        }

        /// <summary>Single-player only: stop the campaign clock while a mod window is open on the map.</summary>
        private static void PauseCampaign()
        {
            try
            {
                if (NetworkRole.CoopActive) return; // co-op time is shared and owned by the host
                var campaign = Campaign.Current;
                if (campaign != null && !campaign.TimeControlModeLock) campaign.TimeControlMode = CampaignTimeControlMode.Stop;
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "pausing the campaign");
            }
        }
    }
}
