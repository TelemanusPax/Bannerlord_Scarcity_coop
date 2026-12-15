using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Siege
{
    /// <summary>
    /// Who gets a castle or town that a player takes while serving a kingdom as a mercenary (DECISIONS SG10).
    /// </summary>
    public static class MercenaryCapture
    {
        /// <summary>
        /// True when the clan that led the siege keeps what it took: a player's clan, under a mercenary contract, and
        /// nobody but players' parties among the attackers. In every other case the game's own rule stands (the
        /// kingdom gets it and votes on an owner; a clan without a kingdom keeps it anyway).
        /// </summary>
        /// <param name="captorIsPlayers">The leading party belongs to a player's clan.</param>
        /// <param name="captorIsMercenary">That clan serves a kingdom as a mercenary.</param>
        /// <param name="attackersArePlayers">For every party that took part, whether it belongs to a player's clan.
        /// Null or empty: nobody but the leading party is known to have taken part.</param>
        public static bool CaptorKeepsIt(bool captorIsPlayers, bool captorIsMercenary, IEnumerable<bool> attackersArePlayers)
        {
            if (!captorIsPlayers || !captorIsMercenary) return false;
            if (attackersArePlayers == null) return true;
            foreach (var isPlayers in attackersArePlayers)
                if (!isPlayers)
                    return false;
            return true;
        }
    }
}
