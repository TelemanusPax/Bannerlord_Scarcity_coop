using System;
using System.Globalization;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// The book between the authority and a player's game: some lines of news once a campaign day, the index (years, battles, names, rivals, realms) and one year's
    /// entries at a time, each the chronicle's own text cut to what the co-op channel can carry in one answer.
    /// </summary>
    internal static class LegendsNet
    {
        internal const string TopicNews = "legends.news";
        internal const string TopicIndex = "legends.index";
        internal const string TopicYear = "legends.year";
        internal const string TopicOpened = "legends.opened";

        /// <summary>An answer travels as at most 200 chat lines of about 200 characters, and some characters take three.</summary>
        internal const int MostCharacters = 24000;

        private const int MostBattles = 60;
        private const int MostLords = 60;
        private const int MostStandings = 24;

        internal static void Register()
        {
            SnsNet.OnQuery(TopicNews, request => ChronicleNews.Of(ChronicleBehavior.Current?.Ready(), request.Sender?.StringId).Write());
            SnsNet.OnQuery(TopicIndex, request => Index(ChronicleBehavior.Current?.Ready(), request.Sender?.StringId));
            SnsNet.OnQuery(TopicYear, request => Year(ChronicleBehavior.Current?.Ready(), request.Key));
            SnsNet.OnRequest(TopicOpened, request =>
            {
                ChronicleBehavior.Current?.Ready()?.Readers.Add(request.Sender.StringId);
                return null;
            });
        }

        internal static string Index(Chronicle book, string playerId)
        {
            if (book == null || book.Begun <= 0) return "";
            var index = new Chronicle { Begun = book.Begun };
            foreach (var realm in book.Realms) index.Realms[realm.Key] = realm.Value;
            foreach (var title in book.YearTitles) index.YearTitles[title.Key] = title.Value;
            if (playerId != null && book.Readers.Contains(playerId)) index.Readers.Add(playerId);
            index.Battles.AddRange(book.Battles.OrderByDescending(each => each.Total).Take(MostBattles).OrderBy(each => each.Day));
            foreach (var lord in book.Lords.Values.Where(each => each.Epithet.Length > 0 || each.Fame >= 4).OrderByDescending(each => each.Fame).Take(MostLords)) index.Lords[lord.Id] = lord;
            index.Rivals.AddRange(book.Rivals.Where(each => each.PlayerId == playerId && each.Level > 0).OrderByDescending(each => each.Grudge).Take(30));
            var days = book.Standings.Select(each => each.Day).Distinct().OrderByDescending(each => each).Take(MostStandings).ToList();
            index.Standings.AddRange(book.Standings.Where(each => days.Contains(each.Day)));

            var text = index.Write();
            while (text.Length > MostCharacters && index.Battles.Count + index.Lords.Count > 10)
            {
                if (index.Battles.Count > 0) index.Battles.Remove(index.Battles.OrderBy(each => each.Total).First());
                if (index.Lords.Count > 0) index.Lords.Remove(index.Lords.Values.OrderBy(each => each.Fame).First().Id);
                text = index.Write();
            }

            return text;
        }

        internal static string Year(Chronicle book, string key)
        {
            if (book == null || !int.TryParse(key, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var year)) return "";
            var page = new Chronicle { Begun = Math.Max(1, book.Begun) };
            var length = 0;
            foreach (var entry in book.OfYear(year).OrderByDescending(each => each.Weight))
            {
                length += entry.Text.Length + entry.Clans.Length + 20;
                if (length > MostCharacters) break;
                page.Entries.Add(entry);
            }

            page.Entries.Sort((a, b) => a.Day.CompareTo(b.Day));
            return page.Write();
        }
    }
}
