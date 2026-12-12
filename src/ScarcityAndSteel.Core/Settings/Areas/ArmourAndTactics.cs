namespace ScarcityAndSteel.Core.Settings
{
    // Owner: armour & tactics work package. Spec section 4 and the battle-tactics part of 5 (arrow logistics, spec
    // section 3, was removed in 1.4.0: DECISIONS AT31).
    public static partial class K
    {
        public const string Armour = "armour.enabled";
        public const string ArmourStrength = "armour.strength";
        public const string ArmourAnchor14 = "armour.anchor_14";
        public const string ArmourAnchor18 = "armour.anchor_18";
        public const string ArmourAnchor25 = "armour.anchor_25";
        public const string ArmourAnchor36 = "armour.anchor_36";
        public const string ArmourAnchor57 = "armour.anchor_57";
        public const string ArmourHorse = "armour.horse";
        public const string ArmourShieldDamage = "armour.shield_damage.enabled";
        public const string ArmourAutoResolve = "armour.autoresolve.enabled";
        public const string ArmourAutoResolveStrength = "armour.autoresolve.strength";
        public const string ArmourShieldDamageJavelinMult = "armour.shield_damage.javelin_mult";
        public const string ArmourShieldDamageAxeMult = "armour.shield_damage.throwing_axe_mult";

        public const string Tactics = "tactics.enabled";
        public const string TacticsPlayerTeam = "tactics.player_team";
        public const string TacticsOtherCultures = "tactics.other_cultures";
        public const string TacticsCommitEnemyLoss = "tactics.commit_enemy_loss";
        public const string TacticsCommitSeconds = "tactics.commit_seconds";
        public const string TacticsAssaultEnemyLoss = "tactics.assault_enemy_loss";
        public const string TacticsAssaultSeconds = "tactics.assault_seconds";
        public const string TacticsFallbackRatio = "tactics.fallback_ratio";
        public const string TacticsAnnounce = "tactics.announce";
        public const string TacticsTroopWake = "tactics.troop_wake";
        public const string TacticsTroopWakeSeconds = "tactics.troop_wake_seconds";
    }

    public static partial class SettingsCatalog
    {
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
            Bool(a, K.ArmourAutoResolve, true, "Armour counts in auto-resolve",
                "Auto-resolved battles take the armour buffs into account: a troop whose armour the buffs made stronger takes less damage from simulated hits, by as much as its real damage from a typical sword cut or spear thrust went down (scaled by the strength below). The game's own simulation looks at troop tiers only.");
            Float(a, K.ArmourAutoResolveStrength, 0.5, 0, 1.5, "Armour weight in auto-resolve",
                "How much of the real-battle damage reduction carries into auto-resolve: 1 = all of it, 0.5 = half (on a log scale, so damage x0.25 in battle becomes x0.5), 0 = none. The damage factor never goes below 0.25.");
            Bool(a, K.ArmourShieldDamage, true, "Heavy throwables break shields",
                "Thrown javelins, throwing spears and throwing axes do more damage to the shield they hit (multipliers below), so a few of them break it. Throwing knives, stones, arrows, bolts and melee hits are unchanged, and so is the damage to the man behind the shield.");
            Float(a, K.ArmourShieldDamageJavelinMult, 2.5, 1, 10, "Shield damage from javelins",
                "Multiplier on the damage a shield takes from a thrown javelin or throwing spear.");
            Float(a, K.ArmourShieldDamageAxeMult, 2.5, 1, 10, "Shield damage from throwing axes",
                "Multiplier on the damage a shield takes from a thrown throwing axe (on top of the game's own bonus for axes, if any).");
        }

        static partial void RegisterTactics()
        {
            const string a = AreaNames.Tactics;
            Bool(a, K.Tactics, true, "Culture battle tactics",
                "AI commanders fight using the battle tactics of their culture's army template.");
            Bool(a, K.TacticsPlayerTeam, true, "Also on your side",
                "AI-controlled formations on your own side follow your side's commander's plan (when an AI lord commands or you delegate command).");
            Bool(a, K.TacticsOtherCultures, false, "Borrow templates for other cultures",
                "Commanders whose culture has no army template (bandits, minor factions) use the closest template of any culture instead of the game's tactics.");
            Float(a, K.TacticsCommitEnemyLoss, 30, 0, 100, "Commit when the enemy has lost (%)",
                "A plan moves from its opening to its commit phase once the enemy has lost this share of its troops (scaled per plan).");
            Float(a, K.TacticsCommitSeconds, 150, 0, 3600, "Commit at the latest after (seconds)",
                "A plan commits after this many seconds even if the enemy is not weakened yet (scaled per plan).");
            Float(a, K.TacticsAssaultEnemyLoss, 60, 0, 100, "All-out attack when the enemy has lost (%)",
                "Everybody charges once the enemy has lost this share of its troops (scaled per plan).");
            Float(a, K.TacticsAssaultSeconds, 300, 0, 3600, "All-out attack at the latest after (seconds)",
                "Everybody charges after this many seconds, so two defensive plans never stall a battle (scaled per plan).");
            Float(a, K.TacticsFallbackRatio, 0.35, 0, 2, "Give up the plan below this strength ratio",
                "When a side's active troops fall below this fraction of the enemy's and keep falling, its commander drops the plan and the game's own battle AI takes over (it may retreat).");
            Bool(a, K.TacticsAnnounce, true, "Announce battle plans",
                "Shows which army template each AI commander fights with when a battle starts.");
            Bool(a, K.TacticsTroopWake, true, "Keep troops battle-ready",
                "Field battles: soldiers the game left unalerted or with the AI paused once deployment is over are woken the way the game wakes everyone when a battle starts, so they throw, charge and fight instead of standing idle under your orders. Checked every few moments, and at once for formations ordered to charge.");
            Float(a, K.TacticsTroopWakeSeconds, 1, 0.25, 10, "Battle-ready check every (seconds)",
                "How often the soldiers are checked once deployment is over.");
        }
    }
}
