namespace ScarcityAndSteel.Core.Settings
{
    // Owner: government and approval work package (docs/features/governance.md).
    public static partial class K
    {
        public const string GovApproval = "gov.approval.enabled";
        public const string GovApprovalRateUp = "gov.approval.rate_up";
        public const string GovApprovalRateDown = "gov.approval.rate_down";
        public const string GovApprovalMaxDailyMove = "gov.approval.max_daily_move";
        public const string GovApprovalLivingPoor = "gov.approval.living_poor";
        public const string GovApprovalLivingRich = "gov.approval.living_rich";
        public const string GovApprovalTownPoor = "gov.approval.town_poor_prosperity";
        public const string GovApprovalTownRich = "gov.approval.town_rich_prosperity";
        public const string GovApprovalCastlePoor = "gov.approval.castle_poor_prosperity";
        public const string GovApprovalCastleRich = "gov.approval.castle_rich_prosperity";
        public const string GovApprovalLowFoodDays = "gov.approval.low_food_days";
        public const string GovApprovalLowFoodShare = "gov.approval.low_food_share";
        public const string GovApprovalStarvingShare = "gov.approval.starving_share";
        public const string GovApprovalSecurityPivot = "gov.approval.security_pivot";
        public const string GovApprovalSecurityLow = "gov.approval.security_low";
        public const string GovApprovalSecurityHigh = "gov.approval.security_high";
        public const string GovApprovalPolicyStrength = "gov.approval.policy_strength";
        public const string GovApprovalOtherStrength = "gov.approval.other_strength";
        public const string GovApprovalPovertyHardship = "gov.approval.poverty_hardship";
        public const string GovApprovalForeignRule = "gov.approval.foreign_rule";
        public const string GovApprovalContentFrom = "gov.approval.content_from";

        public const string GovRebellion = "gov.rebellion.enabled";
        public const string GovRebellionUnrestLine = "gov.rebellion.unrest_line";
        public const string GovRebellionLine = "gov.rebellion.rebellion_line";
        public const string GovRebellionDays = "gov.rebellion.days";
        public const string GovRebellionHighUnrestLine = "gov.rebellion.high_unrest_line";
        public const string GovRebellionHighLine = "gov.rebellion.high_rebellion_line";
        public const string GovRebellionWarnings = "gov.rebellion.warnings";

        public const string GovTax = "gov.tax.enabled";
        public const string GovTaxDefaultRate = "gov.tax.default_rate";
        public const string GovTaxMaxRate = "gov.tax.max_rate";
        public const string GovTaxStep = "gov.tax.step";
        public const string GovTaxHighWeight = "gov.tax.high_weight";
        public const string GovTaxMinHardship = "gov.tax.min_hardship";
        public const string GovTaxLowWeight = "gov.tax.low_weight";
        public const string GovTaxLowBaseShare = "gov.tax.low_base_share";
        public const string GovTaxHearthHigh = "gov.tax.village_hearth_high";
        public const string GovTaxHearthLow = "gov.tax.village_hearth_low";
        public const string GovTaxAi = "gov.tax.ai.enabled";
        public const string GovTaxAiLowApproval = "gov.tax.ai.low_approval";
        public const string GovTaxAiHighApproval = "gov.tax.ai.high_approval";
        public const string GovTaxAiLowRate = "gov.tax.ai.low_rate";
        public const string GovTaxAiHighRate = "gov.tax.ai.high_rate";

        public const string GovNobleTax = "gov.noble_tax.enabled";
        public const string GovNobleTaxDefault = "gov.noble_tax.default_rate";
        public const string GovNobleTaxMax = "gov.noble_tax.max_rate";

