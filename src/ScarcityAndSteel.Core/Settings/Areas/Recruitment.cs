namespace ScarcityAndSteel.Core.Settings
{
    // Owner: recruitment & economy work package. Spec section 1.
    public static partial class K
    {
        public const string RecruitSlowRefill = "recruit.slow_refill.enabled";
        // The refill window (DECISIONS RE31). Replaces recruit.slow_refill.days_per_slot (84, an average of random daily
        // rolls; before that days_per_recruit, 63): a saved days_per_slot line is ignored with a log warning.
        public const string RecruitRefillMinDays = "recruit.slow_refill.min_days";
        public const string RecruitRefillMaxDays = "recruit.slow_refill.max_days";
        // Forced recruits come back over a year (DECISIONS RE46).
        public const string RecruitForced = "recruit.forced.enabled";
        public const string RecruitForcedRefillDays = "recruit.forced.refill_days";
        // Middle-earth: a conquered fief changes culture at once (DECISIONS ME21).
        public const string RecruitConquestAtOnce = "recruit.conquest.at_once";
        public const string RecruitSlots = "recruit.slots.enabled";
        public const string RecruitSlotsMult = "recruit.slots.mult";
        public const string RecruitNoSpawn = "recruit.no_spawn.enabled";
        public const string RecruitMercenaries = "recruit.mercenaries.enabled";
        // Renamed from chance_mult / count_mult when their defaults went back to vanilla (1.0): saves and settings.ini
        // store every key, so a changed default under the old name would never reach an existing campaign or ini file.
        public const string RecruitMercenaryRarity = "recruit.mercenaries.rarity";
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
        // Middle-earth's simpler rights (DECISIONS ME18): the relation above which lords let those outside their realm recruit.
        public const string RecruitRightsRealmRelation = "recruit.rights.realm_relation";
        // Spec 1.7: the premium in other lords' fiefs (DECISIONS RE38, RE39).
        public const string RecruitRightsPremiumPercent = "recruit.rights.premium_percent";
        // Who else may recruit in a player's own fiefs (DECISIONS RE45).
        public const string RecruitLordAccess = "recruit.lord_access.enabled";
        // Spec 1.6: recruiting in one's own fiefs (DECISIONS RE36, RE37).
        public const string RecruitOwnFief = "recruit.own_fief.enabled";
        public const string RecruitOwnFiefPricePercent = "recruit.own_fief.price_percent";
        public const string RecruitOwnFiefFreeByPolicy = "recruit.own_fief.free_by_policy";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterRecruitment()
        {
            const string a = AreaNames.Recruitment;
            Bool(a, K.RecruitSlowRefill, true, "Slow recruit replenishment",
                "Town and village recruits refill over a year or more instead of days: every empty recruit slot refills on a random day between the two settings below.");
            Int(a, K.RecruitRefillMinDays, 84, 1, 1000, "Earliest refill (days)",
                "An empty recruit slot of a notable refills no sooner than this many in-game days after it was emptied (84 = one in-game year). The game's own refill modifiers (such as the campaign's recruitment-rate option) still lengthen or shorten the wait in proportion.");
            Int(a, K.RecruitRefillMaxDays, 126, 1, 1000, "Latest refill (days)",
                "An empty recruit slot refills no later than this many in-game days after it was emptied (126 = a year and a half). Below the earliest refill, the earliest refill is used.");
            Bool(a, K.RecruitForced, true, "Forced recruits come back over a year",
                "A village forced to give recruits (Take a hostile action, Force notables to give you volunteers) gives the game's full number again only when it hasn't given any for the days below; sooner it gives that share of them, rounded down: of 24, 2 after a week and 12 after half a year. In co-op too.");
            Int(a, K.RecruitForcedRefillDays, 84, 1, 1000, "Days until forced recruits are back",
                "How long a village needs after giving forced recruits before it can give its full number again (84 = one in-game year).");
            Bool(a, K.RecruitConquestAtOnce, true, "Conquered fiefs change culture at once",
                "Middle-earth: Tales from the Age of Men turns a conquered town or castle and its villages to the new owner's culture a day or two later (its setting Days To Convert). With this on, that happens within the hour after the fighting there ends, so orcs who take a town of Gondor recruit orcs there. This takes the place of Days To Convert; TAOM's other conditions stay (if you have it wait for stable loyalty, it still waits).");
            Bool(a, K.RecruitSlots, true, "More recruits per notable",
                "Each notable in towns and villages offers several times vanilla's 6 recruit slots (the next setting); the recruitment screen shows them in a grid.");
            Int(a, K.RecruitSlotsMult, 5, 1, 10, "Recruit slots per vanilla slot",
                "Each of a notable's 6 vanilla recruit slots becomes this many (5 = 30 slots). Every slot refills on its own; relation and perks open them in groups, as vanilla opens single slots; AI parties take up to this many recruits per notable when they recruit.");
            Bool(a, K.RecruitNoSpawn, true, "AI can't spawn troops",
                "After the starting armies, lords, clans, kingdoms and their garrisons only gain troops by recruiting volunteers, hiring mercenaries, taking garrison troops or recruiting prisoners. Bandits, caravans, villagers and militia spawn as usual.");
            Bool(a, K.RecruitMercenaries, true, "Tavern mercenary changes",
                "Tavern mercenaries follow the three settings below: how often a fresh group appears, its size and its hiring price.");
            Float(a, K.RecruitMercenaryRarity, 5, 1, 50, "Mercenary rarity",
                "Tavern mercenaries are this many times rarer than in vanilla, where every town's tavern always has a group: at 5 a tavern has one on about one day in five (1 = vanilla). The game rolls a fresh group in every town on even days and in towns without one on odd days; a roll now finds a group only with the chance that gives this share.");
            Float(a, K.RecruitMercenarySizeMult, 1, 0, 3, "Mercenary group size multiplier",
                "Multiplies the size of new tavern mercenary groups and their daily growth (1 = vanilla).");
            Float(a, K.RecruitMercenaryPriceMult, 3, 0.1, 10, "Mercenary hiring price multiplier",
                "Multiplies the price of hiring tavern mercenaries (regular mercenaries and caravan guards), for players and AI parties alike (1 = vanilla).");
            Bool(a, K.RecruitRights, true, "Recruiting rights",
                "Recruiting in a town or village needs the rights granted by the settlement's own lord.");
            Int(a, K.RecruitRightsPlayerMinTier, 2, 0, 6, "Clan tier before players can recruit",
                "Players can't recruit from towns or villages at all below this clan tier.");
            Int(a, K.RecruitRightsFreeRelation, 10, -100, 100, "Relation for rights without a fee",
                "A lord grants recruiting rights without a fee to anyone with at least this relation (the recruiting premium still applies).");
            Int(a, K.RecruitRightsPaidRelation, -10, -100, 100, "Lowest relation for paid rights",
                "Between this relation and the relation for rights without a fee, rights are granted for a fee paid to the lord.");
            Float(a, K.RecruitRightsFeePercent, 100, 0, 1000, "Rights fee (% of recruit price)",
                "Fee paid to the settlement's lord per recruit when rights are bought, as a percentage of the recruit's price. It comes on top of the recruiting premium.");
            Float(a, K.RecruitRightsPremiumPercent, 50, 0, 500, "Recruiting premium (% of recruit price)",
                "Recruiting in another lord's town or village costs this percentage of the price more, paid to that lord, whenever he grants the rights: by relation, for a fee (the fee comes on top) or by the other player's answer. Your own fiefs and settlements without an owner have no premium; 0 turns it off.");
            Choice(a, K.RecruitRightsPartnerPolicy, 0, new[] { "Relation based", "Always grant", "Never grant" },
                "Rights at the other player's fiefs",
                "How a human player's fiefs treat the other human player until that player answers in-game (see the next setting), or always when in-game answers are off.");
            Bool(a, K.RecruitRightsPartnerRequests, true, "Ask the other player for rights",
                "Co-op: ask the other human player for recruiting rights at their town or village from its menu. They grant (here or at all their fiefs) or refuse in a pop-up, a fief menu or by typing !grant / !refuse in a direct chat; their answer replaces the setting above for you, and nobody waits: until they answer the setting above applies.");
            Bool(a, K.RecruitRightsAiRespects, true, "AI respects recruiting rights",
                "AI lords only recruit where they hold rights (in Calradia paying the recruiting premium and any fee as players do) and don't travel to settlements where they have none.");
            Int(a, K.RecruitRightsRealmRelation, 20, -100, 100, "Relation needed outside the realm",
                "Middle-earth: a lord lets the lords of his own realm recruit in his towns, castles and villages, and others only when their relation with him or with the realm's ruler is above this; a player's clan serving as mercenaries counts as others. No fee, no premium, for players and AI lords alike. A player's own fiefs are kept to their clan until they allow others (the Clan screen's Fiefs page).");
            Bool(a, K.RecruitLordAccess, true, "Allow or deny lords in your fiefs",
                "A panel on the Clan screen's Fiefs page lets a clan's leader allow or deny everybody outside the clan recruiting in the clan's towns and villages, all at once or one by one (allowed until changed). Denied, lords of other clans get no volunteers there, and they and other clans' caravans hire nobody in the tavern; another player needs the leader's own answer (see the settings about rights). Off: the panel is hidden and nobody is denied; the choices stay in the save.");
            Bool(a, K.RecruitOwnFief, true, "Cheaper recruits in your own fiefs",
                "Recruits in your clan's own towns and villages (a village belongs to the owner of its town or castle) cost less, for players and AI lords alike (the next two settings).");
            Float(a, K.RecruitOwnFiefPricePercent, 25, 0, 100, "Own-fief recruit price (% of price)",
                "What a recruit costs in your own fief, as a percentage of the normal price (0 = free).");
            Bool(a, K.RecruitOwnFiefFreeByPolicy, true, "Free under Serfdom or Noble Retinues",
                "Recruits in your own fiefs are free while your kingdom has the Serfdom or Noble Retinues policy (the game's laws about lords raising troops from their tenants). Clans without a kingdom pay the percentage above.");
        }
    }
}
