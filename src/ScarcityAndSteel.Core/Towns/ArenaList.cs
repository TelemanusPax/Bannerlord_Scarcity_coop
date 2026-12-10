using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Core.Towns
{
    /// <summary>One town holding a tournament, as the arena's tournament list shows it (towns.arena_info).</summary>
    public sealed class ArenaListing
    {
        /// <summary>The town's settlement StringId.</summary>
        public string TownId;

        public string TownName;

        /// <summary>The prize's name, or null or empty when none is announced.</summary>
        public string PrizeName;

        /// <summary>The player's party is in this town.</summary>
        public bool IsHere;

        /// <summary>The game's map tracker follows this town.</summary>
        public bool IsTracked;

        /// <summary>Map distance from the player's town; NaN or negative when unknown.</summary>
        public double Distance = double.NaN;

        /// <summary>Hours of travel at the party's speed (<see cref="ArenaList.TravelHours"/>); negative when unknown.</summary>
        public int TravelHours = -1;

        /// <summary>Days until the game ends the tournament at the latest (<see cref="ArenaList.DaysLeft"/>); negative when unknown.</summary>
        public double DaysLeft = -1;

        /// <summary>The tournament runs to its last day (towns.tournaments on); otherwise the game may end it a little sooner.</summary>
        public bool RunsFullLength;

        /// <summary>The name of the town's realm or clan, or null.</summary>
        public string FactionName;

        /// <summary>The town's realm is at war with the player's.</summary>
        public bool AtWar;
    }

    /// <summary>
    /// The arena's list of towns holding a tournament (towns.arena_info): order, wording and the popup's texts. Pure;
    /// the game side fills <see cref="ArenaListing"/>s from the tournament list (Coop keeps a player's copy in step with
    /// the host's) and shows the game's own selection popup.
    /// </summary>
    public static class ArenaList
    {
        public const int HoursPerDay = 24;

        /// <summary>Longer than this (a game year) is not a real trip: the distance or the speed is wrong.</summary>
        public const int MaxTravelHours = 84 * HoursPerDay;

        /// <summary>Distances at or above this are the game's "no path" values, not real ones.</summary>
        public const double MaxDistance = 1e7;

        public const string PopupTitle = "Tournaments";
        public const string TrackButton = "Track / untrack";
        public const string CloseButton = "Close";
        public const string NoneElsewhere = "No other town is holding a tournament right now.";

        public static bool KnownDistance(double distance)
            => !double.IsNaN(distance) && !double.IsInfinity(distance) && distance >= 0 && distance < MaxDistance;

        /// <summary>
        /// Hours of travel, as the game's own "distance by time" texts count them: map distance over the party's speed (map
        /// units per hour), rounded up. -1 when the distance or the speed is unknown or the trip would take over a year.
        /// </summary>
        public static int TravelHours(double distance, double speed)
        {
            if (!KnownDistance(distance) || double.IsNaN(speed) || double.IsInfinity(speed) || speed <= 0) return -1;
            var hours = Math.Ceiling(distance / speed);
            return hours > MaxTravelHours ? -1 : (int)hours;
        }

        /// <summary>Exact travel time: "under an hour", "5 hours", "1 day", "2 days 3 hours"; null when unknown.</summary>
        public static string TravelText(int hours)
        {
            if (hours < 0) return null;
            if (hours == 0) return "under an hour";
            if (hours < HoursPerDay) return Hours(hours);
            var days = hours / HoursPerDay;
            var rest = hours % HoursPerDay;
            var text = days == 1 ? "1 day" : days.ToString(CultureInfo.InvariantCulture) + " days";
            return rest == 0 ? text : text + " " + Hours(rest);
        }

        /// <summary>
        /// Short travel time for the list's lines: hours under a day, else days to the nearest half day ("about 1.5 days").
        /// Null when unknown.
        /// </summary>
        public static string TravelShort(int hours)
        {
            if (hours < HoursPerDay) return TravelText(hours);
            var halfDays = Math.Max(2, (int)Math.Round(hours / (HoursPerDay / 2.0), MidpointRounding.AwayFromZero));
            if (halfDays == 2) return "about 1 day";
            var days = halfDays / 2;
            return "about " + days.ToString(CultureInfo.InvariantCulture) + (halfDays % 2 == 1 ? ".5" : string.Empty) + " days";
        }

        /// <summary>The map distance in words, for when the party's speed is unknown: "152 map units"; null when unknown.</summary>
        public static string DistanceText(double distance)
            => KnownDistance(distance)
                ? Math.Round(distance, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + " map units"
                : null;

        /// <summary>"5 hours away" (short or exact travel time), else the map distance, else null.</summary>
        public static string Away(ArenaListing listing, bool shortForm)
        {
            if (listing == null) return null;
            var travel = shortForm ? TravelShort(listing.TravelHours) : TravelText(listing.TravelHours);
            if (travel != null) return travel + " away";
            var distance = DistanceText(listing.Distance);
            return distance != null ? distance + " away" : null;
        }

        /// <summary>The player's town first, then nearest first; towns at an unknown distance last; then by name.</summary>
        public static List<ArenaListing> Order(IEnumerable<ArenaListing> listings)
            => (listings ?? Enumerable.Empty<ArenaListing>())
                .Where(l => l != null)
                .OrderBy(l => l.IsHere ? 0 : 1)
                .ThenBy(l => KnownDistance(l.Distance) ? 0 : 1)
                .ThenBy(l => KnownDistance(l.Distance) ? l.Distance : 0)
                .ThenBy(l => Name(l), StringComparer.OrdinalIgnoreCase)
                .ThenBy(l => l.TownId ?? string.Empty, StringComparer.Ordinal)
                .ToList();

        /// <summary>How many towns other than the player's hold a tournament (the arena option's number).</summary>
        public static int CountElsewhere(IEnumerable<ArenaListing> listings)
            => (listings ?? Enumerable.Empty<ArenaListing>()).Count(l => l != null && !l.IsHere);

        /// <summary>Days until the game ends a tournament at the latest: its length less the days it has run. -1 when unknown.</summary>
        public static double DaysLeft(double elapsedDays, int lengthDays)
        {
            if (double.IsNaN(elapsedDays) || double.IsInfinity(elapsedDays) || lengthDays <= 0) return -1;
            return Math.Max(0, lengthDays - Math.Max(0, elapsedDays));
        }

        /// <summary>Whether the trip there takes longer than the tournament has left.</summary>
        public static bool MayEndFirst(ArenaListing listing)
            => listing != null && !listing.IsHere && listing.TravelHours >= 0 && listing.DaysLeft >= 0
               && listing.TravelHours / (double)HoursPerDay > listing.DaysLeft;

        /// <summary>"The tournament ends in about 12 days." (it runs its full length) or "... within 12 days, perhaps sooner."</summary>
        public static string EndText(double daysLeft, bool runsFullLength)
        {
            if (double.IsNaN(daysLeft) || double.IsInfinity(daysLeft) || daysLeft < 0) return null;
            if (daysLeft < 1) return "The tournament ends within a day.";
            if (runsFullLength)
            {
                var days = Math.Max(1, (int)Math.Round(daysLeft, MidpointRounding.AwayFromZero));
                return days == 1 ? "The tournament ends in about a day." : "The tournament ends in about " + days + " days.";
            }

            return "The tournament ends within " + (int)Math.Ceiling(daysLeft) + " days, perhaps sooner.";
        }

        public static string PrizeLine(ArenaListing listing)
            => "Prize: " + (string.IsNullOrWhiteSpace(listing?.PrizeName) ? "not announced yet" : listing.PrizeName.Trim());

        /// <summary>
        /// The list's line for a town, two rows: "Sargot, 5 hours away (tracked)" or "Pravend (you are here)", then
        /// "Prize: Vlandian Banded Mail".
        /// </summary>
        public static string Title(ArenaListing listing)
        {
            if (listing == null) return string.Empty;
            var text = new StringBuilder(Name(listing));
            var marks = new List<string>();
            if (listing.IsHere)
            {
                marks.Add("you are here");
            }
            else
            {
                var away = Away(listing, true);
                if (away != null) text.Append(", ").Append(away);
            }

            if (listing.IsTracked) marks.Add("tracked");
            if (marks.Count > 0) text.Append(" (").Append(string.Join(", ", marks)).Append(')');
            return text.Append('\n').Append(PrizeLine(listing)).ToString();
        }

        /// <summary>The line's tooltip: exact travel time, when the tournament ends, the town's realm and what picking it does.</summary>
        public static string Hint(ArenaListing listing)
        {
            if (listing == null) return string.Empty;
            var lines = new List<string> { PrizeLine(listing) + "." };
            if (listing.IsHere)
            {
                lines.Add("You are in " + Name(listing) + ".");
            }
            else
            {
                var exact = TravelText(listing.TravelHours);
                var distance = DistanceText(listing.Distance);
                lines.Add(exact != null ? Capitalise(exact) + " away at your party's current speed."
                    : distance != null ? Capitalise(distance) + " away." : "Distance unknown.");
            }

            var end = EndText(listing.DaysLeft, listing.RunsFullLength);
            if (end != null) lines.Add(end);
            if (MayEndFirst(listing)) lines.Add("It may be over before you get there.");
            if (!string.IsNullOrWhiteSpace(listing.FactionName))
                lines.Add(Name(listing) + " belongs to " + listing.FactionName.Trim() + (listing.AtWar ? ", which is at war with you." : "."));
            if (listing.IsTracked) lines.Add("Tracked on the map: pick it to stop tracking it.");
            else if (!listing.IsHere) lines.Add("Pick it to track it on the map.");
            return string.Join("\n", lines);
        }

        /// <summary>The popup's text above the list.</summary>
        public static string Description(int elsewhere, bool hereHasTournament)
        {
            var text = new StringBuilder();
            if (!hereHasTournament) text.Append("There is no tournament here right now. ");
            if (elsewhere <= 0) return text.Append(NoneElsewhere).ToString();
            text.Append(elsewhere == 1 ? "1 other town is" : elsewhere.ToString(CultureInfo.InvariantCulture) + " other towns are")
                .Append(" holding a tournament, nearest first. Pick a town to track it on the map, or a tracked town to stop tracking it.");
            return text.ToString();
        }

        /// <summary>The arena option's tooltip.</summary>
        public static string OptionTooltip(int elsewhere)
            => elsewhere <= 0 ? NoneElsewhere
                : elsewhere == 1 ? "1 other town is holding a tournament: see how far it is and its prize, and track it on the map."
                : elsewhere.ToString(CultureInfo.InvariantCulture)
                  + " other towns are holding a tournament: see how far they are and their prizes, and track one on the map.";

        /// <summary>The message after tracking a town; <paramref name="listing"/> is null when its tournament has just ended.</summary>
        public static string TrackedMessage(string townName, ArenaListing listing)
        {
            var name = string.IsNullOrWhiteSpace(townName) ? "the town" : townName.Trim();
            if (listing == null) return "Tracking " + name + " on the map. Its tournament has just ended.";
            var parts = new List<string>();
            var away = listing.IsHere ? null : Away(listing, false);
            if (away != null) parts.Add(away);
            parts.Add(string.IsNullOrWhiteSpace(listing.PrizeName) ? "prize not announced yet" : "prize " + listing.PrizeName.Trim());
            return "Tracking " + name + " on the map: " + string.Join(", ", parts) + ".";
        }

        /// <summary>
        /// The message after untracking a town. The game's tracker counts its trackers, so a town a quest also tracks
        /// <paramref name="stillMarked"/> stays marked.
        /// </summary>
        public static string UntrackedMessage(string townName, bool stillMarked = false)
        {
            var name = string.IsNullOrWhiteSpace(townName) ? "the town" : townName.Trim();
            return stillMarked
                ? "Stopped tracking " + name + ". It stays marked on the map because something else, such as a quest, tracks it too."
                : "Stopped tracking " + name + " on the map.";
        }

        private static string Name(ArenaListing listing)
            => !string.IsNullOrWhiteSpace(listing.TownName) ? listing.TownName.Trim() : listing.TownId ?? "?";

        private static string Hours(int hours) => hours == 1 ? "1 hour" : hours.ToString(CultureInfo.InvariantCulture) + " hours";

        private static string Capitalise(string text)
            => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }

    /// <summary>
    /// "Once per visit": the tournament list pops up when the player chooses "Go to the arena", and not again until they
    /// have left the arena's menu (back to the town centre, out of the town, or a reloaded campaign). The arena option
    /// "Tournaments elsewhere" shows the list whenever it is chosen and does not use this gate.
    /// </summary>
    public sealed class ArenaVisitGate
    {
        private string _visiting;

        /// <summary>The town whose arena the player is visiting since the list popped up, or null.</summary>
        public string Visiting => _visiting;

        /// <summary>The player went to the arena of <paramref name="townId"/>: true when the list should pop up.</summary>
        public bool TryEnter(string townId)
        {
            if (string.IsNullOrEmpty(townId) || string.Equals(_visiting, townId, StringComparison.Ordinal)) return false;
            _visiting = townId;
            return true;
        }

        /// <summary>The player left the arena's menu: the next "Go to the arena" pops the list up again.</summary>
        public void Leave() => _visiting = null;
    }
}
