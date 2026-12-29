namespace ScarcityAndSteel.Core.Settings
{
    // Names and looks of the players' clan members, and veterans who become companions.
    public static partial class K
    {
        public const string CharactersRename = "characters.rename";
        public const string CharactersAppearance = "characters.appearance";
        public const string CharactersAppearanceGender = "characters.appearance_gender";
        public const string CharactersAge = "characters.age";

        public const string CharactersPromotion = "characters.promotion";
        public const string CharactersPromotionKills = "characters.promotion_kills";
        public const string CharactersPromotionTier = "characters.promotion_tier";
        public const string CharactersPromotionSkillBonus = "characters.promotion_skill_bonus";
        public const string CharactersPromotionAttributeBonus = "characters.promotion_attribute_bonus";
        public const string CharactersPromotionWounded = "characters.promotion_wounded";
        public const string CharactersPromotionPerBattle = "characters.promotion_per_battle";
        public const string CharactersPromotionOverLimit = "characters.promotion_over_limit";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCharacters()
        {
            const string a = AreaNames.Characters;
            Bool(a, K.CharactersRename, true, "Rename clan members",
                "On the Clan screen's Members page, click a character's name (or 'Rename') to change it: yourself, family and " +
                "companions alike. Free, any time.");
            Bool(a, K.CharactersAppearance, true, "Edit appearance",
                "The Clan screen's Members page gets an 'Edit appearance' button for every grown member of your clan, with " +
                "everything the character creation's face editor offers. Free, any time; skills, age, origins and story stay as they are.");
            Bool(a, K.CharactersAppearanceGender, false, "Edit appearance: gender too",
                "Lets the editor change a character's gender as well. This is more than looks (marriage and children depend on it), " +
                "so it is off, and never offered for someone who is married or has children.");
            Bool(a, K.CharactersAge, false, "Change age",
                "Adds 'Change age' for grown clan members (18 to 90). This is more than looks: age decides who can have children and " +
                "when people die of old age.");

            Bool(a, K.CharactersPromotion, true, "Promote exceptional soldiers",
                "After a battle, a soldier of your own party with enough kills can become a companion: a screen after the loot " +
                "and prisoners asks. The troop leaves the party's ranks and a hero with a name from their culture, their gear and " +
                "slightly better skills joins.");
            Int(a, K.CharactersPromotionKills, 10, 1, 200, "Kills needed in one battle",
                "Enemies one soldier must have killed or knocked out in the battle you fought.");
            Int(a, K.CharactersPromotionTier, 5, 1, 10, "Lowest troop tier", "Troops below this tier are never offered.");
            Int(a, K.CharactersPromotionSkillBonus, 15, 0, 200, "Skill bonus",
                "Added to each combat skill the troop type has.");
            Int(a, K.CharactersPromotionAttributeBonus, 1, 0, 5, "Attribute bonus",
                "Added to the new companion's Vigor, Control and Endurance (never above 10).");
            Bool(a, K.CharactersPromotionWounded, true, "Wounded soldiers count",
                "A soldier who was knocked out in the battle can still be promoted; they join wounded. The dead can't.");
            Int(a, K.CharactersPromotionPerBattle, 3, 1, 20, "Promotions per battle",
                "How many of a battle's eligible soldiers you may promote, best first.");
            Bool(a, K.CharactersPromotionOverLimit, false, "Ignore the companion limit",
                "Off: with no free companion place, the screen says so and nobody can be promoted. On: promotions may go over the limit.");
        }
    }
}
