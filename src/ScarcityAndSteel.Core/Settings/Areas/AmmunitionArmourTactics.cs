namespace ScarcityAndSteel.Core.Settings
{
    // Owner: armour, ammunition & tactics work package. Spec sections 3, 4 and the battle-tactics part of 5.
    public static partial class K
    {
        public const string Ammo = "ammo.enabled";
        public const string AmmoWinRecoveryPercent = "ammo.win_recovery_percent";
        public const string AmmoTroopsPerSupply = "ammo.troops_per_supply";
        public const string AmmoMinPercent = "ammo.min_percent";
        public const string AmmoUnsuppliedPercent = "ammo.unsupplied_percent";
        public const string AmmoThrown = "ammo.thrown";
        public const string AmmoBattleUsePercent = "ammo.battle_use_percent";
        public const string AmmoMeasurePlayerBattles = "ammo.measure_player_battles";
        public const string AmmoTownStock = "ammo.town_stock";
        public const string AmmoTownRestockPerDay = "ammo.town_restock_per_day";
        public const string AmmoAiTargetPercent = "ammo.ai_target_percent";
        public const string AmmoAiKeepGold = "ammo.ai_keep_gold";
        public const string AmmoStartPercent = "ammo.start_percent";
        public const string AmmoPlayerStartSupplies = "ammo.player_start_supplies";
        public const string AmmoCrateValue = "ammo.crate_value";
        public const string AmmoCrateWeight = "ammo.crate_weight";
        public const string AmmoNotify = "ammo.notify";
        public const string AmmoHeroes = "ammo.heroes.enabled";
        public const string AmmoHeroesThrown = "ammo.heroes.thrown";
        public const string AmmoRestockMenu = "ammo.restock_menu";

        public const string Armour = "armour.enabled";
        public const string ArmourStrength = "armour.strength";
        public const string ArmourAnchor14 = "armour.anchor_14";
        public const string ArmourAnchor18 = "armour.anchor_18";
        public const string ArmourAnchor25 = "armour.anchor_25";
        public const string ArmourAnchor36 = "armour.anchor_36";
        public const string ArmourAnchor57 = "armour.anchor_57";
        public const string ArmourHorse = "armour.horse";

        public const string Tactics = "tactics.enabled";
        public const string TacticsPlayerTeam = "tactics.player_team";
        public const string TacticsOtherCultures = "tactics.other_cultures";
        public const string TacticsCommitEnemyLoss = "tactics.commit_enemy_loss";
        public const string TacticsCommitSeconds = "tactics.commit_seconds";
        public const string TacticsAssaultEnemyLoss = "tactics.assault_enemy_loss";
        public const string TacticsAssaultSeconds = "tactics.assault_seconds";
        public const string TacticsFallbackRatio = "tactics.fallback_ratio";
        public const string TacticsAnnounce = "tactics.announce";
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
            Float(a, K.AmmoTroopsPerSupply, 5, 1, 100, "Ranged troops per crate",
                "One crate of Ammunition Supplies gives this many ranged troops a full load.");
            Float(a, K.AmmoMinPercent, 0, 0, 100, "Minimum ammunition carried (%)",
                "Ranged troops of a lord's party always carry at least this share of a full load, even with no supplies.");
            Float(a, K.AmmoUnsuppliedPercent, 100, 0, 100, "Ammunition of other parties (%)",
                "Bandits, caravans, garrisons, militia, villagers and custom battles have no supply stock; their ranged troops carry this share of a full load.");
            Bool(a, K.AmmoThrown, false, "Supplies also limit throwing weapons",
                "Also scale javelins, throwing axes, knives and stones (normally only arrows and bolts).");
            Float(a, K.AmmoBattleUsePercent, 60, 0, 100, "Ammunition used in unobserved battles (%)",
                "Share of the carried ammunition assumed fired in auto-resolved battles and in co-op battles, where shots cannot be counted.");
            Bool(a, K.AmmoMeasurePlayerBattles, true, "Count shots in your own battles",
                "Single-player: the ammunition actually fired in battles you fight decides how many crates are used.");
            Int(a, K.AmmoTownStock, 25, 0, 1000, "Town stock of supplies",
                "Towns restock Ammunition Supplies up to this many crates.");
            Int(a, K.AmmoTownRestockPerDay, 5, 0, 1000, "Town restock per day",
                "Crates of Ammunition Supplies each town adds per day until it reaches its stock.");
            Float(a, K.AmmoAiTargetPercent, 100, 0, 200, "AI lords' supply target (%)",
                "AI lords buy crates in towns until this share of their ranged troops is supplied. 0 = they never buy.");
            Int(a, K.AmmoAiKeepGold, 1000, 0, 1000000, "Gold AI lords keep",
                "AI lords only spend gold above this amount on Ammunition Supplies.");
            Float(a, K.AmmoStartPercent, 100, 0, 200, "Starting supplies of AI lords (%)",
                "At a new campaign (or when the mod is added to a running one) every AI lord party gets crates for this share of its ranged troops.");
            Int(a, K.AmmoPlayerStartSupplies, 4, 0, 1000, "Starting supplies of the player",
                "Crates of Ammunition Supplies the player's party starts with.");
            Int(a, K.AmmoCrateValue, 20, 1, 10000, "Price of a crate",
                "Base value of one crate of Ammunition Supplies in denars (town prices vary around it).");
            Float(a, K.AmmoCrateWeight, 4, 0, 100, "Weight of a crate", "Inventory weight of one crate of Ammunition Supplies.");
            Bool(a, K.AmmoNotify, true, "Ammunition messages",
                "Shows your party's ammunition supply when a battle starts and the crates used after a battle.");
            Bool(a, K.AmmoHeroes, true, "Heroes use supplies too",
                "The heroes of a player's party (the player and companions; in co-op every player's party) take their arrows, bolts and throwing weapons from the party's crates, before the troops. Without supplies they start a battle with empty quivers. AI lords' heroes keep their own.");
            Bool(a, K.AmmoHeroesThrown, true, "Heroes' throwing weapons use supplies",
                "Javelins, throwing axes and knives of a player's heroes also come from the crates, whatever the troops' setting above.");
            Bool(a, K.AmmoRestockMenu, true, "Restock option in towns",
                "A town menu option buys just the crates your heroes and ranged troops need for full loads, at the market's price.");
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
        }
    }
}
