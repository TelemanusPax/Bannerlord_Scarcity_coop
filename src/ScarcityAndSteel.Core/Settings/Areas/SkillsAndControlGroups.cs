namespace ScarcityAndSteel.Core.Settings
{
    // Owner: skills & UI work package. Spec sections 7 and the control-group part of 8.
    public static partial class K
    {
        public const string SkillsPool = "skills.pool.enabled";
        public const string SkillsPoolAutoSpend = "skills.pool.auto_spend";
        public const string SkillsPoolCoopRequests = "skills.pool.coop_requests";
        public const string SkillsPoolAutoMode = "skills.pool.auto_pick";
        public const string SkillsPoolReminder = "skills.pool.reminder";
        public const string SkillsTreeReplaceCharacterScreen = "skills.tree.replace_character_screen";
        public const string SkillsTreeHideLevelUpAlert = "skills.tree.hide_level_up_alert";
        public const string SkillsTreeMilestoneStep = "skills.tree.milestone_step";
        public const string SkillsTreeBothPerks = "skills.tree.both_perks";
        public const string SkillsTreeSecondPerkPercent = "skills.tree.second_perk_percent";
        public const string SkillsAutoPerks = "skills.auto_perks.enabled";
        public const string SkillsAutoPerksXpPercent = "skills.auto_perks.xp_percent";
        public const string SkillsAwards = "skills.awards.enabled";
        public const string SkillsAwardXpPerStrength = "skills.awards.xp_per_enemy_strength";
        public const string SkillsAwardTournamentXp = "skills.awards.tournament_xp";
        public const string SkillsAwardQuestXp = "skills.awards.quest_xp";
        public const string SkillsXpBoost = "skills.xp_boost.enabled";
        public const string SkillsXpMult = "skills.xp_mult";
        public const string SkillsCompanionXp = "skills.companion_xp.enabled";
        public const string SkillsCompanionXpMult = "skills.companion_xp.mult";
        public const string SkillsFlatLearning = "skills.flat_learning.enabled";
        public const string SkillsLearningRate = "skills.learning_rate";
        public const string SkillsNoLearningDecay = "skills.no_learning_decay";
        public const string SkillsMaxLevelOn = "skills.max_level.enabled";
        /// <summary>1.13.0: a new name for skills.max_level, whose old default stands written out in every settings file (SK47).</summary>
        public const string SkillsLevelCap = "skills.level_cap";
        public const string SkillsClanXpPercent = "skills.clan_xp_percent";
        public const string SkillsLords = "skills.lords.enabled";
        public const string SkillsLordsXpPercent = "skills.lords.xp_percent";

        public const string ControlGroups = "control_groups.enabled";
        public const string ControlGroupsReapply = "control_groups.reapply_after_deployment";
        public const string ControlGroupsPartyButton = "control_groups.party_button";

        // Player cleave (1.3.0)
        public const string SkillsCleave = "skills.cleave.enabled";
        public const string SkillsCleavePolearmSkill = "skills.cleave.polearm_skill";
        public const string SkillsCleaveTwoHandedSkill = "skills.cleave.two_handed_skill";
        public const string SkillsCleaveForceKept = "skills.cleave.force_kept";
        public const string SkillsCleaveMaxMen = "skills.cleave.max_men";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterSkills()
        {
            const string a = AreaNames.Skills;
            Bool(a, K.SkillsPool, true, "Skill XP pool",
                "Player, companions and family put all skill XP into one pool that buys levels in any skill on the skill tree (XP earned riding can buy Trade and the other way round; a level costs what it costs in vanilla). Their skills no longer level up by themselves.");
            Choice(a, K.SkillsPoolAutoSpend, 2, new[] { "Companions and family", "Everyone", "Nobody" }, "Who spends the pool automatically",
                "Heroes listed here have their pool spent automatically every hour; the rest keep their XP until you spend it by hand on the skill tree. In co-op this applies while players can spend by hand (next setting); otherwise the host spends every pool automatically.");
            Bool(a, K.SkillsPoolCoopRequests, true, "Co-op: players develop their heroes by hand",
                "Co-op: players buy levels and pick perks for their own character and their clan on the skill tree, as in single-player; each click is sent to the host through Coop's chat, and the host checks it and applies it. Who is spent automatically then follows the setting above. Off, or if Coop's chat can't be used: the host spends every pool automatically every hour, and perks are picked in the game's own character screen (Classic view).");
            Choice(a, K.SkillsPoolAutoMode, 0, new[] { "Skill that earned it", "Best three skills" }, "How the pool is spent automatically",
                "Skill that earned it: like vanilla, each skill levels from its own XP (victory awards are spread over a hero's skills by their levels, so they follow what the hero uses). Best three skills: everything goes to the hero's three highest skills, the lowest of them first.");
            Bool(a, K.SkillsPoolReminder, true, "Daily reminder of unspent XP",
                "Once a day, tells you when your own pool can buy a level and how to open the skill tree (single-player, and co-op players who spend their pool by hand).");
            Bool(a, K.SkillsTreeReplaceCharacterScreen, true, "Skill tree replaces the character screen",
                "The character screen (C key and the character button on the campaign map, also when switching over from another screen) opens the skill tree instead; its Classic view button still opens the game's own screen. In Middle-earth its Career button opens your career in Tales from the Age of Men. Inside scenes (towns, battles) the game's screen stays.");
            Bool(a, K.SkillsTreeHideLevelUpAlert, true, "No level-up alert",
                "Character level-ups no longer light up the character button: their attribute and focus points do nothing with the skill tree. New perks to pick still do.");
            Int(a, K.SkillsTreeMilestoneStep, 250, 50, 1000, "Mastery milestone spacing",
                "Above the last perk tier the skill tree shows a mastery stretch up to the level cap, with a marker every this many levels.");
            Bool(a, K.SkillsTreeBothPerks, true, "Take both perks of a tier",
                "Once one perk of a tier is taken, the other one can be taken as well on the skill tree (\"Also take\"), paid with skill XP from the hero's pool (price below); both perks then work. Player, companions and family; needs the skill XP pool. The game's own character screen (Classic view) still allows one perk per tier.");
            Int(a, K.SkillsTreeSecondPerkPercent, 10, 0, 100, "Price of the second perk (%)",
                "The second perk of a tier costs this percentage of the XP a skill needs from level 0 to the tier's level, at least 1 XP: at 10%, 635 XP for a tier at 25 and 385,110 XP for one at 275. Taken from the hero's pool, the perk's own skill first; no skill loses a level.");
            Bool(a, K.SkillsAutoPerks, true, "Companions and family take their perks by themselves",
                "Companions and family of your clan take every perk their skills reach, both of each pair, at once and free. You only choose which skills their XP goes into. Your own character still picks perks by hand. In return they earn the share of skill XP below. Off: their perks are picked and paid for like yours; perks they have stay.");
            Int(a, K.SkillsAutoPerksXpPercent, 85, 10, 100, "Companion and family skill XP (%)",
                "While the setting above is on, companions and family earn this percentage of the skill XP they would earn otherwise, from what they do and from victories and tournaments. Your own character earns the full amount.");
            Bool(a, K.SkillsAwards, true, "Skill XP for victories",
                "Winning battles (field battles, sieges, raids, hideouts), tournaments and quests puts skill XP into the pool of the player clan's heroes who took part. Without the skill XP pool it goes straight into their skills.");
            Float(a, K.SkillsAwardXpPerStrength, 400, 0, 5000, "XP per enemy strength",
                "Battle award for every hero of yours in the winning parties: the strength of the enemies defeated (the game's own troop power of every enemy killed or wounded, a tenth of it for those who fled: a recruit about 0.7, a tier-3 soldier 1.3, a tier-6 elite 2.6, lords more) times this. Beating a party of about 50 ordinary troops gives roughly 15,000 to 25,000 XP: a few levels in a skill around 100. Not multiplied by the XP multiplier.");
            Int(a, K.SkillsAwardTournamentXp, 6000, 0, 1000000, "Tournament win XP",
                "Skill XP for a hero of yours who wins a tournament.");
            Int(a, K.SkillsAwardQuestXp, 4000, 0, 1000000, "Quest XP",
                "Skill XP for your character when a quest ends successfully.");
            Bool(a, K.SkillsXpBoost, true, "Faster skill XP for your clan",
                "Multiplies skill XP for the player, companions and family by the value below.");
            Float(a, K.SkillsXpMult, 4, 1, 50, "XP multiplier", "Multiplier on skill XP for the player, companions and family.");
            Bool(a, K.SkillsCompanionXp, true, "Extra XP for companions and family",
                "Companions and family members of your clan (not you) gain skill XP this many times faster again, on top of the multiplier above: at 4 and 5 they learn 20 times as fast as in vanilla, you 4 times.");
            Float(a, K.SkillsCompanionXpMult, 5, 1, 50, "Companion and family XP multiplier",
                "Extra multiplier on skill XP for your companions and family members, on top of the clan's XP multiplier.");
            Bool(a, K.SkillsFlatLearning, true, "Learning rate ignores attributes and focus",
                "Player, companions and family learn every skill at the rate below, whatever their attributes, focus points or skill level (no learning limit). Off: vanilla learning rates.");
            Float(a, K.SkillsLearningRate, 5, 0.5, 20, "Learning rate",
                "Learning rate of the player, companions and family when the setting above is on (vanilla gives 5.25 for a skill with attribute 3 and two focus points).");
            Bool(a, K.SkillsNoLearningDecay, true, "No learning-rate decay",
                "With vanilla learning rates (setting above off): the rate no longer falls as skills level up past the learning limit (player, companions and family).");
            Int(a, K.SkillsClanXpPercent, 90, 10, 100, "Your clan's share of the configured skill XP (%)",
                "Your character, companions and family earn this percentage of the skill XP the settings above come to, also from victories, tournaments and quests. 100: the full amount.");
            Bool(a, K.SkillsLords, true, "AI lords learn like you",
                "Lords of every other clan learn at the flat learning rate and with your XP multiplier (their share of it below), without a learning limit, so they can reach the same skill cap as you. They take their perks by themselves, one of each pair. Off: vanilla learning for them.");
            Int(a, K.SkillsLordsXpPercent, 75, 0, 200, "AI lords' share of your skill XP (%)",
                "Skill XP of AI lords as a percentage of your character's configured XP multiplier: at 75 and a multiplier of 4 they earn 3 times vanilla's.");
            Bool(a, K.SkillsMaxLevelOn, true, "Skill level cap",
                "Skills of every hero stop rising at the cap below. Off: vanilla's 1023. A skill that is already higher keeps its level.");
            Int(a, K.SkillsLevelCap, 350, 300, 2334, "Highest skill level",
                "The level at which every skill of every hero (you, companions, family and AI lords) stops rising. Up to 2334, the most the game's XP numbers can hold.");
            Bool(a, K.SkillsCleave, true, "Cleave (your character only)",
                "Your own character's swings cut through the first man and on into the next: a two-handed polearm with Polearm above the skill below, or a two-handed sword, axe or mace with Two Handed above its skill below. Not companions or troops; in co-op each player's own character. A shield block or a hit that does no damage still stops the swing.");
            Int(a, K.SkillsCleavePolearmSkill, 250, 0, 2334, "Cleave: Polearm skill",
                "Your Polearm skill must be above this to cleave with a swung two-handed polearm.");
            Int(a, K.SkillsCleaveTwoHandedSkill, 250, 0, 2334, "Cleave: Two Handed skill",
                "Your Two Handed skill must be above this to cleave with a two-handed sword, axe or mace.");
            Float(a, K.SkillsCleaveForceKept, 0.6, 0.5, 0.95, "Cleave: force carried on",
                "Share of the swing's force carried into the next man: at 0.6 the second man is hit with 60% of it and the third with 36%. The game's own two-handed axes and maces keep at most half (less what armour absorbed), and nothing else carries on.");
            Int(a, K.SkillsCleaveMaxMen, 3, 2, 10, "Cleave: most men per swing",
                "Most men one swing cuts through (at least two). The swing also stops when its force would drop below a quarter.");
        }

        static partial void RegisterControlGroups()
        {
            const string a = AreaNames.ControlGroups;
            Bool(a, K.ControlGroups, true, "Control-group presets",
                "Assign a battle control group to each troop type and tier (Control groups button in the party screen, or the hotkey); your troops deploy in their group in battles you command, with any number of troops.");
            Bool(a, K.ControlGroupsReapply, true, "Re-apply after deployment",
                "When deployment ends, moves troops that the order-of-battle screen sorted elsewhere back into their preset group.");
            Bool(a, K.ControlGroupsPartyButton, true, "Control groups button in the party screen",
                "Shows a \"Control groups\" button at the bottom of the party screen on the campaign map, above Cancel and Done, that opens the preset editor (the hotkey works as well). Presets work with any number of troops.");
        }
    }
}
