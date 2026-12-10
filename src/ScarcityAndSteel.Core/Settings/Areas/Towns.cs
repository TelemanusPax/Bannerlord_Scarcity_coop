namespace ScarcityAndSteel.Core.Settings
{
    // Owner: lead. Arenas and what the campaign map shows about a town's development.
    public static partial class K
    {
        public const string TownsTournaments = "towns.tournaments.enabled";
        public const string TownsTournamentStartChance = "towns.tournaments.start_chance";
        public const string TownsDevelopmentNameplate = "towns.development.nameplate";
        public const string TownsArenaInfo = "towns.arena_info.enabled";
        public const string TownsArenaInfoPopup = "towns.arena_info.popup_on_enter";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterTowns()
        {
            const string a = AreaNames.Towns;
            Bool(a, K.TownsTournaments, true, "A tournament in every town",
                "Every town's arena always holds a tournament: each one runs its full 15 days, and the next starts the day after (vanilla holds them now and then and ends them early at random). Not while the town is besieged.");
            Float(a, K.TownsTournamentStartChance, 1f, 0f, 1f, "Daily chance a new tournament starts",
                "Each day, the chance that a town without a tournament starts one (once vanilla's 15 days since the last one have passed). 1 = the next day.");
            Bool(a, K.TownsDevelopmentNameplate, true, "Development on the map",
                "Shows each town's and castle's development on its name on the campaign map: the number of building levels completed beyond the ones every settlement starts with, for example \"Pravend [12]\". The Governance window lists them.");
            Bool(a, K.TownsArenaInfo, true, "Tournament list at the arena",
                "Lists every town holding a tournament, nearest first: how far it is at your party's speed, its prize, and the town you are in. Pick a town to track it on the map; pick a tracked town to stop tracking it. The arena's \"Tournaments elsewhere\" option opens the list.");
            Bool(a, K.TownsArenaInfoPopup, true, "Show the list on going to the arena",
                "Shows the tournament list each time you choose \"Go to the arena\" in a town (once per visit, and only when another town holds a tournament). Off: only the arena's \"Tournaments elsewhere\" option shows it.");
        }
    }
}
