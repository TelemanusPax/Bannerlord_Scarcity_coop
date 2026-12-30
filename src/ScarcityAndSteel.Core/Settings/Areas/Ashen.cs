namespace ScarcityAndSteel.Core.Settings
{
    // Owner: the Ashen Host (1.15.0). An invasion of Calradia, its warlord, its relics and the beacons against it.
    public static partial class K
    {
        public const string Ashen = "ashen.enabled";
        public const string AshenFirstOmenDays = "ashen.first_sign_days";
        public const string AshenOmenDays = "ashen.sign_days";
        public const string AshenStrength = "ashen.strength_percent";
        public const string AshenWaves = "ashen.landings";
        public const string AshenWaveDays = "ashen.landing_days";
        public const string AshenReturnYears = "ashen.return_years";
        public const string AshenTruce = "ashen.truce";
        public const string AshenBossHealth = "ashen.warlord.health";
        public const string AshenBossDamage = "ashen.warlord.damage";
        public const string AshenTorches = "ashen.fire.weapons_percent";
        public const string AshenArrows = "ashen.fire.arrows_percent";
        public const string AshenBurning = "ashen.fire.burning";
        public const string AshenRelics = "ashen.relics.enabled";
        public const string AshenBeacons = "ashen.beacons.enabled";
        public const string AshenBeaconLords = "ashen.beacons.lords";
        public const string AshenBeaconDays = "ashen.beacons.days";
        public const string AshenBeaconAgain = "ashen.beacons.again_days";
        public const string UiHotkeyWarTable = "ui.hotkey_war_table";
        public const string UiAshenFire = "ui.ashen_fire";
        public const string UiHornKey = "ui.horn_key";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterAshen()
        {
            const string a = AreaNames.Ashen;
            Bool(a, K.Ashen, true, "The Ashen Host",
                "An invasion from the sea. After three signs a warlord lands with an army about as strong as one realm, takes a town and burns its way inland, at war with everybody and deaf to peace. It ends when a player beats the warlord in battle. Follow it on the War Table (Ctrl+F6). Switched off, no Host lands; one that is already ashore goes on as an ordinary realm.");
            Int(a, K.AshenFirstOmenDays, 2, 0, 1000, "Days until the first sign",
                "Counted from the first day this campaign runs with the Ashen Host.");
            Int(a, K.AshenOmenDays, 3, 1, 100, "Days between the signs",
                "There are three signs, then the Host lands: with 2 days until the first and 3 between them it lands on the 11th day.");
            Int(a, K.AshenStrength, 100, 25, 300, "Strength of the Host (percent)",
                "100: a little more than an average realm of this campaign has in the field when it lands, at least 1,200 and at most 6,000 soldiers.");
            Int(a, K.AshenWaves, 3, 1, 10, "Landings", "How often ships come in, the first landing included. More only land while the Host holds a town.");
            Int(a, K.AshenWaveDays, 21, 3, 200, "Days between landings", "Later landings are much smaller than the first and fill up the Host's parties.");
            Int(a, K.AshenReturnYears, 3, 0, 50, "Years until the next Host", "After a Host is broken another gathers under another warlord. 0: never.");
            Bool(a, K.AshenTruce, true, "Struck realms make peace with each other",
                "A realm that loses a town or castle to the Host makes peace with every other realm the Host has robbed. Realms ruled by a player are never bound.");
            Float(a, K.AshenBossHealth, 8, 1, 50, "The warlord's health (times)",
                "How much more than an ordinary lord the warlord withstands in battle. His captains withstand about a third of it.");
            Float(a, K.AshenBossDamage, 1.5, 0.5, 5, "The warlord's damage (times)", "His captains get half of the extra. He grows more dangerous twice: at two thirds and at one third of his health.");
            Int(a, K.AshenTorches, 15, 0, 50, "Soldiers with burning weapons (percent)", "Of the Host's soldiers on foot who fight hand to hand. What they strike may burn.");
            Int(a, K.AshenArrows, 25, 0, 100, "Burning arrows (percent)", "Of the arrows and bolts the Host's archers shoot. Who is hit by one burns for some seconds.");
            Bool(a, K.AshenBurning, true, "Fire hurts", "On: whoever is set alight takes 4 damage a second for 5 seconds. Off: fire is only seen.");
            Bool(a, K.AshenRelics, true, "Relics",
                "The warlord and each of his captains carry a relic. Beat one in battle and it is yours: a burning blade, a horn that puts heart into your men, a coal that lets you stand up again. Give them to your companions on the War Table. If a lord of another realm is quicker, he carries it until somebody beats him.");
            Bool(a, K.AshenBeacons, true, "Beacons",
                "While the Host is ashore every player can light the beacons on the War Table: the nearest lords who aren't your enemies ride with you for some days.");
            Int(a, K.AshenBeaconLords, 6, 1, 20, "Lords who answer the beacons", "At most so many come, the nearest first.");
            Int(a, K.AshenBeaconDays, 10, 1, 60, "Days they stay", "Then they go their own ways again.");
            Int(a, K.AshenBeaconAgain, 21, 1, 200, "Days until the beacons can be lit again", "For each player.");
        }
    }
}
