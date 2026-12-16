namespace ScarcityAndSteel.Core.Rts
{
    /// <summary>
    /// The decisions about the built-in RTS Camera (DECISIONS RT1-RT4), as pure functions so tests can pin them down.
    /// The mod's RtsBridge applies them to the RTS code at start and on every call the RTS code makes.
    /// </summary>
    public static class RtsRules
    {
        /// <summary>Which RTS parts run this session, decided once when the game starts.</summary>
        public struct Parts
        {
            public bool Camera;
            public bool Command;

            /// <summary>Why both parts are off despite their settings, or null.</summary>
            public string Reason;
        }

        /// <summary>
        /// The RTS camera and the command system each follow their own setting, except: with the standalone RTS Camera
        /// (or its Command System) enabled, the mod's copy stays off so the two never patch the game twice; measurement
        /// runs leave the RTS code out; and Coop's server process has no player in its battles.
        /// </summary>
        /// <param name="standaloneModule">The id of an enabled standalone RTS module, or null.</param>
        /// <param name="middleEarth">
        /// With Tales from the Age of Men the two go together: without the camera, TAOM's own (the Seat of Seeing) and its orders
        /// (the Marshal's Word) come back, and they use the same keys as the command system.
        /// </param>
        public static Parts Decide(bool cameraSetting, bool commandSetting, bool measuring, bool coopServerProcess, string standaloneModule,
            bool middleEarth = false)
        {
            string reason = null;
            if (!string.IsNullOrEmpty(standaloneModule)) reason = "the standalone module " + standaloneModule + " is enabled";
            else if (measuring) reason = "measurement run";
            else if (coopServerProcess) reason = "Coop server process";
            if (reason != null) return new Parts { Reason = reason };
            if (middleEarth && !cameraSetting && commandSetting)
                return new Parts { Reason = "without the camera the battle is seen and led with TAOM's Seat of Seeing and Marshal's Word" };
            return new Parts { Camera = cameraSetting, Command = commandSetting };
        }

        /// <summary>
        /// Pause, slow motion and fast forward (DECISIONS RT4): single-player only. In a co-op battle every player's
        /// machine runs its own mission clock and Coop does not keep them in step, so one player's pause would only
        /// stop their own copy of the battle.
        /// </summary>
        public static bool TimeControlsAllowed(bool coopActive) => !coopActive;

        /// <summary>
        /// Skill XP for watching and commanding from the camera, and the command-the-battle menu option (DECISIONS RT5):
        /// single-player only, as campaign changes on a co-op client would not reach the server.
        /// </summary>
        public static bool CampaignChangesAllowed(bool coopActive) => !coopActive;

        /// <summary>
        /// Whether the player may take over an agent (DECISIONS RT3). In co-op a puppet (an agent another player's machine
        /// runs; it has no controller here) never qualifies: each machine runs its own player's troops.
        /// </summary>
        public static bool CanTakeControl(bool coopActive, bool puppet) => !coopActive || !puppet;

        /// <summary>
        /// Whether the free camera and taking over troops are available in a mission (DECISIONS RT3): in a co-op session
        /// only in battles, as towns, villages and arenas are locations Coop shares between the players. Not in a battle whose
        /// own rules need the camera or its keys (TAOM's Long Defeat and Fords of War).
        /// </summary>
        public static bool FeaturesAllowed(bool coopActive, bool battle, bool ownCamera = false) => !ownCamera && (!coopActive || battle);
    }
}
