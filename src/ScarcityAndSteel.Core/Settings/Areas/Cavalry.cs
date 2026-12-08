namespace ScarcityAndSteel.Core.Settings
{
    // Owner: cavalry work package. Spec section 6.
    public static partial class K
    {
        public const string CavGallop = "cav.gallop.enabled";
        public const string CavGallopDistance = "cav.gallop.distance";
        public const string CavLance = "cav.lance.enabled";
        public const string CavLanceSpeed = "cav.lance.speed";
        public const string CavCycle = "cav.cycle.enabled";
        public const string CavCycleReformDistance = "cav.cycle.reform_distance";
        public const string CavSpread = "cav.spread.enabled";
        public const string CavPush = "cav.push.enabled";
        public const string CavFollow = "cav.follow.enabled";
        public const string CavImpact = "cav.impact.enabled";
        public const string CavImpactSpeedFactor = "cav.impact.speed_factor";
        public const string CavKnockdown = "cav.knockdown.enabled";
        public const string CavWeight = "cav.weight.enabled";
        public const string CavFear = "cav.fear.enabled";
        public const string CavHorseDamage = "cav.horse_damage.enabled";
        public const string CavHorseDamagePolearmMult = "cav.horse_damage.polearm_mult";
        public const string CavHorseDamageMissileMult = "cav.horse_damage.missile_mult";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCavalry()
        {
            const string a = AreaNames.Cavalry;
            Bool(a, K.CavGallop, true, "Full gallop", "Charging AI cavalry breaks into a full gallop near the enemy.");
            Float(a, K.CavGallopDistance, 70, 10, 300, "Gallop distance (m)", "Distance to the enemy at which charging cavalry gallops.");
            Bool(a, K.CavLance, true, "Lance switch", "AI riders switch to a couchable lance once the horse is fast enough.");
            Float(a, K.CavLanceSpeed, 6, 0, 20, "Lance switch speed (m/s)", "Horse speed above which AI riders switch to a couchable lance.");
            Bool(a, K.CavCycle, true, "Cycle charge", "After the clash, cavalry rides through, re-forms and charges again.");
            Float(a, K.CavCycleReformDistance, 80, 20, 300, "Re-form distance (m)", "How far beyond the enemy cavalry re-forms before charging again.");
            Bool(a, K.CavSpread, true, "Spread targets", "Each rider charges the enemy in front of him instead of piling onto one man.");
            Bool(a, K.CavPush, true, "Push through crowds", "Riders hemmed in by foot soldiers during a cycle charge spur their horses on.");
            Bool(a, K.CavFollow, true, "Follow Me", "Cavalry keeps up with the player's gallop and halts right behind him.");
            Bool(a, K.CavImpact, true, "Charge impact", "Galloping horses hit harder.");
            Float(a, K.CavImpactSpeedFactor, 1.08, 1, 2, "Charge speed factor", "1.08 gives about 17% more impact at a gallop.");
            Bool(a, K.CavKnockdown, true, "Knockdown and push-back", "Charging horses knock infantry down and push them aside more easily.");
            Bool(a, K.CavWeight, true, "Weight and speed", "Horse, horse armour and rider armour weight, and speed, decide how men are knocked aside.");
            Bool(a, K.CavFear, false, "Charge fear (experimental)", "Foot soldiers bowled over by a charge may panic briefly and run.");
            Bool(a, K.CavHorseDamage, true, "Horse vulnerability", "Horses take extra damage from polearms and missiles.");
            Float(a, K.CavHorseDamagePolearmMult, 6, 0, 20, "Horse damage from spears, pikes and lances", "Multiplier on damage horses take from spears, pikes and lances.");
            Float(a, K.CavHorseDamageMissileMult, 3.5, 0, 20, "Horse damage from arrows and bolts", "Multiplier on damage horses take from arrows and bolts.");
        }
    }
}
