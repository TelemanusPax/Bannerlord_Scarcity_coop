using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Towns
{
    /// <summary>
    /// Player duels in co-op tournaments. When two or more players enter the same tournament, round one is fought one
    /// against one (a format the game's own draw also produces by chance: eight matches of two) and the players are
    /// drawn against each other, so the tournament opens with a live duel between them. The rest of the tournament is
    /// the game's own. Tournament fights never change a hero's health.
    /// </summary>
    public static class TournamentDuels
    {
        /// <summary>Teams in a one-against-one match.</summary>
        public const int Teams = 2;

        /// <summary>
        /// True when the draw pairs the players: at least two players, and a field of four or more that splits into
        /// matches of two (the game's field is sixteen).
        /// </summary>
        public static bool Applies(int players, int participants)
        {
            return players >= 2 && participants >= 4 && participants % 2 == 0;
        }

        /// <summary>Matches in a one-against-one round of this many participants.</summary>
        public static int Matches(int participants)
        {
            return Math.Max(1, participants / 2);
        }

        /// <summary>
        /// The draw order: the players first, in their drawn order, then everyone else in theirs. The game fills round
        /// one's matches in this order, two at a time, so the first two players meet in match one, the next two in
        /// match two, and an odd player out faces the first fighter drawn after them.
        /// </summary>
        public static List<T> PlayersFirst<T>(IReadOnlyList<T> participants, Func<T, bool> isPlayer)
        {
            var players = new List<T>();
            var others = new List<T>();
            if (participants == null) return players;
            foreach (var participant in participants)
            {
                if (isPlayer != null && isPlayer(participant)) players.Add(participant);
                else others.Add(participant);
            }

            players.AddRange(others);
            return players;
        }

        /// <summary>The log line when the draw pairs the players.</summary>
        public static string Describe(int players, string town)
        {
            string where = string.IsNullOrEmpty(town) ? "the tournament" : "the tournament in " + town;
            return players + " players entered " + where + ": round one is one against one and the players are drawn against each other" +
                   (players == 2 ? "." : players % 2 == 0 ? ", in pairs." : ", in pairs; the odd player out faces a fighter.");
        }
    }
}
