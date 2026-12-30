using System;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Engine;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>A movie shown over the screen for some seconds that takes no input and no focus, faded in and out.</summary>
    internal sealed class PassiveLayer
    {
        private const float FadeIn = 0.8f;
        private const float FadeOut = 1.4f;

        private readonly ScreenBase _screen;
        private readonly GauntletLayer _layer;
        private readonly ViewModel _viewModel;
        private readonly GauntletMovieIdentifier _movie;
        private readonly float _seconds;
        private float _age;
        private DateTime _last;
        private bool _removed;

        private PassiveLayer(ScreenBase screen, string movie, ViewModel viewModel, float seconds)
        {
            _screen = screen;
            _viewModel = viewModel;
            _seconds = seconds;
            _layer = new GauntletLayer("ScarcityAndSteel" + movie, 900);
            _movie = _layer.LoadMovie(movie, viewModel);
            _layer.UIContext.ContextAlpha = 0f;
            screen.AddLayer(_layer);
        }

        internal bool IsOver => _removed;

        /// <summary>Seconds left before it starts to fade.</summary>
        internal float Left => _seconds - FadeOut - _age;

        internal ViewModel ViewModel => _viewModel;

        internal static PassiveLayer Show(ScreenBase screen, string movie, ViewModel viewModel, float seconds)
        {
            try
            {
                return screen == null ? null : new PassiveLayer(screen, movie, viewModel, seconds);
            }
            catch (Exception ex)
            {
                Log.Error(LegendsFeature.FeatureId, ex, "showing " + movie);
                return null;
            }
        }

        /// <summary>Real time: a battle's own clock may run fast, slowly or not at all.</summary>
        internal void Tick()
        {
            if (_removed) return;
            var now = DateTime.UtcNow;
            if (_last != default) _age += (float)Math.Min((now - _last).TotalSeconds, 0.1);
            _last = now;
            if (_age >= _seconds || _screen.IsFinalized || !_screen.HasLayer(_layer))
            {
                Remove();
                return;
            }

            _layer.UIContext.ContextAlpha = Math.Max(0f, Math.Min(1f, Math.Min(_age / FadeIn, (_seconds - _age) / FadeOut)));
        }

        internal void Remove()
        {
            if (_removed) return;
            _removed = true;
            try
            {
                _layer.ReleaseMovie(_movie);
                if (!_screen.IsFinalized && _screen.HasLayer(_layer)) _screen.RemoveLayer(_layer);
                _viewModel.OnFinalize();
            }
            catch (Exception ex)
            {
                Log.Error(LegendsFeature.FeatureId, ex, "taking a card away");
            }
        }
    }

    /// <summary>The bursts of whatever fireworks are on screen, as sound: at most a few a second.</summary>
    internal static class FireworkSounds
    {
        private static readonly string[] Bangs = { "event:/mission/combat/boulder/low", "event:/mission/combat/boulder/med" };
        private static DateTime _next;
        private static int _turn;

        internal static void Reset() => SnsFireworksWidget.Bursts = 0;

        internal static void Tick()
        {
            if (SnsFireworksWidget.Bursts == 0) return;
            SnsFireworksWidget.Bursts = 0;
            if (DateTime.UtcNow < _next) return;
            _next = DateTime.UtcNow.AddMilliseconds(220);
            Play(Bangs[_turn++ % Bangs.Length]);
        }

        internal static void Play(string sound)
        {
            try
            {
                SoundEvent.PlaySound2D(sound);
            }
            catch (Exception ex)
            {
                Log.Debug("[" + LegendsFeature.FeatureId + "] sound " + sound + ": " + ex.Message);
            }
        }
    }
}
