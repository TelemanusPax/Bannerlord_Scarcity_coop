using System;
using System.Linq;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.Promotion;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// The Host as this machine knows it. The authority reads its own story; a co-op player's game has the one of the save it
    /// joined with and then the answers it asks for, once a campaign day and whenever a battle begins. It also tells the
    /// player what is new: a card for a sign, a landing and the end, a line for the rest.
    /// </summary>
    internal static class AshenClient
    {
        private const double AskAgainSeconds = 12;
        private const float CardSeconds = 11f;
        private const float VictorySeconds = 16f;

        private static AshenState _told;
        private static string _text;
        private static int _askedDay = int.MinValue;
        private static DateTime _asked;
        private static bool _inBattle;
        private static PassiveLayer _layer;
        private static AshenCardVM _card;
        private static Settlement _look;

        // What has been announced so far.
        private static bool _knows;
        private static AshenPhase _phase;
        private static int _omens;
        private static int _news;

        internal static AshenState Now
        {
            get
            {
                if (NetworkRole.IsAuthority) return AshenBehavior.Current?.State;
                var text = SnsNet.Cached(AshenNet.TopicState, "");
                if (string.IsNullOrEmpty(text)) return _told ?? AshenBehavior.Current?.State;
                if (ReferenceEquals(text, _text)) return _told;
                _told = AshenState.Read(text);
                _text = text;
                return _told;
            }
        }

        /// <summary>The Host is part of this campaign (or was before it was switched off).</summary>
        internal static bool IsKnown => Settings.On(K.Ashen) || Now?.Phase == AshenPhase.War || Now?.Relics.Count > 0;

        /// <summary>Whether this hero carries the relic and relics count.</summary>
        internal static bool Bears(Hero hero, string relicId) => hero != null && Settings.On(K.AshenRelics) && Now?.Bears(hero.StringId, relicId) == true;

        internal static bool CardIsShown => _layer != null;

        /// <summary>A co-op player's game: the Host's realm as last told. Null elsewhere, where the story itself is at hand.</summary>
        internal static string RealmId { get; private set; }

        internal static void Ask()
        {
            _askedDay = AshenBehavior.Today;
            _asked = DateTime.UtcNow;
            SnsNet.Query(AshenNet.TopicState, "");
        }

        internal static void Reset()
        {
            _told = null;
            _text = null;
            RealmId = null;
            _askedDay = int.MinValue;
            _inBattle = _knows = false;
            _layer?.Remove();
            _layer = null;
            _card = null;
            _look = null;
            AshenMapFire.Clear();
            AshenRealm.Forget();
            WarMapMaker.Forget();
        }

        internal static void Tick()
        {
            if (_layer != null)
            {
                _layer.Tick();
                if (_layer.ViewModel is AshenCardVM shown && shown.IsVictory)
                {
                    FireworkSounds.Tick();
                    if (_layer.Left < 2.5f) shown.Fireworks = 0f; // the last sparks fall before it fades
                }

                if (_layer.IsOver) _layer = null;
            }

            if (NetworkRole.IsCoopClient && SnsNet.Available)
            {
                var battle = MobileParty.MainParty?.MapEvent != null;
                var due = _askedDay != AshenBehavior.Today || battle && !_inBattle;
                if (due && (DateTime.UtcNow - _asked).TotalSeconds > AskAgainSeconds)
                {
                    _inBattle = battle;
                    Ask();
                }

                if (!battle) _inBattle = false;
            }

            var state = Now;
            if (state == null) return;
            if (NetworkRole.IsCoopClient) RealmId = state.RealmId;
            Announce(state);
            if (state.Phase == AshenPhase.Broken && NetworkRole.IsCoopClient) AshenRealm.Bury(state);
            AshenMapFire.Tick(state);
            if (Mission.Current == null && ScreenManager.TopScreen is MapScreen) WarMapMaker.Tick(false);
            if (_card == null || _layer != null || Mission.Current != null || OverlayHost.IsOpen || !(ScreenManager.TopScreen is MapScreen map) || !PromotionQueue.IsQuiet()) return;
            ShowCard(map);
        }

        private static void ShowCard(MapScreen map)
        {
            if (_card.IsVictory) FireworkSounds.Reset();
            _layer = PassiveLayer.Show(map, AshenCardVM.MovieName, _card, _card.IsVictory ? VictorySeconds : CardSeconds);
            Log.Info("[" + AshenFeature.FeatureId + "] card: " + _card.Title);
            FireworkSounds.Play(_card.Sound);
            if (_look != null) map.FastMoveCameraToPosition(_look.GatePosition);
            _look = null;
            _card = null;
        }

        private static void Announce(AshenState state)
        {
            if (!_knows)
            {
                // The first look of a session: what is known already isn't news.
                _knows = true;
                Remember(state);
                return;
            }

            if (state.Phase == _phase && state.OmensTold == _omens && NewsMark(state) == _news) return;
            if (state.Phase == AshenPhase.Omens && (state.OmensTold != _omens || _phase != AshenPhase.Omens) && state.OmensTold > 0)
            {
                var omen = AshenLore.Omen(state.OmensTold - 1, state.Coming, state.SeatName);
                Queue(omen.Key, omen.Value, "event:/map/ambient/node/thunder", null);
            }
            else if (state.Phase == AshenPhase.War && _phase != AshenPhase.War)
            {
                var landing = AshenLore.Landing(state.Coming, state.SeatName, state.Landed);
                Queue(landing.Key, landing.Value, "event:/ui/mission/horns/attack", Settlement.All.FirstOrDefault(each => each.StringId == state.SeatId));
            }
            else if (state.Phase == AshenPhase.Broken && _phase == AshenPhase.War)
            {
                Queue("The Ashen Host is broken", state.News.Count == 0 ? "" : state.News[state.News.Count - 1].Value, "event:/ui/notification/marriage", null, true);
            }
            else if (state.News.Count > 0 && NewsMark(state) != _news)
            {
                InformationManager.DisplayMessage(new InformationMessage(state.News[state.News.Count - 1].Value, Ember));
            }

            Remember(state);
        }

        private static void Queue(string title, string text, string sound, Settlement look, bool victory = false)
        {
            var key = Hotkeys.KeyName(K.UiHotkeyWarTable);
            _card = new AshenCardVM(title, text, key == null ? "" : key + " opens the War Table", sound, victory);
            _look = look;
            InformationManager.DisplayMessage(new InformationMessage(title + ". " + text, Ember));
        }

        private static void Remember(AshenState state)
        {
            _phase = state.Phase;
            _omens = state.OmensTold;
            _news = NewsMark(state);
        }

        private static int NewsMark(AshenState state)
        {
            if (state.News.Count == 0) return 0;
            var last = state.News[state.News.Count - 1];
            return last.Key * 397 ^ last.Value.GetHashCode();
        }

        internal static readonly Color Ember = Color.FromUint(0xFFFF9A4A);
    }

    /// <summary>A sign, a landing, the end: a title and two lines, over the map or a battle.</summary>
    internal sealed class AshenCardVM : ViewModel
    {
        internal const string MovieName = "SnsAshenCard";

        private float _fireworks;

        internal AshenCardVM(string title, string text, string hint, string sound, bool victory = false)
        {
            IsVictory = victory;
            _fireworks = victory ? 4.5f : 0f;
            Title = title;
            Text = text;
            HintText = hint;
            Sound = sound;
        }

        internal string Sound { get; }

        /// <summary>The Host is broken: fireworks over a dark sky.</summary>
        [DataSourceProperty]
        public bool IsVictory { get; }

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

        [DataSourceProperty]
        public string Title { get; }

        [DataSourceProperty]
        public string Text { get; }

        [DataSourceProperty]
        public string HintText { get; }
    }
}
