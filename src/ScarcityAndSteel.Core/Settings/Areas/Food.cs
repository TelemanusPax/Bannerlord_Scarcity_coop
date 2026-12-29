namespace ScarcityAndSteel.Core.Settings
{
    public static partial class K
    {
        // Villages feed their town
        public const string FoodVillages = "food.villages";
        public const string FoodVillageBase = "food.village_base";
        public const string FoodVillagePer100Hearth = "food.village_per_100_hearth";
        public const string FoodVillageOtherPercent = "food.village_other_percent";
        public const string FoodVillageMinShare = "food.village_min_share";
        public const string FoodLandsMult = "food.lands_mult";
        public const string FoodMarketMult = "food.market_mult";

        // Raided villages recover
        public const string FoodRaidRecovery = "food.raid_recovery";
        public const string FoodRaidPenalty = "food.raid_penalty";
        public const string FoodRaidRecoveryDays = "food.raid_recovery_days";

        // Refugees
        public const string FoodRefugees = "food.refugees";
        public const string FoodRefugeeShare = "food.refugee_share";
        public const string FoodRefugeePeoplePerHearth = "food.refugee_people_per_hearth";
        public const string FoodRefugeeFoodPer100 = "food.refugee_food_per_100";
        public const string FoodRefugeeSettleRate = "food.refugee_settle_rate";
        public const string FoodRefugeeHomeShare = "food.refugee_home_share";
        public const string FoodRefugeeCapPer100 = "food.refugee_cap_per_100_prosperity";

        // Hoarding and requisition
        public const string FoodHoarding = "food.hoarding";
        public const string FoodHoardStartApproval = "food.hoard_start_approval";
        public const string FoodHoardMaxRate = "food.hoard_max_rate";
        public const string FoodHoardReturnApproval = "food.hoard_return_approval";
        public const string FoodHoardReturnRate = "food.hoard_return_rate";
        public const string FoodRequisition = "food.requisition";
        public const string FoodRequisitionShare = "food.requisition_share";
        public const string FoodRequisitionCost = "food.requisition_cost";
        public const string FoodRequisitionCooldown = "food.requisition_cooldown_days";

        // Livestock, slaughter and meat
        public const string FoodLivestock = "food.livestock";
        public const string FoodLivestockCapPer100 = "food.livestock_cap_per_100_prosperity";
        public const string FoodLivestockFillPer100Hearth = "food.livestock_fill_per_100_hearth";
        public const string FoodLivestockMinorPercent = "food.livestock_minor_percent";
        public const string FoodLivestockStartShare = "food.livestock_start_share";
        public const string FoodLivestockFodder = "food.livestock_fodder";
        public const string FoodLivestockStarveLoss = "food.livestock_starve_loss";
        public const string FoodSlaughter = "food.slaughter";
        public const string FoodMeatPerHead = "food.meat_per_head";
        public const string FoodMeatSpoilRate = "food.meat_spoil_rate";
        public const string FoodShortageDays = "food.shortage_days";

        // AI owners
        public const string FoodAiDecisions = "food.ai_decisions";
        public const string FoodAiSlaughterDays = "food.ai_slaughter_days";
        public const string FoodAiSlaughterShare = "food.ai_slaughter_share";
        public const string FoodAiRequisitionMinHoard = "food.ai_requisition_min_hoard";
        public const string FoodAiRequisitionMinApproval = "food.ai_requisition_min_approval";

        // Donations and the market feeding the players' fiefs
        public const string FoodDonation = "food.donation";
        public const string FoodPerItem = "food.food_per_item";
        public const string FoodMarketFeed = "food.market_feed";
        public const string FoodMarketFeedBelowDays = "food.market_feed_below_days";
        public const string FoodMarketFeedKeepDays = "food.market_feed_keep_days";
        public const string FoodMarketFeedPrice = "food.market_feed_price";
        public const string FoodMarketFeedCastles = "food.market_feed_castles";
        public const string FoodReliefCalmDays = "food.relief_calm_days";

        // Governance window and co-op
        public const string FoodPanel = "food.panel";
        public const string FoodClientRefreshDays = "food.client_refresh_days";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterFood()
        {
            const string a = AreaNames.Food;

            Bool(a, K.FoodVillages, true, "Villages feed their town",
                "Bound villages grow most of a town's or castle's food: each working village sends food by its hearths, " +
                "while the lands around the walls and the market count for less. Raided villages send nothing.");
            Float(a, K.FoodVillageBase, 10, 0, 100, "Food per village",
                "Food a day every working (not raided, not looted) bound village sends, before hearths.");
            Float(a, K.FoodVillagePer100Hearth, 7, 0, 100, "Food per 100 hearths",
                "Extra food a day a working village sends for every 100 hearths (a 300-hearth farming village sends 10 + 21).");
            Float(a, K.FoodVillageOtherPercent, 60, 0, 100, "Non-farming villages (%)",
                "Share of that food a village sends when its main product isn't food or livestock (mines, lumber, flax, " +
                "silk, furs, horses).");
            Float(a, K.FoodVillageMinShare, 60, 0, 100, "Villages' share of peacetime food (%)",
                "Market food is cut so the bound villages' food (all working, unraided) is at least this share of " +
                "the town's peacetime food production. 0 = no limit.");
            Float(a, K.FoodLandsMult, 0.5, 0, 2, "Lands around the settlement",
                "Multiplier on the game's 'lands around settlement' food (15 for a town, 10 for a castle).");
            Float(a, K.FoodMarketMult, 0.5, 0, 2, "Market food",
                "Multiplier on the food the town gets from food goods sold in its market.");

            Bool(a, K.FoodRaidRecovery, true, "Raided fields recover slowly",
                "A looted village's food (and the livestock it sends) is cut after the raid and recovers day by day.");
            Float(a, K.FoodRaidPenalty, 80, 0, 100, "Food lost after a raid (%)",
                "Cut to a looted village's food right after the raid; it shrinks to nothing over the recovery time.");
            Int(a, K.FoodRaidRecoveryDays, 42, 1, 336, "Recovery time (days)",
                "Days, counted from the raid, until a looted village's fields produce fully again (42 days = half a year).");

            Bool(a, K.FoodRefugees, true, "Refugees",
                "Part of the people a village loses when it is looted flee to the nearest town of its realm (else the " +
                "nearest town not at war with it). They eat the town's food and slowly settle: some go home, the rest " +
                "join the town.");
            Float(a, K.FoodRefugeeShare, 30, 0, 100, "Survivors who flee (%)",
                "Share of the hearths a looting costs the village whose people flee to a town.");
            Float(a, K.FoodRefugeePeoplePerHearth, 5, 1, 20, "People per hearth",
                "How many people one hearth (household) stands for when counting refugees.");
            Float(a, K.FoodRefugeeFoodPer100, 2.5, 0, 50, "Food per 100 refugees",
                "Food 100 refugees eat a day (100 townspeople, as 100 prosperity, eat 2.5).");
            Float(a, K.FoodRefugeeSettleRate, 2, 0, 100, "Refugees settling a day (%)",
                "Share of a town's refugees who settle each day.");
            Float(a, K.FoodRefugeeHomeShare, 50, 0, 100, "Settlers who go home (%)",
                "Of the refugees settling, this share goes back to its village (adding hearths); the rest joins the " +
                "town (adding prosperity, as much as they ate as refugees).");
            Float(a, K.FoodRefugeeCapPer100, 25, 0, 1000, "Refugees per 100 prosperity",
                "Most refugees a town takes in, per 100 prosperity. The rest are turned away and scatter.");

            Bool(a, K.FoodHoarding, true, "Hoarding",
                "In towns with low approval the townsfolk hide food: part of the stocks goes into a hidden hoard each " +
                "day. With high approval the hoard trickles back.");
            Float(a, K.FoodHoardStartApproval, 40, 0, 100, "Hoarding below approval",
                "Hoarding starts when the town's approval is below this.");
            Float(a, K.FoodHoardMaxRate, 3, 0, 100, "Hoarding at approval 0 (% a day)",
                "Share of the food stocks hoarded each day at approval 0; it falls linearly to nothing at the threshold.");
            Float(a, K.FoodHoardReturnApproval, 60, 0, 100, "Hoard returns from approval",
                "From this approval the hoard comes back into the stocks.");
            Float(a, K.FoodHoardReturnRate, 5, 0, 100, "Hoard returning (% a day)",
                "Share of the hoard that comes back each day once approval is high enough.");
            Bool(a, K.FoodRequisition, true, "Requisition decree",
                "The town's owner can seize hoarded food at once, at a cost in approval.");
            Float(a, K.FoodRequisitionShare, 80, 0, 100, "Hoard seized (%)",
                "Share of the hoard a requisition brings back into the stocks (only as much as fits in the stores).");
            Float(a, K.FoodRequisitionCost, 10, 0, 100, "Approval cost",
                "Approval the town loses when food is requisitioned.");
            Int(a, K.FoodRequisitionCooldown, 30, 0, 336, "Days between requisitions",
                "A town can be requisitioned again only after this many days.");

            Bool(a, K.FoodLivestock, true, "Livestock",
                "Towns and castles keep a herd: bound villages that raise animals add to it each day, up to a size set " +
                "by prosperity. It doesn't spoil but eats fodder from the food stocks; with no food left it shrinks.");
            Float(a, K.FoodLivestockCapPer100, 2, 0, 100, "Herd size per 100 prosperity",
                "Most animals a town or castle keeps, per 100 prosperity.");
            Float(a, K.FoodLivestockFillPer100Hearth, 0.5, 0, 20, "Animals a day per 100 hearths",
                "Animals a working herding village (cattle, sheep or swine farm) sends a day for every 100 hearths.");
            Float(a, K.FoodLivestockMinorPercent, 25, 0, 100, "Villages with a few animals (%)",
                "Share of that for villages that raise some animals besides their main product (wheat farms).");
            Float(a, K.FoodLivestockStartShare, 50, 0, 100, "Starting herd (% of the most)",
                "Herd a town or castle has when this mod first sees it.");
            Float(a, K.FoodLivestockFodder, 0.03, 0, 5, "Fodder per animal",
                "Food each animal eats a day from the food stocks.");
            Float(a, K.FoodLivestockStarveLoss, 10, 0, 100, "Herd lost without fodder (% a day)",
                "When the stocks can't pay the day's fodder the herd shrinks by this share instead.");
            Bool(a, K.FoodSlaughter, true, "Slaughter livestock",
                "During a siege or a food shortage the owner or governor can slaughter part of the herd for meat, " +
                "added to the food stocks at once. Meat spoils fast; it is eaten first.");
            Float(a, K.FoodMeatPerHead, 5, 0, 100, "Meat per animal",
                "Food one slaughtered animal adds to the stocks.");
            Float(a, K.FoodMeatSpoilRate, 10, 0, 100, "Meat spoiling (% a day)",
                "Share of the meat in the stocks that spoils each day (the town eats meat first).");
            Float(a, K.FoodShortageDays, 10, 0, 336, "Food shortage below (days)",
                "Stocks lasting fewer days than this count as a food shortage (slaughter allowed outside a siege).");

            Bool(a, K.FoodAiDecisions, true, "AI owners requisition and slaughter",
                "Lords who aren't players requisition hoards and slaughter livestock when their town is besieged or " +
                "short of food.");
            Float(a, K.FoodAiSlaughterDays, 5, 0, 100, "AI slaughters below (days of food)",
                "A besieged AI town or castle slaughters livestock when its stocks last fewer days than this.");
            Float(a, K.FoodAiSlaughterShare, 25, 1, 100, "AI slaughter a day (% of herd)",
                "Share of the herd an AI owner slaughters each day while that holds.");
            Float(a, K.FoodAiRequisitionMinHoard, 50, 0, 10000, "AI requisitions from hoard",
                "An AI owner requisitions (when besieged or short of food) only hoards at least this large.");
            Float(a, K.FoodAiRequisitionMinApproval, 20, 0, 100, "AI keeps approval above",
                "An AI owner doesn't requisition when it would bring approval below this.");

            Bool(a, K.FoodDonation, true, "Donate food from the party",
                "The town and castle menus of every fief a player owns get 'Donate food': food from your party's baggage " +
                "goes straight into the stores, as much as fits. Any player may give to either player's fiefs.");
            Float(a, K.FoodPerItem, 1, 0.1, 10, "Food per item",
                "Food one item of food (a sack of grain, a load of fish) adds to the stores, donated or taken from the market. " +
                "1 = as in a party: one item feeds 20 men for a day.");
            Bool(a, K.FoodMarketFeed, true, "Your fiefs eat from the market",
                "When a player's town runs short of food it takes grain and fish, and nothing else, from its own market each " +
                "day to feed the town and the garrison. Works during a siege too.");
            Float(a, K.FoodMarketFeedBelowDays, 10, 0, 100, "Market feeds below (days of food)",
                "The market is used once the stores last fewer days than this (0 = only when they are empty).");
            Float(a, K.FoodMarketFeedKeepDays, 20, 1, 100, "Market fills up to (days of food)",
                "It then brings in enough grain and fish to last this many days, if the market has them and they fit.");
            Float(a, K.FoodMarketFeedPrice, 0, 0, 200, "Price paid to the market (%)",
                "Share of the goods' usual price the fief's owner pays the town for them. 0 = the town feeds itself for free; " +
                "an owner who can't pay gets only what their gold buys.");
            Bool(a, K.FoodMarketFeedCastles, true, "Castles eat from the clan's nearest town",
                "Castles have no market: a player's castle that runs short takes grain and fish from the nearest town of the " +
                "same clan, but only what that town doesn't need itself, and not while either is besieged.");
            Float(a, K.FoodReliefCalmDays, 3, 0, 30, "A fed town waits again before it rebels (days of food)",
                "When a player's town whose stores had run out gets at least this many days of food, given by a party or taken from " +
                "the market, its days towards a rebellion start over from 0. 0 = food doesn't change that count.");

            Bool(a, K.FoodPanel, true, "Food in the Governance window",
                "Shows the 'Food & stockpiles' section (stocks, villages, refugees, hoard, livestock, decrees).");
            Int(a, K.FoodClientRefreshDays, 1, 0, 84, "Co-op: refresh own fiefs (days)",
                "In a co-op player's game, how often the numbers only the host keeps (refugees, hoard, herd, meat) are " +
                "fetched for the player's own towns and castles. 0 = only when the Governance window opens.");
        }
    }
}
