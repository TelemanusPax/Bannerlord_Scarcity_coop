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
            .GivesWay("skills.cleave", "TAOM's own cleaving blows")
            .GivesWay("army.rarity", "TAOM's own recruits for every people and region")
            // TAOM makes good troops count for less there than the game does, so that the many have a chance against the few.
            .GivesWay("armour.autoresolve", "TAOM's own weight for better troops in simulated battles")
            .GivesWay("culture", "TAOM's culture conversion")
            .GivesWay("war.reunify", "TAOM's War of the Ring")
            .GivesWay("war.ai.imperial_peace_at", "TAOM's War of the Ring")
            .GivesWay("war.ai.imperial_war_weight", "TAOM's War of the Ring")
            .GivesWay("war.ai.imperial_rewar_below", "TAOM's War of the Ring")
            .GivesWay("towns.tournament_bets", "TAOM's tournament bets")
            .GivesWay("cav.knockdown", "TAOM's knockdowns by the weight of the beast and the strength of the race")
            .GivesWay("cav.weight", "TAOM's knockdowns by the weight of the beast and the strength of the race")
            .GivesWay("rts.command.override_mounted_spacing", "TAOM's spacing of mixed formations")
            .GivesWay("rts.command.mounted_spacing", "TAOM's spacing of mixed formations")
            // Both do the same work twice otherwise: TAOM's lords already prefer defending (1.6) and their own front.
            .Default("ai.frontline.defend_village_mult", 1.0)
            .Default("ai.goals.overextension_days", 3.0)
            // TAOM's recruits of tier 3 to 6 cost twice as much, and the price of an upgrade follows them.
            .Default("economy.upgrade.mult", 4.0);
    }
}
