namespace ScarcityAndSteel.Core.Settings
{
    // Owner: skills & UI work package. Spec sections 7 and the control-group part of 8.
    public static partial class K
    {
        public const string SkillsPool = "skills.pool.enabled";
        public const string SkillsXpMult = "skills.xp_mult";
        public const string SkillsNoLearningDecay = "skills.no_learning_decay";
        public const string SkillsMaxLevel = "skills.max_level";

        public const string ControlGroups = "control_groups.enabled";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterSkills()
        {
            const string a = AreaNames.Skills;
            Bool(a, K.SkillsPool, true, "Skill XP pool",
                "Player, companions and family put all skill XP into one pool that can be spent on any skill.");
            Float(a, K.SkillsXpMult, 4, 1, 50, "XP multiplier", "Multiplier on skill XP for the player, companions and family.");
            Bool(a, K.SkillsNoLearningDecay, true, "No learning-rate decay", "The learning rate no longer falls as skills level up.");
            Int(a, K.SkillsMaxLevel, 2332, 300, 5000, "Maximum skill level", "Highest level any skill can reach.");
        }

        static partial void RegisterControlGroups()
        {
            const string a = AreaNames.ControlGroups;
            Bool(a, K.ControlGroups, true, "Control-group presets",
                "Assign a battle control group to each troop type and tier in the party screen; troops deploy in their group.");
        }
    }
}