        public const string GovWindow = "gov.window.enabled";
        public const string GovWindowMenuReadout = "gov.window.menu_readout";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterGovernance()
        {
            const string a = AreaNames.Governance;

            // Approval (Town.Loyalty of towns and castles)
            Bool(a, K.GovApproval, true, "Population approval",
                "A town's or castle's loyalty becomes its people's approval: each day it moves toward a target set mostly by food, then by living conditions (prosperity), security, taxes and, leniently, the realm's policies.");
            Float(a, K.GovApprovalRateUp, 0.10, 0.01, 1, "Approval rise per day (share of the gap)",
                "Each day a rising approval closes this share of the gap to its target. 0.10 is the game's own loyalty drift, so other mods' daily loyalty effects keep their size.");
            Float(a, K.GovApprovalRateDown, 0.15, 0.01, 1, "Approval fall per day (share of the gap)",
                "Each day a falling approval closes this share of the gap to its target: people anger faster than they forgive.");
            Float(a, K.GovApprovalMaxDailyMove, 5, 0.5, 50, "Most approval moves in a day",
                "The daily move toward the target never exceeds this many points.");
            Float(a, K.GovApprovalLivingPoor, 46, 0, 100, "Living conditions: poorest",
                "Approval target of a fed settlement at or below the poor prosperity mark, before security, taxes and policies.");
            Float(a, K.GovApprovalLivingRich, 78, 0, 100, "Living conditions: richest",
                "Approval target of a fed settlement at or above the rich prosperity mark, before security, taxes and policies.");
            Int(a, K.GovApprovalTownPoor, 1500, 0, 50000, "Poor town prosperity",
                "A town at or below this prosperity has the poorest living conditions.");
            Int(a, K.GovApprovalTownRich, 7500, 1, 50000, "Rich town prosperity",
                "A town at or above this prosperity has the richest living conditions.");
            Int(a, K.GovApprovalCastlePoor, 400, 0, 20000, "Poor castle prosperity",
                "A castle at or below this prosperity has the poorest living conditions.");
            Int(a, K.GovApprovalCastleRich, 1400, 1, 20000, "Rich castle prosperity",
                "A castle at or above this prosperity has the richest living conditions.");
            Float(a, K.GovApprovalLowFoodDays, 14, 1, 120, "Food running low below (days)",
                "When stocks fall and would run out within this many days, approval starts to suffer, more as the last day nears.");
            Float(a, K.GovApprovalLowFoodShare, 0.4, 0, 1, "Running out of food: most lost",
                "Share of the living-conditions approval lost when the food is about to run out (stocks for less than a day).");
            Float(a, K.GovApprovalStarvingShare, 0.9, 0, 1, "Starving: approval lost",
                "Share of the living-conditions approval lost while the stores are empty. 0.9 sets a starving settlement's target near 5 to 8.");
            Float(a, K.GovApprovalSecurityPivot, 50, 1, 99, "Security with no effect",
                "Security at this level neither raises nor lowers approval.");
            Float(a, K.GovApprovalSecurityLow, 10, 0, 100, "Lawlessness: approval lost",
                "Approval points lost at security 0 (in proportion between 0 and the neutral level).");
            Float(a, K.GovApprovalSecurityHigh, 4, 0, 100, "Order: approval gained",
                "Approval points gained at security 100 (in proportion above the neutral level).");
            Float(a, K.GovApprovalPolicyStrength, 0.5, 0, 2, "Realm policies' strength",
                "The realm's policies count at this share of the game's own loyalty effect (1 = as in the game, where +1 a day settles loyalty 10 points higher).");
            Float(a, K.GovApprovalOtherStrength, 0.5, 0, 2, "Buildings, issues, notables, governor",
                "The game's other daily loyalty effects (projects such as festivals, issues, notables' support, governor perks) count at this share of their own size.");
            Float(a, K.GovApprovalPovertyHardship, 0.6, 0, 1, "Hardship of the poorest",
                "How hard taxes bite in the poorest fed settlement (0 = like the richest, 1 = like a starving one). Hardship scales the tax effect.");
            Float(a, K.GovApprovalForeignRule, 10, 0, 50, "Foreign rule: approval lost",
                "Approval points lost while none of the people share the realm's culture, fading as the realm's culture spreads (Settlement culture area; its conquest penalty multiplier applies too). Without the culture mixture: lost in full while the owner clan's culture differs from the settlement's. Replaces the game's daily owner-culture penalty.");
            Int(a, K.GovApprovalContentFrom, 60, 0, 100, "Content from",
                "The meter's content zone starts at this approval.");

            // Unrest and rebellion
            Bool(a, K.GovRebellion, true, "Approval drives unrest and rebellion",
                "Unrest (the game's rebellious state: militia grows, tournaments stop) starts at the unrest line; a town can rebel only after its approval stayed at or below the rebellion line for the set number of days. Garrison and militia hold rebels down as in the game; castles never rebel.");
            Int(a, K.GovRebellionUnrestLine, 30, 0, 100, "Unrest at or below",
                "A town or castle whose approval is at or below this is in unrest (the game's rebellious state; the game compares 'at or below').");
            Int(a, K.GovRebellionLine, 15, 0, 100, "Rebellion possible at or below",
                "Rebels can rise in a town whose approval stayed at or below this for the set number of days.");
            Int(a, K.GovRebellionDays, 14, 0, 365, "Days before rebels can rise",
                "Consecutive days at or below the rebellion line before the game's own rebellion check may start one.");
            Int(a, K.GovRebellionHighUnrestLine, 45, 0, 100, "High rebellion option: unrest line",
                "With the campaign's high rebellion option, unrest starts at this approval instead (the game's own is 60 there).");
            Int(a, K.GovRebellionHighLine, 25, 0, 100, "High rebellion option: rebellion line",
                "With the campaign's high rebellion option, the rebellion line is this instead (the game's own is 50 there).");
            Bool(a, K.GovRebellionWarnings, true, "Warn about unrest in your fiefs",
                "A message when one of your fiefs falls into unrest or below the rebellion line, and when unrest ends.");

            // Taxes
            Bool(a, K.GovTax, true, "Fief tax rates",
                "Each town, castle and village has a tax rate its owner clan's leader sets with a slider (percent of the game's tax). Approval suffers from high rates in proportion to hardship; village rates change hearth growth.");
            Int(a, K.GovTaxDefaultRate, 100, 0, 300, "Default tax rate (%)",
                "Rate of every fief nobody has changed. 100 = the game's own tax.");
            Int(a, K.GovTaxMaxRate, 200, 100, 300, "Highest tax rate (%)",
                "The slider's top.");
            Int(a, K.GovTaxStep, 10, 1, 50, "Tax rate step (%)",
                "Tax rates move in steps of this many percent.");
            Float(a, K.GovTaxHighWeight, 30, 0, 100, "High taxes: approval lost",
                "Approval points lost at double the game's tax when hardship is full (starving); less in better-off places.");
            Float(a, K.GovTaxMinHardship, 0.15, 0, 1, "High taxes in rich fed towns",
                "Share of the high-tax penalty that still applies in a rich, fed settlement.");
            Float(a, K.GovTaxLowWeight, 10, 0, 100, "Low taxes: approval gained",
                "Approval points gained at a 0% rate when hardship is full; less in better-off places.");
            Float(a, K.GovTaxLowBaseShare, 0.3, 0, 1, "Low taxes in rich fed towns",
                "Share of the low-tax bonus a rich, fed settlement still gets.");
            Float(a, K.GovTaxHearthHigh, 0.25, 0, 1, "Village taxes above 100%: growth lost",
                "Share of a village's hearth growth lost per 100 points of tax rate above 100%.");
            Float(a, K.GovTaxHearthLow, 0.10, 0, 1, "Village taxes below 100%: growth gained",
                "Share of a village's hearth growth gained at a 0% rate (in proportion between 0% and 100%).");
            Bool(a, K.GovTaxAi, true, "AI lords adjust their tax rates",
                "Each day AI-owned fiefs move one step: down when approval is low or food short, up when approval is high and food plenty, back toward 100% otherwise. A player's fief never changes by itself.");
            Float(a, K.GovTaxAiLowApproval, 35, 0, 100, "AI lowers taxes below approval",
                "AI lords lower a fief's rate while its approval is below this (or its food is short).");
            Float(a, K.GovTaxAiHighApproval, 70, 0, 100, "AI raises taxes above approval",
                "AI lords raise a fed fief's rate while its approval is above this.");
            Int(a, K.GovTaxAiLowRate, 60, 0, 300, "AI relief rate (%)",
                "The rate AI lords lower toward.");
            Int(a, K.GovTaxAiHighRate, 130, 0, 300, "AI high rate (%)",
                "The rate AI lords raise toward.");

            // Noble tax
            Bool(a, K.GovNobleTax, true, "Noble tax",
                "Vassal clans pay the ruler's clan a share of their positive daily income (mercenaries and the ruling clan pay nothing). The ruler sets it on the realm page; AI rulers keep the default.");
            Int(a, K.GovNobleTaxDefault, 3, 0, 50, "Default noble tax (%)",
                "Share of each vassal clan's positive daily income paid to the ruler's clan, unless a player ruler changed it.");
            Int(a, K.GovNobleTaxMax, 10, 0, 50, "Highest noble tax (%)",
                "The realm slider's top.");

            // Window
            Bool(a, K.GovWindow, true, "Governance window",
                "The Governance window: \"Governance\" in town, castle and village menus and the governance hotkey (Interface). Shows approval, taxes and other areas' sections.");
            Bool(a, K.GovWindowMenuReadout, true, "Approval in settlement menus",
                "The Governance menu option shows the settlement's approval, for example \"Governance (approval 63, content)\".");
        }
    }
}
