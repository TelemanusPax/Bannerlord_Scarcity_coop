using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ScarcityAndSteel.Core.Legends
{
    public enum BattleSort
    {
        Field,
        Storm,
        SallyOut,
        Relief,

        /// <summary>Between ships (War Sails).</summary>
        Sea,
    }

    /// <summary>One finished battle as the game reports it, in names and numbers.</summary>
    public sealed class BattleFacts
    {
        public int Day;
        public BattleSort Sort;

        /// <summary>The settlement it was fought over or nearest to.</summary>
        public string Place = "";

        /// <summary>The commanders, with their epithets; empty when a side had none.</summary>
        public string Attacker = "";
        public string Defender = "";

        /// <summary>The realms or clans they fought for, as they are used after "the" ("Khuzaits"), or empty.</summary>
        public string AttackerRealm = "";
        public string DefenderRealm = "";
        public int Attackers;
        public int Defenders;
        public int AttackersLost;
        public int DefendersLost;
        public bool AttackerWon;

        public int Total => Attackers + Defenders;

        public int Winners => AttackerWon ? Attackers : Defenders;

        public int Losers => AttackerWon ? Defenders : Attackers;

        public int WinnersLost => AttackerWon ? AttackersLost : DefendersLost;

        public int LosersLost => AttackerWon ? DefendersLost : AttackersLost;

        /// <summary>
        /// Large enough for a name, and a battle rather than a hunt: the smaller side has to count too. 890 soldiers after
        /// 14 looters are no Great Battle.
        /// </summary>
        public bool IsWorthAName(int least)
        {
            var smaller = Math.Min(Attackers, Defenders);
            return Total >= least && smaller >= Math.Min(50, least / 4) && smaller * 10 >= Math.Max(Attackers, Defenders);
        }

        /// <summary>The winner had to face half again as many.</summary>
        public bool AgainstOdds => Winners > 0 && Losers >= 1.5 * Winners;
    }

    /// <summary>Names battles and tells of them.</summary>
    public static class BattleProse
    {
        public const int Great = 1000;

        /// <summary>"the Fall of Sargot", "the Second Battle of Ortysia"; numbered among the names already in the book.</summary>
        public static string Name(BattleFacts battle, IEnumerable<string> known)
        {
            string plain;
            switch (battle.Sort)
            {
                case BattleSort.Storm:
                    plain = (battle.AttackerWon ? "Fall of " : "Defence of ") + battle.Place;
                    break;
                case BattleSort.SallyOut:
                    plain = "Sally from " + battle.Place;
                    break;
                case BattleSort.Relief:
                    plain = "Relief of " + battle.Place;
                    break;
                case BattleSort.Sea:
                    plain = (battle.Total >= Great ? "Great Sea Battle off " : "Sea Battle off ") + battle.Place;
                    break;
                default:
                    plain = (battle.Total >= Great ? "Great Battle of " : "Battle of ") + battle.Place;
                    break;
            }

            var before = known.Count(each => each == "the " + plain || each.EndsWith(" " + plain, StringComparison.Ordinal) && IsOrdinal(each));
            return "the " + (before == 0 ? "" : Ordinal(before + 1) + " ") + plain;
        }

        public static string Ordinal(int number)
        {
            string[] words = { "", "First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Tenth" };
            if (number >= 1 && number < words.Length) return words[number];
            var end = number % 100 >= 11 && number % 100 <= 13 ? "th" : number % 10 == 1 ? "st" : number % 10 == 2 ? "nd" : number % 10 == 3 ? "rd" : "th";
            return number.ToString(CultureInfo.InvariantCulture) + end;
        }

        private static bool IsOrdinal(string name)
        {
            var words = name.Split(' ');
            if (words.Length < 3 || words[0] != "the") return false;
            for (var i = 2; i <= 10; i++) if (words[1] == Ordinal(i)) return true;
            return words[1].Length > 2 && char.IsDigit(words[1][0]);
        }

        public static string Tell(BattleFacts battle, string name)
        {
            var seed = name + battle.Day.ToString(CultureInfo.InvariantCulture);
            var winner = Side(battle.AttackerWon ? battle.Attacker : battle.Defender, battle.AttackerWon ? battle.AttackerRealm : battle.DefenderRealm);
            var loser = Side(battle.AttackerWon ? battle.Defender : battle.Attacker, battle.AttackerWon ? battle.DefenderRealm : battle.AttackerRealm);
            var text = Capital(name) + ". " + string.Format(CultureInfo.InvariantCulture, StableChoice.Of(Openings(battle), seed), winner, loser, battle.Place,
                Number(battle.Winners), Number(battle.Losers));
            text = Regex.Replace(text, @"(?<=[.] )\p{Ll}", each => each.Value.ToUpperInvariant());
            return text + " " + string.Format(CultureInfo.InvariantCulture, StableChoice.Of(Costs(battle), seed + "cost"), Number(battle.WinnersLost),
                Number(battle.LosersLost), Number(battle.WinnersLost + battle.LosersLost));
        }

        /// <summary>How much room it deserves in the book.</summary>
        public static int Weight(BattleFacts battle)
            => Math.Min(95, 25 + battle.Total / 30 + (battle.AgainstOdds ? 12 : 0) + (battle.Sort == BattleSort.Storm ? 8 : 0));

        private static string[] Openings(BattleFacts battle)
        {
            if (battle.Sort == BattleSort.Storm && battle.AttackerWon)
            {
                return new[]
                {
                    "{0} came over the walls of {2} with {3} and took it from {1}.",
                    "The gates of {2} gave way before {0}. {1} held it with {4}, and it was not enough.",
                    "With {3} at the ladders, {0} stormed {2} and threw down the banner of {1}.",
                };
            }

            if (battle.Sort == BattleSort.Storm)
            {
                return new[]
                {
                    "{1} threw {4} at the walls of {2}. {0} held them with {3}.",
                    "The ladders went up at {2} and came down again: {0} kept the walls against {1}.",
                    "{2} stood. {0} met {1} on the battlements and sent them back into the ditch.",
                };
            }

            if (battle.Sort == BattleSort.Sea)
            {
                if (battle.AgainstOdds)
                {
                    return new[]
                    {
                        "{0} had {3} aboard against {4}, and won. {1} still does not know how.",
                        "Outnumbered, {3} against {4}, {0} boarded the ships of {1} off {2} and swept the decks.",
                    };
                }

                return new[]
                {
                    "{0} met {1} on the water off {2}, {3} against {4}, and kept the sea.",
                    "Off {2} the ships of {0} and {1} came together, and it was {1} who lost the decks.",
                    "{0} caught {1} off {2}, threw the hooks across and did not let go.",
                };
            }

            if (battle.Sort != BattleSort.Field)
            {
                return new[]
                {
                    "Before the walls of {2}, {0} drove off {1}.",
                    "{0} and {1} fought in the siege lines around {2}, and {0} kept the field.",
                };
            }

            if (battle.AgainstOdds)
            {
                return new[]
                {
                    "{0} had {3} against {4}, and won. {1} still does not know how.",
                    "Nobody gave {0} a chance with {3} against the {4} of {1}. They should have.",
                    "Outnumbered, {3} against {4}, {0} broke {1} near {2}.",
                };
            }

            return new[]
            {
                "{0} met {1} near {2}, {3} against {4}, and held the field at dusk.",
                "Near {2} the lines of {0} and {1} came together, and it was {1} who broke.",
                "{0} caught {1} near {2} and did not let go.",
                "{1} gave battle near {2} with {4}. {0} had {3}, and the better of the day.",
            };
        }

        private static string[] Costs(BattleFacts battle)
        {
            var share = battle.Total <= 0 ? 0 : (battle.WinnersLost + battle.LosersLost) / (double)battle.Total;
            if (battle.Winners > 0 && battle.WinnersLost >= 0.45 * battle.Winners)
            {
                return new[]
                {
                    "It cost the victors {0}, the beaten {1}; few cheered.",
                    "{0} of the victors fell for it. Another such victory would be the end of them.",
                };
            }

            if (battle.WinnersLost == 0) return new[] { "The beaten lost {1}, the victors nobody.", "{1} fell, and all of them on the same side." };

            if (battle.Winners > 0 && battle.WinnersLost <= 0.1 * battle.Winners && battle.LosersLost >= 0.5 * battle.Losers)
            {
                return new[]
                {
                    "{1} fell on the losing side and only {0} on the other. It was less a battle than a harvest.",
                    "The victors lost {0}. The beaten lost {1}.",
                };
            }

            if (share >= 0.6) return new[] { "{2} fell that day, and the crows came from three provinces.", "{2} did not rise again: {0} of the victors, {1} of the beaten." };
            return new[] { "{0} of the victors fell, and {1} of the beaten.", "The dead and wounded: {0} on one side, {1} on the other." };
        }

        public static string Side(string commander, string realm)
        {
            if (string.IsNullOrEmpty(commander)) return string.IsNullOrEmpty(realm) ? "a leaderless band" : "the " + realm;
            return string.IsNullOrEmpty(realm) ? commander : commander + " of the " + realm;
        }

        /// <summary>A clan without a realm, to follow "the": "clan Comnos", "house of Phorys" for "Phorys' Clan", "rebels of Sargot".</summary>
        public static string House(string clan)
        {
            if (string.IsNullOrEmpty(clan)) return "";
            var match = Regex.Match(clan, "^(.+?)['\u2019]s? (Clan|rebels|Rebels)$");
            if (!match.Success) return "clan " + clan;
            return (match.Groups[2].Value == "Clan" ? "house of " : "rebels of ") + match.Groups[1].Value;
        }

        /// <summary>One sentence for a wedding, told from its day and names.</summary>
        public static string Wedding(string one, string oneRealm, string two, string twoRealm, int day)
        {
            if (oneRealm != twoRealm) return Side(one, oneRealm) + " and " + Side(two, twoRealm) + " were wed.";
            var both = one + " and " + two + (oneRealm.Length == 0 ? "" : " of the " + oneRealm);
            return StableChoice.Of(new[] { both + " were wed.", both + " were married.", both + " joined hands before witnesses." }, one + two + day.ToString(CultureInfo.InvariantCulture));
        }

        public static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        public static string Capital(string text) => string.IsNullOrEmpty(text) ? "" : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }
}
