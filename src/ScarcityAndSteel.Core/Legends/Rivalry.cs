using System;
using System.Globalization;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>
    /// What stands between one lord and one player: who beat whom, where, and how deep it goes. It only grows; it ends
    /// with a death.
    /// </summary>
    public sealed class Rivalry
    {
        public string LordId = "";
        public string PlayerId = "";
        public string LordName = "";
        public string PlayerName = "";
        public int LordWins;
        public int PlayerWins;

        /// <summary>Times the lord took the player prisoner.</summary>
        public int LordCaptures;

        /// <summary>Times the player took the lord prisoner.</summary>
        public int PlayerCaptures;

        public int LastDay;
        public string LastPlace = "";
        public bool LordWonLast;

        /// <summary>The level the chronicle has already told of.</summary>
        public int Told;

        public bool Ended;

        public int Meetings => LordWins + PlayerWins;

        /// <summary>A lord who beat you weighs more than one you beat, and a dungeon more than either.</summary>
        public int Grudge => 3 * LordWins + PlayerWins + 3 * LordCaptures + PlayerCaptures;

        /// <summary>0 nothing yet, 1 rival, 2 sworn enemy, 3 nemesis.</summary>
        public int Level => Grudge >= 10 ? 3 : Grudge >= 6 ? 2 : Grudge >= 3 ? 1 : 0;

        public string Title => TitleOf(Level);

        public static string TitleOf(int level) => level >= 3 ? "Nemesis" : level == 2 ? "Sworn enemy" : level == 1 ? "Rival" : "Acquaintance";

        /// <summary>"They beat you 3 times, you beat them once. Last met at Sargot."</summary>
        public string Tell(int today)
        {
            var text = LordWins == 0 ? "They have never beaten you" : "They beat you " + Times(LordWins);
            text += PlayerWins == 0 ? "; you have yet to beat them." : "; you beat them " + Times(PlayerWins) + ".";
            if (LordCaptures > 0) text += " They held you prisoner " + Times(LordCaptures) + ".";
            if (PlayerCaptures > 0) text += " You held them prisoner " + Times(PlayerCaptures) + ".";
            if (LastPlace.Length > 0) text += " Last met near " + LastPlace + ", " + Ago(today - LastDay) + ".";
            return text;
        }

        public static string Times(int number) => number == 1 ? "once" : number == 2 ? "twice" : number.ToString(CultureInfo.InvariantCulture) + " times";

        public static string Ago(int days)
        {
            if (days <= 1) return "only yesterday";
            if (days < ChronicleDate.DaysInSeason) return days.ToString(CultureInfo.InvariantCulture) + " days ago";
            if (days < ChronicleDate.DaysInYear) return days < 2 * ChronicleDate.DaysInSeason ? "a season ago" : (days / ChronicleDate.DaysInSeason).ToString(CultureInfo.InvariantCulture) + " seasons ago";
            var years = days / ChronicleDate.DaysInYear;
            return years == 1 ? "a year ago" : years.ToString(CultureInfo.InvariantCulture) + " years ago";
        }

        /// <summary>Extra daily troop XP of a rival's party, as a factor: they drill for the next meeting.</summary>
        public static double DrillFactor(int level, double percentPerLevel) => 1 + Math.Max(0, Math.Min(3, level)) * Math.Max(0, percentPerLevel) / 100;

        /// <summary>Renown for beating one.</summary>
        public static int Renown(int level, int perLevel) => Math.Max(0, Math.Min(3, level)) * Math.Max(0, perLevel);
    }

    /// <summary>What a rival calls across the field before a battle.</summary>
    public static class RivalWords
    {
        private static readonly string[] TheyWonLast =
        {
            "You ran at {1}, {0}. There is nowhere left to run.",
            "I still have your banner from {1}. I came for the rest.",
            "{0}! Did {1} teach you nothing?",
            "At {1} I let you live. I have regretted it since.",
            "Back again, {0}? My men have not finished singing about {1}.",
        };

        private static readonly string[] YouWonLast =
        {
            "For {1}, {0}. For every man you buried there.",
            "You had luck at {1}. Luck runs out.",
            "I have thought of {1} every night, {0}. Tonight I sleep.",
            "Look well at my line, {0}. It is not the one you broke at {1}.",
            "I owe you for {1}. I pay my debts.",
        };

        private static readonly string[] YouHeldThem =
        {
            "I learned your face through the bars of a cell, {0}. Now learn mine.",
            "Your dungeon was cold, {0}. The ground is colder.",
            "You should have asked no ransom for me, {0}.",
        };

        private static readonly string[] TheyHeldYou =
        {
            "Your old cell is swept and ready, {0}.",
            "I had you in chains once, {0}. This time I bring heavier ones.",
            "Shall we settle your ransom now, {0}, and spare the men?",
        };

        private static readonly string[] Nemeses =
        {
            "It ends here, {0}. One of us is a song by nightfall.",
            "Of all the lords of Calradia, {0}, it was always going to be you.",
            "They will tell this story without one of us, {0}.",
            "No more seasons, {0}. No more ransoms. Today.",
        };

        /// <summary>Null when they have nothing to say to each other.</summary>
        public static string Before(Rivalry rivalry, int today)
        {
            if (rivalry == null || rivalry.Ended || rivalry.Level < 1) return null;
            var seed = rivalry.LordId + "|" + rivalry.PlayerId + "|" + today.ToString(CultureInfo.InvariantCulture);
            var roll = StableChoice.Hash(seed + "|what") % 3;
            var place = rivalry.LastPlace.Length > 0 ? rivalry.LastPlace : "our last meeting";
            string[] from;
            if (rivalry.Level >= 3 && roll != 0) from = Nemeses;
            else if (rivalry.LordCaptures > 0 && roll == 1) from = TheyHeldYou;
            else if (rivalry.PlayerCaptures > 0 && roll == 1) from = YouHeldThem;
            else from = rivalry.LordWonLast ? TheyWonLast : YouWonLast;
            return string.Format(CultureInfo.InvariantCulture, StableChoice.Of(from, seed), rivalry.PlayerName, place);
        }
    }
}
