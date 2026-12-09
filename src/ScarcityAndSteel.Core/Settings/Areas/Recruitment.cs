namespace ScarcityAndSteel.Core.Settings
{
    // Owner: recruitment & economy work package. Spec section 1.
    public static partial class K
    {
        public const string RecruitSlowRefill = "recruit.slow_refill.enabled";
        // Renamed from days_per_recruit (63) when the default became one in-game year (84), for the same reason as the
        // mercenary keys below.
        public const string RecruitDaysPerSlot = "recruit.slow_refill.days_per_slot";
        public const string RecruitSlots = "recruit.slots.enabled";
        public const string RecruitSlotsMult = "recruit.slots.mult";
        public const string RecruitNoSpawn = "recruit.no_spawn.enabled";
        public const string RecruitMercenaries = "recruit.mercenaries.enabled";
        // Renamed from chance_mult / count_mult when their defaults went back to vanilla (1.0): saves and settings.ini
        // store every key, so a changed default under the old name would never reach an existing campaign or ini file.
        public const string RecruitMercenaryAppearChance = "recruit.mercenaries.appear_chance";
        public const string RecruitMercenarySizeMult = "recruit.mercenaries.size_mult";
        public const string RecruitMercenaryPriceMult = "recruit.mercenaries.price_mult";
        public const string RecruitRights = "recruit.rights.enabled";
        public const string RecruitRightsPlayerMinTier = "recruit.rights.player_min_tier";
        public const string RecruitRightsFreeRelation = "recruit.rights.free_relation";
        public const string RecruitRightsPaidRelation = "recruit.rights.paid_relation";
        public const string RecruitRightsFeePercent = "recruit.rights.fee_percent";
        public const string RecruitRightsPartnerPolicy = "recruit.rights.partner_policy";
        public const string RecruitRightsPartnerRequests = "recruit.rights.partner_requests";
        public const string RecruitRightsAiRespects = "recruit.rights.ai_respects";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterRecruitment()
        {
            const string a = AreaNames.Recruitment;
            Bool(a, K.RecruitSlowRefill, true, "Slow recruit replenishment",
                "Town and village recruits refill over months instead of days.");
            Float(a, K.RecruitDaysPerSlot, 84, 1, 400, "Days to refill one recruit slot",
                "Average in-game days for one empty recruit slot of a notable to refill (84 = one in-game year).");
            Bool(a, K.RecruitSlots, true, "More recruits per notable",
                "Each notable in towns and villages offers several times vanilla's 6 recruit slots (the next setting); the recruitment screen shows them in a grid.");
            Int(a, K.RecruitSlotsMult, 5, 1, 10, "Recruit slots per vanilla slot",
                "Each of a notable's 6 vanilla recruit slots becomes this many (5 = 30 slots). Every slot refills on its own; relation and perks open them in groups, as vanilla opens single slots; AI parties take up to this many recruits per notable when they recruit.");
            Bool(a, K.RecruitNoSpawn, true, "AI can't spawn troops",
                "After the starting armies, lords, clans, kingdoms and their garrisons only gain troops by recruiting volunteers, hiring mercenaries, taking garrison troops or recruiting prisoners. Bandits, caravans, villagers and militia spawn as usual.");
            Bool(a, K.RecruitMercenaries, true, "Tavern mercenary changes",
                "Tavern mercenaries follow the three settings below: how often a fresh group appears, its size and its hiring price.");
            Float(a, K.RecruitMercenaryAppearChance, 1, 0, 1, "Mercenary appearance chance",
                "Chance that a fresh tavern mercenary group appears when the game rolls a new one (1 = vanilla: always). Towns without one roll again the next day.");
            Float(a, K.RecruitMercenarySizeMult, 1, 0, 3, "Mercenary group size multiplier",
                "Multiplies the size of new tavern mercenary groups and their daily growth (1 = vanilla).");
            Float(a, K.RecruitMercenaryPriceMult, 3, 0.1, 10, "Mercenary hiring price multiplier",
                "Multiplies the price of hiring tavern mercenaries (regular mercenaries and caravan guards), for players and AI parties alike (1 = vanilla).");
            Bool(a, K.RecruitRights, true, "Recruiting rights",
                "Recruiting in a town or village needs the rights granted by the settlement's own lord.");
            Int(a, K.RecruitRightsPlayerMinTier, 2, 0, 6, "Clan tier before players can recruit",
                "Players can't recruit from towns or villages at all below this clan tier.");
            Int(a, K.RecruitRightsFreeRelation, 10, -100, 100, "Relation for free rights",
                "A lord grants free recruiting rights to anyone with at least this relation.");
            Int(a, K.RecruitRightsPaidRelation, -10, -100, 100, "Lowest relation for paid rights",
                "Between this relation and the free-rights relation, rights are granted for a fee paid to the lord.");
            Float(a, K.RecruitRightsFeePercent, 100, 0, 1000, "Rights fee (% of recruit price)",
                "Fee paid to the settlement's lord per recruit when rights are bought, as a percentage of the recruit's price.");
            Choice(a, K.RecruitRightsPartnerPolicy, 0, new[] { "Relation based", "Always grant", "Never grant" },
                "Rights at the other player's fiefs",
                "How a human player's fiefs treat the other human player until that player answers in-game (see the next setting), or always when in-game answers are off.");
            Bool(a, K.RecruitRightsPartnerRequests, true, "Ask the other player for rights",
                "Co-op: ask the other human player for recruiting rights at their town or village from its menu. They grant (here or at all their fiefs) or refuse in a pop-up, a fief menu or by typing !grant / !refuse in a direct chat; their answer replaces the setting above for you, and nobody waits: until they answer the setting above applies.");
            Bool(a, K.RecruitRightsAiRespects, true, "AI respects recruiting rights",
                "AI lords only recruit where they hold rights and don't travel to settlements where they have none.");
        }
    }
}
