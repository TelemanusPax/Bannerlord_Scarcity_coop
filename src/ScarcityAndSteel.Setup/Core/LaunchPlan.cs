using System.Collections.Generic;
using System.Linq;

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

        /// <summary>The host's steps in the game (Coop v0.1.9's menus, which are v0.1.8's).</summary>
        public static readonly string[] HostSteps =
        {
            "If you have no campaign for co-op yet: Sandbox -> create a character -> on the campaign map, Esc -> " +
                "Save As -> give it a name -> Exit to Main Menu.",
            "Host Co-op Sandbox -> select the save -> Load -> Server visibility: Friends Only -> Continue -> " +
                "a password if you want one -> Host.",
            "Your game shows \"Waiting for the server to load the campaign save...\" while a second Bannerlord window " +
                "opens: Coop's server. Both windows have the same name. The server's window loads the save, then shows " +
                "the campaign map, paused until a player joins. Nobody plays in it: don't exit its campaign or host " +
                "from it, which drops everyone.",
            "If a small window says \"Game shut down unexpectedly on previous session\" and offers safe mode, choose No: " +
                "the server asks it only because your own game is running. It waits for the answer.",
            "Switch back to your own game (Alt+Tab), the window that is waiting, and don't press Stop Waiting: it " +
                "joins on its own within 5 minutes. The first time you join a campaign, Coop has you create a " +
                "character for it.",
            "If your game stops waiting or loses the server: Join Co-op Sandbox -> Direct -> " +
                "Server Address 127.0.0.1 -> Join.",
            "Tell your friend to join now (Join Co-op Sandbox -> Steam Lobbies).",
            "To save: Esc -> Save in the server's window (your own game has no Save in co-op).",
            "When you're done, exit your game. Once nobody is connected any more, the server saves the campaign by itself " +
                "(coop_closed_1, 2 or 3) and closes: half a minute after you, or ten minutes after a friend who played on. " +
                "Next time, host the newest save: it is at the top of the list.",
        };

        /// <summary>After packing a campaign for another PC.</summary>
        public static string[] MoveSteps(SetupEdition edition) => new[]
        {
            "Copy two files into one folder on the other PC: this package and " + edition.ExeName + ". The package " +
                "names the campaign's players and their Steam accounts, so keep it to yourself.",
            "On the other PC, sign in to Steam and start Bannerlord from there once, so Steam finishes installing it; then " +
                "close it.",
            "Start the setup from that folder. It asks whether to put the campaign on that PC; say yes, then choose H to host.",
            "In the game: Host Co-op Sandbox -> this save. Everyone plays their own character again as long as they use the " +
                "same Steam account as before. If Coop asks someone who already has a character to create one, close the " +
                "server without saving and tell them to check their account.",
            "Host from that PC from then on. This PC's copy stays as it is and doesn't get the progress made there.",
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
        public static IEnumerable<string> Notes(SetupEdition edition, bool warSails = false) =>
            edition.NeedsTaom ? MiddleEarthNotes.Concat(CommonNotes) : warSails ? WarSailsNotes.Concat(CommonNotes) : CommonNotes;

        private static readonly string[] WarSailsNotes =
        {
            "You play with War Sails, so your friend needs it on as well, and the campaign has to be one begun with it. The game leaves " +
                "it out without a word when the Steam account that is signed in doesn't own it; the main menu then says so.",
        };

        private static readonly string[] MiddleEarthNotes =
        {
            "The first start with TAOM takes long, from ten minutes to an hour or more: the game prepares its graphics " +
                "for Middle-earth. Let it work, also when it seems to hang. Later starts are quicker.",
            "Start the game with this setup, not with Play in the TAOM Launcher: that one leaves out Coop and Scarcity & Steel.",
            "Both of you need the same TAOM. Its makers publish new versions often, and setup tells you when there is one: update " +
                "both PCs or neither.",
        };

        private static readonly string[] CommonNotes =
        {
            "Coop asks on the main menu about crash reports and diagnostic logs; the answers are yours. " +
                "For \"Additional Modules Detected\" choose Continue: it lists Scarcity & Steel.",
            "If Windows asks whether Bannerlord may use the network, Coop's own instructions say to allow it.",
            "If Coop says a module's version differs, you two are running different copies of this setup: both run " +
                "the newest one (the host sends it). Each update of Scarcity & Steel raises its version.",
            "Start the game with this setup each time you play co-op. It loads the same mods on both PCs, " +
                "whatever the launcher has ticked.",
            "If the game crashes, answer the crash window that appears: until then Windows keeps the crashed game in memory.",
        };
    }
}
