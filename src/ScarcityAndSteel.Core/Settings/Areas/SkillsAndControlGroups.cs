namespace ScarcityAndSteel.Core.Settings
{
    // Owner: skills & UI work package. Spec sections 7 and the control-group part of 8.
    public static partial class K
    {
        public const string SkillsPool = "skills.pool.enabled";
        public const string SkillsPoolAutoInvest = "skills.pool.auto_invest";
        public const string SkillsPoolCoopRequests = "skills.pool.coop_requests";
        public const string SkillsPoolAutoMode = "skills.pool.auto_mode";
        public const string SkillsPoolReminder = "skills.pool.reminder";
        public const string SkillsXpBoost = "skills.xp_boost.enabled";
        public const string SkillsXpMult = "skills.xp_mult";
        public const string SkillsNoLearningDecay = "skills.no_learning_decay";
        public const string SkillsMaxLevelOn = "skills.max_level.enabled";
        public const string SkillsMaxLevel = "skills.max_level";

        public const string ControlGroups = "control_groups.enabled";
        public const string ControlGroupsReapply = "control_groups.reapply_after_deployment";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterSkills()
        {
            const string a = AreaNames.Skills;
            Bool(a, K.SkillsPool, true, "Skill XP pool",
                "Player, companions and family put all skill XP into one pool that can be spent on any skill (XP earned riding can buy Trade and the other way round). Their skills no longer level up by themselves.");
            Choice(a, K.SkillsPoolAutoInvest, 0, new[] { "Companions and family", "Everyone", "Nobody" }, "Who spends the pool automatically",
                "Heroes listed here have their pool spent automatically every hour; the rest spend it by hand in the Skill pool screen. In co-op this applies while players can spend by hand (next setting); otherwise the host spends every pool automatically (players steer it with focus points).");
            Bool(a, K.SkillsPoolCoopRequests, true, "Co-op: players spend their pools by hand",
                "Co-op: players spend their own character's and their clan's pools in the Skill pool screen, as in single-player; each click is sent to the host through Coop's chat, and the host checks it and spends. Who is spent automatically then follows the setting above. Off, or if Coop's chat can't be used: the host spends every pool automatically every hour (players steer it with focus points).");
            Choice(a, K.SkillsPoolAutoMode, 0, new[] { "By focus points", "Skill that earned it" }, "How the pool is spent automatically",
                "By focus points: skills with more focus get more levels (heroes without focus fall back to the skill that earned the XP). Skill that earned it: like vanilla, each skill levels from its own XP.");
            Bool(a, K.SkillsPoolReminder, true, "Daily reminder of unspent XP",
                "Once a day, tells you when your own pool can buy a level and how to open the Skill pool screen (single-player, and co-op players who spend their pool by hand).");
            Bool(a, K.SkillsXpBoost, true, "Faster skill XP for your clan",
                "Multiplies skill XP for the player, companions and family by the value below.");
            Float(a, K.SkillsXpMult, 4, 1, 50, "XP multiplier", "Multiplier on skill XP for the player, companions and family.");
            Bool(a, K.SkillsNoLearningDecay, true, "No learning-rate decay",
                "The learning rate no longer falls as skills level up past the learning limit (player, companions and family).");
            Bool(a, K.SkillsMaxLevelOn, true, "Raise the skill level cap",
                "Skills can rise up to the maximum below; the XP curve continues the vanilla curve smoothly past level 1024.");
            Int(a, K.SkillsMaxLevel, 2332, 300, 2334, "Maximum skill level",
                "Highest level any skill can reach (2334 is the most the game's XP numbers can hold).");
        }

        static partial void RegisterControlGroups()
        {
            const string a = AreaNames.ControlGroups;
            Bool(a, K.ControlGroups, true, "Control-group presets",
                "Assign a battle control group to each troop type and tier in the party screen; troops deploy in their group.");
            Bool(a, K.ControlGroupsReapply, true, "Re-apply after deployment",
                "When deployment ends, moves troops that the order-of-battle screen sorted elsewhere back into their preset group.");
        }
    }
}
