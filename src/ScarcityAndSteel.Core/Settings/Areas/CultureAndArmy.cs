namespace ScarcityAndSteel.Core.Settings
{
    // Owner: culture work package. Spec sections 5 (templates, recruit rarity) and 9 (culture mixture).
    public static partial class K
    {
        public const string ArmyTemplates = "army.templates.enabled";
        public const string ArmyRarity = "army.rarity.enabled";

        public const string CultureMixture = "culture.mixture.enabled";
        public const string CultureLoyalty = "culture.loyalty.enabled";
        public const string CultureNotables = "culture.notables.enabled";
        public const string CulturePopulation = "culture.population.enabled";
        public const string CultureNameplate = "culture.nameplate.enabled";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterArmy()
        {
            const string a = AreaNames.Army;
            Bool(a, K.ArmyTemplates, true, "Culture army templates",
                "AI commanders recruit toward their culture's army template when the right recruits are available.");
            Bool(a, K.ArmyRarity, true, "Template recruit rarities",
                "Templates adjust which recruit types appear, and how often, in each culture's towns and villages, without loosening scarcity.");
        }

        static partial void RegisterCulture()
        {
            const string a = AreaNames.Culture;
            Bool(a, K.CultureMixture, true, "Culture is a mixture",
                "Every settlement holds a share of each culture that drifts with neighbours, governor and the realm that holds it.");
            Bool(a, K.CultureLoyalty, true, "Fading conquest penalty",
                "The culture loyalty penalty follows the realm's share of the settlement and fades day by day.");
            Bool(a, K.CultureNotables, true, "Notables come over", "Notables adopt the new culture one by one, least powerful first.");
            Bool(a, K.CulturePopulation, true, "The people change",
                "Militia, shopkeepers, tavern crowds and villagers follow the settlement's current culture.");
            Bool(a, K.CultureNameplate, true, "Culture on the nameplate",
                "Settlement nameplates show the culture mixture and how much it moved today.");
        }
    }
}
