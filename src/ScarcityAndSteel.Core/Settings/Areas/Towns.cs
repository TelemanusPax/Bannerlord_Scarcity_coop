namespace ScarcityAndSteel.Core.Settings
{
    // Owner: lead. Arenas and what the campaign map shows about a town's development.
    public static partial class K
    {
        public const string TownsTournaments = "towns.tournaments.enabled";
        public const string TownsTournamentStartChance = "towns.tournaments.start_chance";
        public const string TownsTournamentBets = "towns.tournament_bets.enabled";
        public const string TownsTournamentBetMult = "towns.tournament_bets.mult";
        public const string TownsTournamentPrizes = "towns.tournament_prizes.enabled";
        public const string TownsTournamentDuels = "towns.tournament_duels.enabled";
        public const string TownsDevelopmentNameplate = "towns.development.nameplate";
        public const string TownsArenaInfo = "towns.arena_info.enabled";
        // The key is 1.2.0's, from when the list was a popup, so a choice already made carries over (DECISIONS TW11).
        public const string TownsArenaInfoShow = "towns.arena_info.popup_on_enter";
        public const string TownsTradePanel = "towns.trade_panel.enabled";
        public const string TownsTradePanelOpen = "towns.trade_panel.open";
        public const string TownsTradePanelRows = "towns.trade_panel.rows";
        public const string TownsTradePanelSkillStep = "towns.trade_panel.skill_step";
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
            Bool(a, K.TownsTournamentBets, true, "Bigger tournament bets",
                "Raises the most you can bet on yourself in each tournament round (the game's 150 denars, 300 with the Deep Pockets perk) by the multiplier below. The stake, your total bet over the rounds, can grow by the same factor.");
            Float(a, K.TownsTournamentBetMult, 15, 1, 50, "Tournament bet multiplier",
                "Multiplier on the maximum bet per round: at 15, 2250 denars (4500 with Deep Pockets).");
            Bool(a, K.TownsTournamentPrizes, true, "Three tournament prizes",
                "A tournament awards an armour piece, a weapon and a standard instead of one prize, all from the game's own prize pool and at the same relative value as the game's prize (which is one of the three; a horse is swapped for armour or a weapon). The winner's party gets all three when it is led by a player; AI winners keep one prize.");
            Bool(a, K.TownsTournamentDuels, true, "Players duel in co-op tournaments",
                "Co-op: when two or more players enter the same tournament, round one is fought one against one and the players are drawn against each other, so the tournament opens with a live duel between you (with three players, the third faces a fighter). The game's own draw sometimes picks this format; the rest of the tournament is unchanged. Tournament fights never change a hero's health, so you leave with the health you came in with. Off: the normal random draw. Single-player is unchanged.");
            Bool(a, K.TownsDevelopmentNameplate, true, "Development on the map",
                "Shows each town's and castle's development on its name on the campaign map: the number of building levels completed beyond the ones every settlement starts with, for example \"Pravend [12]\". The Governance window lists them.");
            Bool(a, K.TownsArenaInfo, true, "Tournament list at the arena",
                "A panel beside the arena's menu lists every town holding a tournament, nearest first: how far it is at your party's speed, its prize, and the town you are in. Each town's Track button marks it on the map (Untrack removes the mark); track as many as you like. The menu stays usable while the list is shown. The arena's \"Tournaments elsewhere\" option shows or hides the list.");
            Bool(a, K.TownsArenaInfoShow, true, "Show the list in the arena's menu",
                "Shows the tournament list whenever you are in the arena's menu, until you hide it (its Hide button, or the arena's \"Tournaments elsewhere\" option, which shows it again). Off: the list starts hidden and that option shows it.");
            Bool(a, K.TownsTradePanel, true, "Trade tips in town markets",
                "When you trade in a town's market, a panel in the middle of the trade screen lists the goods on sale that sell for the most in another town, and where. It uses only what you already know: the prices on the screen and the trade rumours in the item tooltips (prices you heard in other towns in the last 10 days). It does the sums for you; your Trade skill decides how much of the working it shows. It steps aside while an item's tooltip is open.");
            Bool(a, K.TownsTradePanelOpen, true, "Trade tips start open",
                "The trade tips panel starts open in the market. Its Hide button folds it to its title bar (Show opens it again) until the end of the session.");
            Int(a, K.TownsTradePanelRows, 3, 1, 12, "Trade tips at any skill",
                "How many goods the panel lists at Trade 0. Each level of detail (see below) adds two, up to 12.");
            Int(a, K.TownsTradePanelSkillStep, 25, 0, 150, "Trade skill per level of detail",
                "Every this many points of Trade skill the panel shows one more figure: profit per item (25 by default), how many you can afford and the profit on them (50), a second town (75), and how old the price is and how far the town is (100). 0 shows everything at any skill.");
        }
    }
}
