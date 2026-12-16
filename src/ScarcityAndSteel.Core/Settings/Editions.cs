namespace ScarcityAndSteel.Core.Settings
{
    /// <summary>The two worlds. docs/features/middle-earth.md explains every line of Middle-earth's list.</summary>
    public sealed partial class Edition
    {
        /// <summary>The game's own world: the catalogue as it is.</summary>
        public static readonly Edition Calradia = new Edition("calradia", "Calradia", "settings.ini");

        /// <summary>
        /// Tales from the Age of Men (TAOM). Where TAOM has its own version of a feature, TAOM's stays and this mod's is off
        /// for good (DECISIONS ME4); everything else works as in Calradia.
        /// </summary>
        public static readonly Edition MiddleEarth = new Edition("middle-earth", "Middle-earth", "settings-middle-earth.ini")
            .GivesWay("skills.pool", "TAOM's careers")
            .GivesWay("skills.tree", "TAOM's careers")
            .GivesWay("skills.flat_learning", "TAOM's careers, where attributes and focus points count")
            .GivesWay("skills.learning_rate", "TAOM's careers, where attributes and focus points count")
            .GivesWay("skills.cleave", "TAOM's own cleaving blows")
            .GivesWay("army.rarity", "TAOM's own recruits for every people and region")
            .GivesWay("culture", "TAOM's culture conversion")
            .GivesWay("war.reunify", "TAOM's War of the Ring")
            .GivesWay("war.ai.imperial_peace_at", "TAOM's War of the Ring")
            .GivesWay("war.ai.imperial_war_weight", "TAOM's War of the Ring")
            .GivesWay("war.ai.imperial_rewar_below", "TAOM's War of the Ring")
            .GivesWay("towns.tournament_bets", "TAOM's tournament bets");
    }
}
