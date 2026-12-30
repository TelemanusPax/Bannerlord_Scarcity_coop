using System;
using System.Globalization;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>The campaign's calendar from a day number (CampaignTime.ToDays): 4 seasons of 21 days, 84 days a year.</summary>
    public static class ChronicleDate
    {
        public const int DaysInSeason = 21;
        public const int DaysInYear = 4 * DaysInSeason;

        private static readonly string[] Seasons = { "Spring", "Summer", "Autumn", "Winter" };

        public static int Year(int day) => (int)Math.Floor(day / (double)DaysInYear);

        public static int FirstDay(int year) => year * DaysInYear;

        public static int SeasonIndex(int day) => (day - FirstDay(Year(day))) / DaysInSeason;

        public static string Season(int day) => Seasons[SeasonIndex(day)];

        public static int DayOfSeason(int day) => (day - FirstDay(Year(day))) % DaysInSeason + 1;

        /// <summary>"Spring 13".</summary>
        public static string Short(int day) => Season(day) + " " + DayOfSeason(day).ToString(CultureInfo.InvariantCulture);

        /// <summary>"Spring 13, 1093".</summary>
        public static string Long(int day) => Short(day) + ", " + Year(day).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>A choice that is the same on every machine and in every session for the same words (string.GetHashCode isn't promised to be).</summary>
    public static class StableChoice
    {
        public static uint Hash(string text)
        {
            uint hash = 2166136261;
            foreach (var c in text ?? "")
            {
                hash ^= c;
                hash *= 16777619;
            }

            hash ^= hash >> 15;
            hash *= 2246822519;
            return hash ^ (hash >> 13);
        }

        public static string Of(string[] choices, string seed) => choices[(int)(Hash(seed) % (uint)choices.Length)];
    }
}
