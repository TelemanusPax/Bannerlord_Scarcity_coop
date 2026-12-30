using System;
using System.Globalization;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Promotion;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// The book as this player's game knows it: the answers of the authority, asked for once a campaign day and whenever
    /// the window opens. It also opens the book by itself the very first time.
    /// </summary>
    internal static class LegendsClient
    {
        private const double AskAgainSeconds = 15;

        private static Chronicle _index;
        private static string _indexText;
        private static string _newsText;
        private static int _askedDay = int.MinValue;
        private static DateTime _askedUtc;
        private static DateTime? _quietSince;
        private static bool _offered;
        private static string _knownTidings;

        internal static int Today => Campaign.Current == null ? 0 : (int)CampaignTime.Now.ToDays;

        internal static string OwnClan => (Hero.MainHero?.Clan ?? Clan.PlayerClan)?.StringId;

        /// <summary>Null until the first answer.</summary>
        internal static Chronicle Index
        {
            get
            {
                var text = SnsNet.Cached(LegendsNet.TopicIndex, "");
                if (string.IsNullOrEmpty(text)) return null;
                if (!ReferenceEquals(text, _indexText))
                {
                    _index = Chronicle.Read(text);
                    _indexText = text;
                }

                return _index;
            }
        }

        /// <summary>The short answer asked for once a campaign day; null until the first.</summary>
        internal static ChronicleNews News
        {
            get
            {
                var text = SnsNet.Cached(LegendsNet.TopicNews, "");
                return string.IsNullOrEmpty(text) ? null : ChronicleNews.Read(text);
            }
        }

        internal static void AskNews()
        {
            _askedDay = Today;
            _askedUtc = DateTime.UtcNow;
            SnsNet.Query(LegendsNet.TopicNews, "");
        }

        internal static Chronicle Year(int year)
        {
            var text = SnsNet.Cached(LegendsNet.TopicYear, Key(year));
            return string.IsNullOrEmpty(text) ? null : Chronicle.Read(text);
        }

        internal static void AskIndex() => SnsNet.Query(LegendsNet.TopicIndex, "");

        internal static void AskYear(int year) => SnsNet.Query(LegendsNet.TopicYear, Key(year));

        internal static void Reset()
        {
            _index = null;
            _indexText = null;
            _newsText = null;
            _askedDay = int.MinValue;
            _quietSince = null;
            _offered = false;
            _knownTidings = null;
        }

        internal static void Tick()
        {
            if (!Settings.On(K.Legends) || !SnsNet.Available) return;
            if (_askedDay != Today && (DateTime.UtcNow - _askedUtc).TotalSeconds > AskAgainSeconds) AskNews();
            var text = SnsNet.Cached(LegendsNet.TopicNews, "");
            if (string.IsNullOrEmpty(text) || _offered && ReferenceEquals(text, _newsText)) return;
            _newsText = text;
            var news = ChronicleNews.Read(text);
            Announce(news);
            if (_offered) return;
            if (news.HasRead)
            {
                _offered = true;
                return;
            }

            // The first time it opens by itself, once the player is on the map with nothing else going on.
            if (!PromotionQueue.IsQuiet() || MapIsBusy)
            {
                _quietSince = null;
                return;
            }

            _quietSince = _quietSince ?? DateTime.UtcNow;
            if ((DateTime.UtcNow - _quietSince.Value).TotalSeconds < 4) return;
            _offered = true;
            ChronicleWindow.Open();
            SnsNet.Send(LegendsNet.TopicOpened, "", "");
        }

        /// <summary>Automated runs open the book themselves.</summary>
        private static bool MapIsBusy => DevAutotest.AutotestFeature.IsActive && !DevAutotest.AutotestLegends.LetsTheBookOpen;

        /// <summary>A line on the map when somebody new has earned a name.</summary>
        private static void Announce(ChronicleNews news)
        {
            if (_knownTidings != null && news.Tidings.Length > 0 && news.Tidings != _knownTidings)
                InformationManager.DisplayMessage(new InformationMessage("The Chronicle: " + news.Tidings, Gold));
            _knownTidings = news.Tidings;
        }

        internal static readonly Color Gold = Color.FromUint(0xFFE4C59B);

        private static string Key(int year) => year.ToString(CultureInfo.InvariantCulture);
    }
}
