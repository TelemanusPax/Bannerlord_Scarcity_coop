using System;
using System.Globalization;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// The turn of the year on this player's map: fireworks and the old year's name, for a few seconds and without taking a
    /// click. It waits for the authority's title of the old year, and for the player to be back on the map.
    /// </summary>
    internal static class NewYear
    {
        internal const string MovieName = "SnsNewYear";
        private const float Seconds = 16f;
        private const double AskSeconds = 5;

        private static int? _year;
        private static int? _due;
        private static DateTime _asked;
        private static string _waitsFor;
        private static PassiveLayer _layer;

        internal static bool IsShowing => _layer != null;

        internal static void Reset()
        {
            _year = null;
            _due = null;
            _layer?.Remove();
            _layer = null;
        }

        /// <summary>Celebrates now, whatever the day is (the console command and the automated test).</summary>
        internal static void Celebrate(int year)
        {
            _due = year;
            _asked = DateTime.MinValue;
        }

        internal static void Tick()
        {
            if (_layer != null)
            {
                _layer.Tick();
                if (_layer.ViewModel is NewYearVM view && _layer.Left < 2.5f) view.Fireworks = 0f; // the last sparks fall before it fades
                if (_layer.IsOver) _layer = null;
            }

            if (_layer != null || OverlayHost.MovieName == ChronicleVM.MovieName) FireworkSounds.Tick();
            if (Campaign.Current == null || !Campaign.Current.GameStarted || Hero.MainHero == null) return;
            var now = ChronicleDate.Year(LegendsClient.Today);
            if (_year != null && now == _year + 1)
            {
                _due = now;
                Log.Info("[" + LegendsFeature.FeatureId + "] the year " + now + " begins.");
            }

            _year = now;
            if (_due == null || _layer != null) return;
            if (!Settings.On(K.Legends) || !SettingsService.LocalDefaults.GetBool(K.UiNewYear))
            {
                _due = null;
                return;
            }

            if (Mission.Current != null || !(ScreenManager.TopScreen is MapScreen map) || OverlayHost.IsOpen)
            {
                Wait(Mission.Current != null ? "the end of a battle or visit" : OverlayHost.IsOpen ? OverlayHost.MovieName + " to close" : "the map (now " + ScreenManager.TopScreen?.GetType().Name + ")");
                return;
            }

            var news = LegendsClient.News;
            if (news == null || news.LastYear != _due.Value - 1)
            {
                // The authority names the old year with its first daily tick.
                Wait("the old year's name (known: " + (news == null ? "nothing" : news.LastYear.ToString(CultureInfo.InvariantCulture)) + ")");
                if ((DateTime.UtcNow - _asked).TotalSeconds < AskSeconds) return;
                _asked = DateTime.UtcNow;
                if (SnsNet.Available) LegendsClient.AskNews();
                return;
            }

            FireworkSounds.Reset();
            _layer = PassiveLayer.Show(map, MovieName, new NewYearVM(_due.Value, news.LastTitle), Seconds);
            Log.Info("[" + LegendsFeature.FeatureId + "] the year " + _due.Value + " is celebrated.");
            _due = null;
            FireworkSounds.Play("event:/ui/notification/marriage");
        }

        /// <summary>Says once what the celebration waits for.</summary>
        private static void Wait(string what)
        {
            if (what == _waitsFor) return;
            _waitsFor = what;
            Log.Info("[" + LegendsFeature.FeatureId + "] the new year waits for " + what + ".");
        }
    }

    internal sealed class NewYearVM : ViewModel
    {
        private float _fireworks = 4f;

        internal NewYearVM(int year, string oldTitle)
        {
            Title = "The year " + year.ToString(CultureInfo.InvariantCulture);
            Text = (year - 1).ToString(CultureInfo.InvariantCulture) + " will be remembered as " + char.ToLowerInvariant(oldTitle[0]) + oldTitle.Substring(1) + ".";
            var key = Hotkeys.KeyName(K.UiHotkeyChronicle);
            HintText = key == null ? "" : key + " opens the Chronicle";
        }

        [DataSourceProperty]
        public string Title { get; }

        [DataSourceProperty]
        public string Text { get; }

        [DataSourceProperty]
        public string HintText { get; }

        [DataSourceProperty]
        public float Fireworks
        {
            get => _fireworks;
            set
            {
                if (value == _fireworks) return;
                _fireworks = value;
                OnPropertyChangedWithValue(value, nameof(Fireworks));
            }
        }
    }
}
