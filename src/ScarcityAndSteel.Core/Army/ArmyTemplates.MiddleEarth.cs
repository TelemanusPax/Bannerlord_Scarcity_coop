namespace ScarcityAndSteel.Core.Army
{
    public static partial class ArmyTemplates
    {
        /// <summary>
        /// The peoples of Tales from the Age of Men, by the culture ids its data gives them: it keeps some of the game's own,
        /// so Dunland is "empire", Rohan "vlandia", Dale "sturgia", Harad "aserai" and Rhun "khuzait". The shares follow each
        /// people's soldiers: how many of them fight on foot, with bows or crossbows, and mounted (DECISIONS ME5).
        /// </summary>
        private static readonly ArmyTemplate[] MiddleEarth =
        {
            // The Free Peoples
            new ArmyTemplate("gondor_shields", "gondor", "Host of Minas Tirith", 60, 25, 0, 15, 0,
                "Spears and tall shields hold the line and archers shoot over it; horsemen guard the flanks until the enemy wavers."),
            new ArmyTemplate("gondor_rangers", "gondor", "Rangers of Ithilien", 40, 50, 0, 10, 0,
                "Archers on high ground behind a screen of spears; horsemen drive off whoever comes near them."),
            new ArmyTemplate("rohan_eored", "vlandia", "Eored of the Mark", 15, 5, 0, 60, 20,
                "Riders kept together charge flanks and rear, draw off and charge again; those on foot pin the enemy."),
            new ArmyTemplate("rohan_muster", "vlandia", "Muster of the Westfold", 50, 15, 0, 25, 10,
                "A shield wall with archers behind holds; the riders wait for a weak spot and charge it as one."),
            new ArmyTemplate("dale_bowmen", "sturgia", "Bowmen of Dale", 35, 45, 10, 10, 0,
                "Archers on high ground behind a screen of shields; the line holds while they shoot."),
            new ArmyTemplate("dale_laketown", "sturgia", "Levy of Esgaroth", 55, 20, 5, 20, 0,
                "A shield wall takes the charge, archers shoot from behind it and horsemen guard its flanks."),
            new ArmyTemplate("erebor_shields", "erebor", "Shield Wall of Erebor", 75, 5, 15, 5, 0,
                "A slow, closed advance of shields with crossbows behind; it breaks whatever it reaches."),
            new ArmyTemplate("erebor_ironhills", "erebor", "Host of the Iron Hills", 60, 5, 15, 20, 0,
                "Heavy foot engages; the mounted dwarves charge as one where the line thins."),
            new ArmyTemplate("eredluin_company", "eredluin", "Companies of the Blue Mountains", 70, 10, 20, 0, 0,
                "Shields hold while crossbows and bows thin the enemy; then the whole line advances."),
            new ArmyTemplate("lindon_host", "lindon", "Host of Lindon", 45, 30, 0, 20, 5,
                "Elven spears in the centre with archers behind; riders on the flanks use every opening."),
            new ArmyTemplate("rivendell_host", "rivendell", "Host of Imladris", 45, 35, 0, 15, 5,
                "Elven spears in the centre with archers behind; riders on the flanks use every opening."),
            new ArmyTemplate("rivendell_riders", "rivendell", "Riders of Imladris", 25, 20, 0, 45, 10,
                "Riders kept together charge flanks and rear again and again while spears and archers hold the enemy."),
            new ArmyTemplate("lorien_bows", "lothlorien", "Galadhrim", 40, 55, 0, 5, 0,
                "Archers on high ground behind a thin line of spears; the line does not leave them."),
            new ArmyTemplate("mirkwood_hunt", "mirkwood", "Woodland Guard", 45, 50, 0, 5, 0,
                "Spears hold while the archers shoot; once the enemy is weak the line advances and the archers hunt freely."),
            new ArmyTemplate("dorwinion_levy", "dorwinion", "Levy of Dorwinion", 60, 30, 0, 10, 0,
                "Spears hold and archers shoot from behind; the few horsemen guard the flanks."),
            new ArmyTemplate("anduin_host", "anduinvale", "Men of the Vale", 65, 25, 0, 10, 0,
                "The line advances in good order under its archers' cover and charges home."),
            new ArmyTemplate("woodmen_host", "angaladh", "Woodmen of Angaladh", 65, 35, 0, 0, 0,
                "Spears hold while the archers shoot; the line advances once the enemy is weakened."),
            new ArmyTemplate("arthedain_host", "arthedain", "Dunedain of Arthedain", 55, 30, 0, 15, 0,
                "Spears and shields hold with archers behind; horsemen guard the flanks, then ride around them."),
            new ArmyTemplate("cardolan_host", "cardolan", "Host of Cardolan", 50, 25, 0, 25, 0,
                "Spears in the centre with archers behind; horsemen on both flanks use every opening."),
            new ArmyTemplate("rhovanion_riders", "southrhovanion", "Horsemen of Rhovanion", 35, 20, 0, 30, 15,
                "Mounted archers wear the enemy down; then the horsemen charge its flanks together."),

            // The Shadow and its allies
            new ArmyTemplate("mordor_horde", "mordor", "Horde of Mordor", 70, 25, 0, 5, 0,
                "The mass advances under its archers' arrows and charges early, all at once."),
            new ArmyTemplate("mordor_morannon", "mordor", "Garrison of the Black Gate", 55, 25, 0, 20, 0,
                "A closed advance with archers behind; riders guard the flanks, then ride around them."),
            new ArmyTemplate("isengard_uruks", "isengard", "Uruk-hai of Isengard", 65, 5, 20, 10, 0,
                "Shields and pikes advance in closed ranks with crossbows behind, then charge."),
            new ArmyTemplate("isengard_wargs", "isengard", "Warg Riders of Isengard", 45, 5, 15, 35, 0,
                "The foot engages at once; the warg riders charge flanks and rear again and again."),
            new ArmyTemplate("dolguldur_host", "dolguldur", "Host of Dol Guldur", 55, 30, 0, 15, 0,
                "Arrows first from behind a slow advance; riders fall on the flanks once the enemy thins."),
            new ArmyTemplate("gundabad_host", "gundabad", "Host of Gundabad", 55, 15, 0, 20, 10,
                "The foot advances and engages early; the wolf riders break in together where the line thins."),
            new ArmyTemplate("goblin_swarm", "goblin", "Goblin Swarm", 60, 25, 0, 15, 0,
                "Everything goes forward early and tries to swamp the enemy."),
            new ArmyTemplate("dunland_warband", "empire", "Dunlending Warband", 70, 15, 0, 10, 5,
                "Javelins at close range and an early charge of the whole warband."),
            new ArmyTemplate("rhudaur_hillmen", "rhudaur", "Hillmen of Rhudaur", 70, 25, 0, 5, 0,
                "The hillmen advance under their archers' cover and charge early."),
            new ArmyTemplate("harad_riders", "aserai", "Riders of Harad", 20, 20, 0, 60, 0,
                "Riders circle to the flanks and charge again and again; foot and archers hold the middle."),
            new ArmyTemplate("harad_host", "aserai", "Host of the Haradrim", 40, 30, 0, 30, 0,
                "Spears in the centre with archers behind; riders on both flanks use every opening."),
            new ArmyTemplate("shaghana_host", "shaghana", "Host of Shaghana", 45, 30, 0, 25, 0,
                "Spears in the centre with archers behind; riders on both flanks use every opening."),
            new ArmyTemplate("rhun_dragons", "khuzait", "Dragon Host of Rhun", 60, 20, 5, 15, 0,
                "A closed advance of shields and long spears with archers behind; riders guard the flanks."),
            new ArmyTemplate("rhun_wainriders", "khuzait", "Wainriders", 20, 15, 0, 40, 25,
                "Mounted archers harass from every side; the riders charge the flanks when the enemy is spread out."),
            new ArmyTemplate("umbar_corsairs", "umbar", "Corsairs of Umbar", 70, 25, 0, 5, 0,
                "The corsairs go forward under their archers' arrows and charge early.")
        };
    }
}
