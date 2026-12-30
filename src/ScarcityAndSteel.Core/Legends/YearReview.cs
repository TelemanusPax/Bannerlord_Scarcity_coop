using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>What a finished year is remembered as, and its closing page.</summary>
    public static class YearReview
    {
        /// <summary>"The Year of ...": the loudest thing that happened.</summary>
        public static string Title(Chronicle book, int year)
        {
            var entries = book.OfYear(year);
            var battles = book.Battles.Where(each => ChronicleDate.Year(each.Day) == year).ToList();
            var fallen = battles.Sum(each => each.Lost);
            int Of(ChronicleKind kind) => entries.Count(each => each.Kind == kind);
            var greatest = battles.OrderByDescending(each => each.Total).FirstOrDefault();

            // A title is not given twice within ten years while there is another one for it.
            var recent = new HashSet<string>(book.YearTitles.Where(each => each.Key < year && each.Key >= year - 10).Select(each => each.Value), StringComparer.Ordinal);
            var ideas = new List<KeyValuePair<double, string>>();
            void Idea(double weight, params string[] titles)
            {
                if (weight <= 0) return;
                var fresh = titles.Where(each => !recent.Contains(each)).ToArray();
                ideas.Add(new KeyValuePair<double, string>(fresh.Length == 0 ? weight / 4 : weight, StableChoice.Of(fresh.Length == 0 ? titles : fresh, "year" + year)));
            }

            var realms = entries.Where(each => each.Kind == ChronicleKind.Realm).ToList();
            if (realms.Count > 0) Idea(6 + 2 * realms.Count, "The Year of Fallen Crowns", "The Year the Map Was Redrawn", "The Year of New Banners");
            if (greatest != null && greatest.Total >= 1500) Idea(greatest.Total / 250.0, "The Year of " + greatest.Name);
            Idea(fallen / 2500.0, "The Year of Crows", "The Red Year", "The Year of Full Graves");
            Idea(Of(ChronicleKind.Fief) / 4.0, "The Year of Broken Gates", "The Year of Ladders", "The Year of Changed Locks");
            Idea(Of(ChronicleKind.War) / 2.0, "The Year of Swords", "The Year of Many Wars", "The Year of Drums");
            Idea(Of(ChronicleKind.Death) / 4.0, "The Year of Black Banners", "The Mourning Year", "The Year of Empty Chairs", "The Year of Slow Bells");
            Idea((Of(ChronicleKind.Wedding) + Of(ChronicleKind.Birth)) / 8.0, "The Year of Cradles", "The Year of Weddings", "The Year of Long Feasts", "The Year of Rings", "The Dancing Year", "The Year of New Names");
            Idea(Of(ChronicleKind.Peace) / 3.0, "The Year of Handshakes", "The Year of Treaties", "The Year of Quiet Borders");
            if (ideas.Count == 0) return "The Quiet Year";
            return ideas.OrderByDescending(each => each.Key).ThenBy(each => each.Value, StringComparer.Ordinal).First().Value;
        }

        /// <summary>The closing lines of a year, most important first.</summary>
        public static List<string> Lines(Chronicle book, int year, string ownClan)
        {
            var lines = new List<string>();
            var entries = book.OfYear(year);
            var battles = book.Battles.Where(each => ChronicleDate.Year(each.Day) == year).ToList();
            if (battles.Count > 0)
            {
                var greatest = battles.OrderByDescending(each => each.Total).First();
                lines.Add((battles.Count == 1 ? "One great battle was" : BattleProse.Number(battles.Count) + " great battles were") + " fought, and " +
                          BattleProse.Number(battles.Sum(each => each.Lost)) + " soldiers fell in them.");
                if (battles.Count > 1) lines.Add("The greatest was " + greatest.Name + ", with " + BattleProse.Number(greatest.Total) + " on the field.");
                var own = battles.Where(each => each.Concerns(ownClan)).ToList();
                if (own.Count > 0) lines.Add("Your house stood in " + (own.Count == 1 ? "one of them" : BattleProse.Number(own.Count) + " of them") + ".");
            }

            foreach (var change in Changes(book, year).Take(3))
            {
                lines.Add("The " + change.Key + (change.Value > 0 ? " gained " : " lost ") + Fiefs(Math.Abs(change.Value)) + ".");
            }

            void Count(ChronicleKind kind, string one, string more)
            {
                var number = entries.Count(each => each.Kind == kind);
                if (number > 0) lines.Add(number == 1 ? one : string.Format(CultureInfo.InvariantCulture, more, number));
            }

            Count(ChronicleKind.War, "One war was declared.", "{0} wars were declared.");
            Count(ChronicleKind.Death, "One death was written down.", "{0} deaths were written down.");
            Count(ChronicleKind.Legend, "One lord earned a name.", "{0} lords earned a name.");
            Count(ChronicleKind.Peace, "One treaty was made or broken.", "{0} treaties were made or broken.");
            Count(ChronicleKind.Wedding, "There was one wedding to speak of.", "There were {0} weddings.");
            Count(ChronicleKind.Birth, "One child was born to a great house.", "{0} children were born to the great houses.");
            if (lines.Count == 0) lines.Add("The ink stayed dry. May there be more such years.");
            return lines;
        }

        /// <summary>Fiefs won and lost over the year by realm name, the largest change first.</summary>
        public static List<KeyValuePair<string, int>> Changes(Chronicle book, int year)
        {
            var from = ChronicleDate.FirstDay(year);
            var to = from + ChronicleDate.DaysInYear;
            var changes = new List<KeyValuePair<string, int>>();
            foreach (var realm in book.Standings.Where(each => each.Day >= from && each.Day <= to).GroupBy(each => each.Realm))
            {
                var ordered = realm.OrderBy(each => each.Day).ToList();
                var change = ordered[ordered.Count - 1].Fiefs - ordered[0].Fiefs;
                if (change != 0 && book.Realms.TryGetValue(realm.Key, out var name)) changes.Add(new KeyValuePair<string, int>(name.Name, change));
            }

            return changes.OrderByDescending(each => Math.Abs(each.Value)).ThenBy(each => each.Key, StringComparer.Ordinal).ToList();
        }

        private static string Fiefs(int number) => number == 1 ? "one fief" : number.ToString(CultureInfo.InvariantCulture) + " fiefs";
    }
}
