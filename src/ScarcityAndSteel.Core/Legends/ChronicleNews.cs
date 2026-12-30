using System;
using System.Globalization;
using System.Linq;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>What a player's game asks for once a campaign day: a few lines, where the whole index can be a hundred.</summary>
    public sealed class ChronicleNews
    {
        /// <summary>Whether this player has opened the book before.</summary>
        public bool HasRead;

        /// <summary>The last year that is over, 0 for none, and what it is remembered as.</summary>
        public int LastYear;
        public string LastTitle = "";

        /// <summary>The newest entry about somebody who earned a name.</summary>
        public string Tidings = "";

        public static ChronicleNews Of(Chronicle book, string playerId)
        {
            var news = new ChronicleNews();
            if (book == null || book.Begun <= 0) return news;
            news.HasRead = playerId != null && book.Readers.Contains(playerId);
            if (book.YearTitles.Count > 0)
            {
                news.LastYear = book.YearTitles.Keys.Max();
                news.LastTitle = book.YearTitles[news.LastYear];
            }

            news.Tidings = book.Entries.LastOrDefault(each => each.Kind == ChronicleKind.Legend)?.Text ?? "";
            return news;
        }

        public string Write()
            => (HasRead ? "1" : "0") + "\n" + LastYear.ToString(CultureInfo.InvariantCulture) + "\n" + LastTitle + "\n" + Tidings;

        public static ChronicleNews Read(string text)
        {
            var lines = (text ?? "").Split('\n');
            string Line(int at) => at < lines.Length ? lines[at].TrimEnd('\r') : "";
            int.TryParse(Line(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var year);
            return new ChronicleNews { HasRead = Line(0) == "1", LastYear = year, LastTitle = Line(2), Tidings = Line(3) };
        }
    }
}
