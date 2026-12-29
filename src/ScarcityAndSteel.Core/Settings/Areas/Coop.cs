namespace ScarcityAndSteel.Core.Settings
{
    // Owner: co-op march package (docs/features/coop.md, decisions CO11-CO19), co-op sieges (CO31-CO32), the reserve
    // repair (CO33), the pickup guard (CO34), parties near players reacting in time (CO35), the server that closes after
    // the host (CO36), the server's plain map (CO41) and its window that ignores input from behind (CO44).
    // Co-op uses the host's settings.
    public static partial class K
    {
        public const string CoopMarch = "coop.march.enabled";
        public const string CoopMarchJoinBattles = "coop.march.join_battles";
        public const string CoopMarchJoinDistance = "coop.march.join_distance";
        public const string CoopMarchCheckSeconds = "coop.march.check_seconds";
        public const string CoopMarchResumeSeconds = "coop.march.resume_seconds";
        public const string CoopSiegeBreakIn = "coop.siege.break_in";
        public const string CoopSiegeFreeBesiegers = "coop.siege.free_besiegers";
        public const string CoopStraySpawns = "coop.stray_spawns.enabled";
        public const string CoopPickupGuard = "coop.pickup_guard.enabled";
        public const string CoopNewbornGuard = "coop.newborn_guard.enabled";
        public const string CoopMapReactions = "coop.map_reactions.enabled";
        public const string CoopMapReactionsDistance = "coop.map_reactions.distance";
        public const string CoopServerClose = "coop.server_close.enabled";
        public const string CoopServerCloseWait = "coop.server_close.wait_minutes";
        public const string CoopServerMap = "coop.server_map.no_party_names";
        public const string CoopServerInput = "coop.server_input.enabled";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCoop()
        {
            const string a = AreaNames.Coop;
            Bool(a, K.CoopMarch, true, "March together",
                "Co-op only. Start a conversation with the other player's party and pick \"Let's march together\": " +
                "when the conversation ends your party follows theirs on the map, as the game's own follow order does. " +
                "Any order you give pauses the march; it resumes when that order is done. Pick \"I will go my own way now\" " +
                "in a later conversation to stop. Nothing is saved: loading a save ends the march.");
            Bool(a, K.CoopMarchJoinBattles, true, "Marching: move to the leader's battles",
                "While you march with another player and their party fights a field battle near yours, your party moves to " +
                "that battle once, as clicking on it would. The game's join menu then opens and you choose whether and how to join.");
            Float(a, K.CoopMarchJoinDistance, 3f, 0.5f, 15f, "Marching: battle distance",
                "How close (map units) your party must be to the leader's field battle before it moves there. " +
                "3 is the game's own radius for parties joining a nearby encounter.");
            Float(a, K.CoopMarchCheckSeconds, 0.5f, 0.1f, 5f, "Marching: seconds between checks",
                "How often (real seconds) the follower's game checks the march. Lower follows battles and stops more quickly.");
            Float(a, K.CoopMarchResumeSeconds, 1f, 0f, 30f, "Marching: seconds before resuming",
                "After your own order is done (or the conversation ends), your party must stand idle this long, with the " +
                "campaign running, before it follows the leader again.");
            Bool(a, K.CoopSiegeBreakIn, true, "Sieges: break in during an assault",
                "Co-op only. Coop greys out \"Break in to help the defenders\" once the assault on a town or castle that a " +
                "player defends has begun (\"Not available while a player is involved in this siege.\"). With this on, a " +
                "player who could break in before the assault (at war with the besiegers, not with the defenders) still " +
                "can while it is being fought: they pay the usual break-in losses, enter, and join the running siege " +
                "battle beside the defending player. Never while a player is among the besiegers, and \"Assault the " +
                "siege camp\" stays blocked.");
            Bool(a, K.CoopSiegeFreeBesiegers, true, "Sieges: besiegers still assault",
                "Co-op only, decided by the host. A player who breaks into a besieged town before the assault restarts " +
                "their encounter with the besieging lord, and Coop holds that lord as if in a conversation until the " +
                "player leaves: the besiegers never decide to assault while the player waits inside, and a second " +
                "player who breaks in is told another player is interacting with them. With this on that lord is not " +
                "held for a player inside the walls, as in single-player: the besiegers assault when they are ready " +
                "and every player inside defends together.");
            Bool(a, K.CoopStraySpawns, true, "Battles: troops that appear off the map",
                "When a player's game leaves a co-op battle, Coop hands the battle to another player and sends in the " +
                "reserves without a place to stand: the game puts them at the corner of the map, outside it, and the engine " +
                "then drops them on whatever walkable ground it finds, which can be out of the fight. With this on, a soldier " +
                "about to be built at the corner gets his side's reinforcement point instead (the base game never builds " +
                "troops there). In sieges the log also says, once a minute, when nearly all the attackers have stopped " +
                "moving, so a stalled assault shows in the log.");
            Bool(a, K.CoopPickupGuard, true, "Battles: AI soldiers leave items on the ground",
                "Co-op only, decided by the host. In co-op battles the AI soldiers don't pick up weapons, arrows or shields " +
                "lying on the ground. Players still pick things up, and soldiers still take stones and fire pots from the " +
                "piles on the walls. The game's own search for something to pick up crashed a player's game in a co-op " +
                "siege: it read an item that had already been taken off the ground, while Coop was removing, re-creating " +
                "and taking back items to keep both players' battles the same. Off lets them pick up again, as in single-player.");
            Bool(a, K.CoopNewbornGuard, true, "Battles: no crash when a horse leaves before its rider is seen",
                "The game keeps a new soldier hidden until he and his horse are loaded, and crashes if the horse is taken away " +
                "in that moment. Coop does that in full battles: at 2,000 soldiers and horses it holds new ones back, and later " +
                "applies their arrival, their death and their horse running off all at once. That crashed a player's game. With " +
                "this on, whoever stays behind is shown at once and the game stops waiting for the other. Nothing else about " +
                "the battle changes.");
            Bool(a, K.CoopMapReactions, true, "Map: parties near players react in time",
                "Co-op only, decided by the host. Coop lets each party on the map think only once every second or two, which is " +
                "up to a few hours of campaign time on fast-forward. Lords then stood still while a large army walked up to them, " +
                "or ran a short way and stopped. With this on, lords, caravans, villagers and bandits near a player decide as " +
                "often as in single-player: they run from an army they can't beat and keep running, and they give chase as quickly.");
            Float(a, K.CoopMapReactionsDistance, 30f, 10f, 100f, "Map: distance from players",
                "How near (map units) to a player's party that applies. Lords notice an enemy at 9; towns are about 50 apart. " +
                "Higher covers more of the map and makes the host's server work harder.");
            Bool(a, K.CoopServerClose, true, "Host: the server closes after you",
                "Co-op only, on the host's PC. Coop runs the campaign in a second Bannerlord window, the server, and leaves it " +
                "running when you close your own game. With this on the server saves and closes by itself when your game is " +
                "closed and nobody is connected: half a minute after you quit, or after the wait below when your game crashed " +
                "or your friend was the last to leave, so whoever it was can come back. The save is called coop_closed_1, 2 or 3, " +
                "the oldest being replaced. If it can't save, the server stays open and says so.");
            Int(a, K.CoopServerCloseWait, 10, 1, 120, "Host: minutes the server waits",
                "How long the empty server waits after the host's game crashed, or after a friend who was playing on without " +
                "the host has left, before it saves and closes.");
            Bool(a, K.CoopServerMap, true, "Host: no party names in the server's window",
                "Co-op only, on the host's PC. The server's window has a map of its own on which every party of the campaign is in " +
                "sight, and the game drew and sorted the names of all of them every frame. With many parties that took more than " +
                "half of the server's time: in a hosted Middle-earth a day at fast-forward took 50 to 58 seconds, and without the names " +
                "it takes 26. With this on the server's own map shows no names over parties. Yours and your friend's games show " +
                "them as always. Switched off, the names are back the next time you host.");
            Bool(a, K.CoopServerInput, true, "Host: the server's window takes input only in front",
                "Co-op only, on the host's PC. Coop keeps the server running while its window is behind others, and the game then " +
                "still read the game controller: each press of a gamepad button, in your own game or in any other program, reached " +
                "the server's map too, and one that stops or starts the time there did so for both of you. With this on the server's " +
                "window takes keyboard, mouse and controller only while it is in front. Off, it takes them always, as Coop has it.");
        }
    }
}
