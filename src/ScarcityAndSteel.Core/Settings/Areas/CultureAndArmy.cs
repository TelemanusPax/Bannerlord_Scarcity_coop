namespace ScarcityAndSteel.Core.Settings
{
    // Owner: culture work package. Spec sections 5 (templates, recruit rarity) and 9 (culture mixture).
    public static partial class K
    {
        public const string ArmyTemplates = "army.templates.enabled";
        public const string ArmyTemplatesWarFreeFill = "army.templates.war_free_fill";
        public const string ArmyTemplatesPeaceFreeFill = "army.templates.peace_free_fill";
        public const string ArmyTemplatesFitShare = "army.templates.fit_share";
        public const string ArmyTemplatesUpgrades = "army.templates.upgrades.enabled";
        public const string ArmyRarity = "army.rarity.enabled";
        public const string ArmyRarityMinElite = "army.rarity.min_elite_share";
        public const string ArmyRarityMaxElite = "army.rarity.max_elite_share";
        public const string ArmyRarityStrength = "army.rarity.strength";

        public const string CultureMixture = "culture.mixture.enabled";
        public const string CultureRadius = "culture.mixture.radius";
        public const string CultureNeighbourPull = "culture.mixture.neighbour_pull";
        public const string CultureBoundPull = "culture.mixture.bound_pull";
        public const string CultureTownSource = "culture.mixture.town_source";
        public const string CultureCastleSource = "culture.mixture.castle_source";
        public const string CultureVillageSource = "culture.mixture.village_source";
        public const string CultureTownInertia = "culture.mixture.town_inertia";
        public const string CultureCastleInertia = "culture.mixture.castle_inertia";
        public const string CultureVillageInertia = "culture.mixture.village_inertia";
        public const string CultureGovernorPull = "culture.mixture.governor_pull";
        public const string CultureVillageGovernorFactor = "culture.mixture.village_governor_factor";
        public const string CultureRealmBase = "culture.mixture.realm_base";
        public const string CultureRealmGrowth = "culture.mixture.realm_growth";
        public const string CultureInitialTenureDays = "culture.mixture.initial_tenure_days";
        public const string CultureLoyalty = "culture.loyalty.enabled";
        public const string CultureLoyaltyPenaltyMult = "culture.loyalty.penalty_mult";
        public const string CultureNotables = "culture.notables.enabled";
        public const string CultureNotablesThreshold = "culture.notables.threshold";
        public const string CultureNotablesRecruits = "culture.notables.recruits.enabled";
        public const string CulturePopulation = "culture.population.enabled";
        public const string CultureStones = "culture.stones.enabled";
        // Renamed from culture.nameplate.enabled when its default went from on to off (1.1.1): settings.ini and saves
        // keep every key's value, so under the old name 1.0's "on" would have kept the culture on the map's names.
        public const string CultureNameplate = "culture.nameplate.on_map";
        public const string CultureNameplateMixedBelow = "culture.nameplate.mixed_below";
        public const string CultureNameplateMovedFromPercent = "culture.nameplate.moved_from_percent";
        public const string CultureNameplateMaxCultures = "culture.nameplate.max_cultures";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterArmy()
        {
            const string a = AreaNames.Army;
            Bool(a, K.ArmyTemplates, true, "Culture army templates",
                "AI commanders recruit toward their culture's army template when the right recruits are available.");
            Float(a, K.ArmyTemplatesWarFreeFill, 0.5, 0, 1, "At war, take anything below this strength",
                "At war, a commander whose party holds less than this fraction of its size limit recruits whatever he finds. Above it he prefers recruits that fill his template's gaps, but still takes others when none are on offer.");
            Float(a, K.ArmyTemplatesPeaceFreeFill, 0.25, 0, 1, "In peace, take anything below this strength",
                "In peace, a commander whose party holds less than this fraction of its size limit recruits whatever he finds. Above it he only takes recruits that fill his template's gaps.");
            Float(a, K.ArmyTemplatesFitShare, 0.5, 0, 1, "Share of a recruit's line that must fit",
                "A recruit fits the template when at least this share of the troops it can become (its upgrade line) are roles the party is short of.");
            Bool(a, K.ArmyTemplatesUpgrades, true, "Upgrade toward the template",
                "When a troop can upgrade along several branches, AI commanders pick the branch that best fills their template's gaps.");
            Bool(a, K.ArmyRarity, true, "Template recruit rarities",
                "Templates adjust which recruit types appear, and how often, in each culture's towns and villages, without loosening scarcity.");
            Float(a, K.ArmyRarityMinElite, 0.10, 0, 1, "Lowest noble recruit share",
                "A culture's share of noble (elite line) recruits never falls below this, whatever its templates ask for.");
            Float(a, K.ArmyRarityMaxElite, 0.70, 0, 1, "Highest noble recruit share",
                "A culture's share of noble (elite line) recruits never rises above this, whatever its templates ask for.");
            Float(a, K.ArmyRarityStrength, 1.0, 0, 1, "Rarity adjustment strength",
                "0 keeps vanilla's recruit types (noble recruits only in castle villages); 1 gives the shares the templates ask for.");
        }

        static partial void RegisterCulture()
        {
            const string a = AreaNames.Culture;
            Bool(a, K.CultureMixture, true, "Culture is a mixture",
                "Every settlement holds a share of each culture that drifts with neighbours, governor and the realm that holds it.");
            Float(a, K.CultureRadius, 50, 0, 300, "Neighbour radius",
                "Settlements closer than this (campaign map units) pull on each other's culture; the pull fades to nothing at this distance.");
            Float(a, K.CultureNeighbourPull, 0.025, 0, 0.5, "Neighbour pull",
                "Daily pull of a neighbouring town standing right next to a village, relative to the village's own inertia of 1.");
            Float(a, K.CultureBoundPull, 0.02, 0, 0.5, "Bound village pull",
                "Daily pull between a village and the town or castle it belongs to, in both directions (times the puller's weight).");
            Float(a, K.CultureTownSource, 1.0, 0, 5, "Town pull weight",
                "How hard a town pulls its neighbours toward its culture.");
            Float(a, K.CultureCastleSource, 0.6, 0, 5, "Castle pull weight",
                "How hard a castle pulls its neighbours toward its culture.");
            Float(a, K.CultureVillageSource, 0.3, 0, 5, "Village pull weight",
                "How hard a village pulls its neighbours toward its culture.");
            Float(a, K.CultureTownInertia, 2.0, 0.1, 20, "Town inertia",
                "How strongly a town keeps its own mixture; higher means slower drift.");
            Float(a, K.CultureCastleInertia, 1.5, 0.1, 20, "Castle inertia",
                "How strongly a castle keeps its own mixture; higher means slower drift.");
            Float(a, K.CultureVillageInertia, 1.0, 0.1, 20, "Village inertia",
                "How strongly a village keeps its own mixture; higher means slower drift.");
            Float(a, K.CultureGovernorPull, 0.006, 0, 0.5, "Governor pull",
                "Daily pull of a town's or castle's governor toward the governor's own culture.");
            Float(a, K.CultureVillageGovernorFactor, 0.5, 0, 1, "Governor pull on villages",
                "Villages feel their town's or castle's governor at this fraction of the governor pull.");
            Float(a, K.CultureRealmBase, 0.002, 0, 0.5, "Realm pull on the first day",
                "Daily pull toward the culture of the realm (kingdom, or a clan without one) that holds the settlement, on its first day.");
            Float(a, K.CultureRealmGrowth, 0.00012, 0.000001, 0.01, "Realm pull growth per day",
                "Added to the realm's pull for every uninterrupted day of tenure. It never stops growing, so the realm always wins in the end. The clock restarts when the land passes to a realm of another culture.");
            Int(a, K.CultureInitialTenureDays, 840, 0, 100000, "Tenure already served at the start",
                "When the mixture starts (new campaign or first load of an existing save), a realm holding land of its own culture counts this many days of tenure already (840 days = 10 years). Land held by a realm of another culture starts from day 0, like a fresh conquest.");
            Bool(a, K.CultureLoyalty, true, "Fading conquest penalty",
                "The culture loyalty penalty follows the realm's share of the settlement and fades day by day.");
            Float(a, K.CultureLoyaltyPenaltyMult, 1.0, 0, 5, "Conquest penalty multiplier",
                "Multiplies the game's owner-culture loyalty penalty before it is scaled by the part of the settlement not yet of the realm's culture.");
            Bool(a, K.CultureNotables, true, "Notables come over", "Notables adopt the new culture one by one, least powerful first.");
            Float(a, K.CultureNotablesThreshold, 0.75, 0.55, 0.99, "Notable conversion threshold",
                "A notable adopts a culture once that culture is short of its fair number of notables (its share times the number of notables) by at least this much. Above 0.5 it gives hysteresis, so notables don't flip back and forth.");
            Bool(a, K.CultureNotablesRecruits, true, "Recruits change with their notable",
                "When a notable adopts a new culture, the recruits he already offers become the matching troops of the new culture.");
            Bool(a, K.CulturePopulation, true, "The people change",
                "Militia, shopkeepers, tavern crowds and villagers follow the settlement's current culture.");
            Bool(a, K.CultureStones, true, "The stones stay",
                "Menu backgrounds, meeting and conversation scenes and the settlement's weather keep the builders' culture when the people change.");
            Bool(a, K.CultureNameplate, false, "Culture on the nameplate",
                "Settlement names on the campaign map also show the culture mixture and how much it moved today. Off by default: the Governance window's Culture section and the Manage town screen show it instead.");
            Float(a, K.CultureNameplateMixedBelow, 0.995, 0.5, 1, "Show the mixture below this leading share",
                "The nameplate lists the mixture when the leading culture holds less than this share of the settlement.");
            Float(a, K.CultureNameplateMovedFromPercent, 0.05, 0, 10, "Show the day's movement from (%)",
                "The nameplate shows how much the mixture moved today when it moved at least this many percent.");
            Int(a, K.CultureNameplateMaxCultures, 3, 1, 6, "Cultures listed on the nameplate",
                "At most this many cultures are listed on a nameplate, largest first.");
        }
    }
}
