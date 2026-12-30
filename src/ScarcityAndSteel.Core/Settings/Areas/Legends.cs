namespace ScarcityAndSteel.Core.Settings
{
    // Owner: legends (1.14.0). The campaign's chronicle, the names lords earn, rivals and the turn of the year.
    public static partial class K
    {
        public const string Legends = "legends.enabled";
        public const string LegendsMinBattle = "legends.min_battle";
        public const string LegendsNames = "legends.names.enabled";
        public const string LegendsNamesPlayers = "legends.names.players";
        public const string LegendsRivals = "legends.rivals.enabled";
        public const string LegendsRivalsDrill = "legends.rivals.drill_percent";
        public const string LegendsRivalsRenown = "legends.rivals.renown";
        public const string UiHotkeyChronicle = "ui.hotkey_chronicle";
        public const string UiBattleCard = "ui.battle_card";
        public const string UiNewYear = "ui.new_year";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterLegends()
        {
            const string a = AreaNames.Legends;
            Bool(a, K.Legends, true, "The Chronicle of Calradia",
                "The campaign writes its own history: battles, sieges, wars, deaths, weddings, realms that rise and fall. Read it in the Chronicle (Ctrl+F8 on the campaign map). A campaign that is already running starts with what the game still remembers of it. Off: nothing new is written, and the features below rest too; what is already in the book stays.");
            Int(a, K.LegendsMinBattle, 300, 100, 2000, "Soldiers in a battle worth a name",
                "A battle with at least this many soldiers on both sides together is given a name and a place in the book. A battle one of the players fights in needs only a third of it.");
            Bool(a, K.LegendsNames, true, "Lords earn names",
                "Lords are given a second name for what they do: taking cities, winning against the odds, breaking sieges, raiding, slaying a ruler, beating a player again and again. It shows wherever the game shows the lord's name. A lord carries one, and trades it only for a greater one. Off: the names lords already carry are taken back within a day.");
            Bool(a, K.LegendsNamesPlayers, false, "Players' clans carry their names too",
                "Off: players, their family and companions earn names in the Chronicle, but keep their own name everywhere else. On: theirs change like the lords'.");
            Bool(a, K.LegendsRivals, true, "Rivals",
                "A lord who beats you, or whom you beat, remembers it. After enough meetings they are your rival, then your sworn enemy, then your nemesis. They speak to you before a battle, and the Chronicle keeps the score.");
            Int(a, K.LegendsRivalsDrill, 25, 0, 200, "Rivals drill harder (percent per level)",
                "A rival's own party earns this much more daily troop XP per level of rivalry (rival 1, sworn enemy 2, nemesis 3): they are getting ready for you. Works on top of the daily troop XP of AI lords and needs it switched on. 0 = no difference.");
            Int(a, K.LegendsRivalsRenown, 15, 0, 200, "Renown for beating a rival (per level)",
                "Your clan's extra renown when you beat a rival in battle, times the level of the rivalry (rival 1, sworn enemy 2, nemesis 3).");
        }
    }
}
