namespace ScarcityAndSteel.Core.Settings
{
    // Owner: armour, ammunition & tactics work package. Spec sections 3, 4 and the battle-tactics part of 5.
    public static partial class K
    {
        public const string Ammo = "ammo.enabled";
        public const string AmmoWinRecoveryPercent = "ammo.win_recovery_percent";

        public const string Armour = "armour.enabled";
        public const string ArmourStrength = "armour.strength";
        public const string ArmourAnchor14 = "armour.anchor_14";
        public const string ArmourAnchor18 = "armour.anchor_18";
        public const string ArmourAnchor25 = "armour.anchor_25";
        public const string ArmourAnchor36 = "armour.anchor_36";
        public const string ArmourAnchor57 = "armour.anchor_57";
        public const string ArmourHorse = "armour.horse";

        public const string Tactics = "tactics.enabled";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterAmmunition()
        {
            const string a = AreaNames.Ammunition;
            Bool(a, K.Ammo, true, "Arrow logistics",
                "Ranged troops carry ammunition according to their party's ammunition supply.");
            Float(a, K.AmmoWinRecoveryPercent, 50, 0, 100, "Ammunition recovered after a win (%)",
                "Share of the ammunition spent in a won battle that the winning side's parties get back.");
        }

        static partial void RegisterArmour()
        {
            const string a = AreaNames.Armour;
            Bool(a, K.Armour, true, "Expensive armour buffs",
                "Armour values rise along a gently exponential curve: clothing unchanged, low-tier armour a little, top-tier a lot.");
            Float(a, K.ArmourStrength, 1, 0, 3, "Curve strength", "0 = vanilla values, 1 = the anchors below, above 1 exaggerates.");
            Float(a, K.ArmourAnchor14, 17, 0, 300, "Armour 14 becomes", "Vanilla 14 (Patched Gambeson) maps to this value.");
            Float(a, K.ArmourAnchor18, 22, 0, 300, "Armour 18 becomes", "Vanilla 18 (Cured Studded Leather Armor) maps to this value.");
            Float(a, K.ArmourAnchor25, 35, 0, 300, "Armour 25 becomes", "Vanilla 25 (Mail Shirt) maps to this value.");
            Float(a, K.ArmourAnchor36, 56, 0, 300, "Armour 36 becomes", "Vanilla 36 (Mirrored Brigandine Armor) maps to this value.");
            Float(a, K.ArmourAnchor57, 87, 0, 300, "Armour 57 becomes", "Vanilla 57 (Heavy Scale Armor over Mail Hauberk) maps to this value.");
            Bool(a, K.ArmourHorse, false, "Apply the curve to horse armour", "Also raises horse barding values.");
        }

        static partial void RegisterTactics()
        {
            const string a = AreaNames.Tactics;
            Bool(a, K.Tactics, true, "Culture battle tactics",
                "AI commanders fight using the battle tactics of their culture's army template.");
        }
    }
}
