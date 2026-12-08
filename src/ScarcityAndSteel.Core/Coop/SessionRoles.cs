namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>Where this process sits in a Bannerlord Coop session.</summary>
    public enum SessionRole
    {
        /// <summary>Ordinary single-player (Coop not enabled, or enabled with no co-op session running): the authority.</summary>
        Local = 0,

        /// <summary>Coop's server process: runs the campaign simulation and is the authority.</summary>
        Server = 1,

        /// <summary>A player's game joined to a Coop session: replicates the server and never changes campaign state.</summary>
        Client = 2
    }

    public static class SessionRoles
    {
        /// <summary>
        /// The role from what this process can see: whether the Coop module is enabled, whether this is Coop's server
        /// process (Coop's own flag or the /server argument) and whether a Coop session is running (Coop's session
        /// container is active), or null when that can't be read. With Coop enabled but no session, the game is plain
        /// single-player: Coop's host screen only lists existing Sandbox saves, so every co-op campaign starts there.
        /// An unknown session state counts as a session: a client wrongly acting as the authority would corrupt a co-op
        /// campaign, while a single-player game wrongly taken for a client only leaves the mod's rules off.
        /// </summary>
        public static SessionRole Decide(bool coopEnabled, bool serverProcess, bool? sessionRunning)
        {
            if (!coopEnabled) return SessionRole.Local;
            if (serverProcess) return SessionRole.Server;
            return sessionRunning ?? true ? SessionRole.Client : SessionRole.Local;
        }

        /// <summary>
        /// The role a game's log file is named after (ScarcityAndSteel_&lt;role&gt;.log). The name is fixed when the module
        /// loads, before anyone can host or join, so it follows whether Coop is enabled rather than the session: every
        /// player's game with Coop enabled logs as client, Coop's server process as server, and a game without Coop as
        /// local. So the host's server and the host's own game, both on one PC, never share a file.
        /// </summary>
        public static SessionRole LogRole(bool coopEnabled, bool serverProcess)
        {
            if (!coopEnabled) return SessionRole.Local;
            return serverProcess ? SessionRole.Server : SessionRole.Client;
        }
    }
}
