namespace ScarcityAndSteel.Core.Settings
{
    /// <summary>The two worlds. docs/features/middle-earth.md explains every line of Middle-earth's list.</summary>
    public sealed partial class Edition
    {
        /// <summary>The game's own world: the catalogue as it is, without the settings only Middle-earth has.</summary>
        public static readonly Edition Calradia = new Edition("calradia", "Calradia", "settings.ini")
            .GivesWay("recruit.rights.realm_relation", "the recruiting rights by relation, with their fee and premium")
            .GivesWay("recruit.conquest", "this mod's own culture rules (Middle-earth's conquests follow Tales from the Age of Men)");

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
            // The old training field and every culture it sells for are Calradia's (DECISIONS MG2).
            .GivesWay("guild", "the towns and peoples of Middle-earth, whose gear is only made there")
            // The chronicle's prose, names and calendar are Calradia's (DECISIONS LG9).
            .GivesWay("legends", "Middle-earth's own legends (the Chronicle of Calradia is Calradia's)")
            .GivesWay("ui.hotkey_chronicle", "Middle-earth's own legends (the Chronicle of Calradia is Calradia's)")
            .GivesWay("ui.battle_card", "Middle-earth's own legends (the Chronicle of Calradia is Calradia's)")
            .GivesWay("ui.new_year", "Middle-earth's own legends (the Chronicle of Calradia is Calradia's)")
            // An invasion of Calradia (DECISIONS AH14).
            .GivesWay("ashen", "the War of the Ring (the Ashen Host is Calradia's)")
            .GivesWay("ui.hotkey_war_table", "the War of the Ring (the Ashen Host is Calradia's)")
            .GivesWay("ui.ashen_fire", "the War of the Ring (the Ashen Host is Calradia's)")
            .GivesWay("ui.horn_key", "the War of the Ring (the Ashen Host is Calradia's)")
            .GivesWay("towns.tournament_bets", "TAOM's tournament bets")
            .GivesWay("cav.knockdown", "TAOM's knockdowns by the weight of the beast and the strength of the race")
            .GivesWay("cav.weight", "TAOM's knockdowns by the weight of the beast and the strength of the race")
            .GivesWay("rts.command.override_mounted_spacing", "TAOM's spacing of mixed formations")
            .GivesWay("rts.command.mounted_spacing", "TAOM's spacing of mixed formations")
            // Both do the same work twice otherwise: TAOM's lords already prefer defending (1.6) and their own front.
            .Default("ai.frontline.defend_village_mult", 1.0)
            .Default("ai.goals.overextension_days", 3.0)
            // TAOM's recruits of tier 3 to 6 cost twice as much, and the price of an upgrade follows them.
            .Default("economy.upgrade.mult", 4.0)
            // The user's simpler recruiting rights for Middle-earth (DECISIONS ME18): lords of the realm, or relation above
            // recruit.rights.realm_relation; no fee, premium, clan tier or partner policy. A player's own fiefs stay closed
            // to others until they allow them.
            .GivesWay("recruit.rights.player_min_tier", SimplerRights)
            .GivesWay("recruit.rights.free_relation", SimplerRights)
            .GivesWay("recruit.rights.paid_relation", SimplerRights)
            .GivesWay("recruit.rights.fee_percent", SimplerRights)
            .GivesWay("recruit.rights.premium_percent", SimplerRights)
            .GivesWay("recruit.rights.partner_policy", SimplerRights)
            // A little more often than in Calradia (one day in five), still far below the game's every day (ME19).
            .Default("recruit.mercenaries.rarity", 4.0)
            // The user: no government to manage in Middle-earth (ME20). Fiefs run on the game's and TAOM's own loyalty,
            // security and taxes.
            .GivesWay("gov", "the game's and TAOM's own loyalty, security and taxes (no government to manage in Middle-earth)");

        private const string SimplerRights = "Middle-earth's simpler recruiting rights: the lords of a realm, or a good relation with the place's lord or its ruler (recruit.rights.realm_relation)";
    }
}
