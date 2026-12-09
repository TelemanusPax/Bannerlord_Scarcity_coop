using System.Collections.Generic;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>How the setup starts the game, and what it tells each player to do once the game is up.</summary>
    public static class LaunchPlan
    {
        /// <summary>
        /// The arguments the official launcher passes to Bannerlord.exe for a single-player game with these modules.
        /// Starting the game this way loads exactly this list, whatever the launcher has ticked.
        /// </summary>
        public static string Arguments(IEnumerable<string> moduleIds, string extraArguments = null)
        {
            string modules = "_MODULES_*" + string.Join("*", moduleIds) + "*_MODULES_";
            return string.IsNullOrWhiteSpace(extraArguments)
                ? "/singleplayer " + modules
                : "/singleplayer " + extraArguments.Trim() + " " + modules;
        }

        /// <summary>The host's steps in the game (Coop v0.1.8's menus).</summary>
        public static readonly string[] HostSteps =
        {
            "If you have no campaign for co-op yet: Sandbox -> create a character -> on the campaign map, Esc -> " +
                "Save As -> give it a name -> Exit to Main Menu.",
            "Host Co-op Sandbox -> select the save -> Load -> Server visibility: Friends Only -> Continue -> " +
                "a password if you want one -> Host.",
            "A second window, \"Coop Server\", opens and loads the save. Leave it open: nobody plays in it. " +
                "Switch back to your game (Alt+Tab); it joins the server on its own within 5 minutes.",
            "The first time you join a campaign, Coop has you create a character for it.",
            "Tell your friend to join now (Join Co-op Sandbox -> Steam Lobbies).",
            "To save: Esc -> Save in the Coop Server window (your own game has no Save in co-op). " +
                "When you're done, exit your game, then close the Coop Server window.",
        };

        /// <summary>The friend's steps in the game.</summary>
        public static readonly string[] JoinSteps =
        {
            "Wait until your friend's game has joined their server.",
            "Join Co-op Sandbox -> Steam Lobbies -> Refresh -> select your friend's server -> Join. " +
                "Type the password if they set one.",
            "The first time you join a campaign, Coop has you create a character for it.",
        };

        /// <summary>Notes for both players.</summary>
        public static readonly string[] CommonNotes =
        {
            "Coop asks on the main menu about crash reports and diagnostic logs; the answers are yours. " +
                "For \"Additional Modules Detected\" choose Continue: it lists Scarcity & Steel.",
            "If Windows asks whether Bannerlord may use the network, Coop's own instructions say to allow it.",
            "If Coop says a module or version differs, both of you run this setup again: it installs the same versions.",
            "Start the game with this setup each time you play co-op. It loads the same mods on both PCs, " +
                "whatever the launcher has ticked.",
        };
    }
}
