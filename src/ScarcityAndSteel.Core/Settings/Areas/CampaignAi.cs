namespace ScarcityAndSteel.Core.Settings
{
    // Owner: campaign AI work package. Spec section 2 (strategy).
    // Distances are in days of travel for an average lord party, so they stay meaningful on any map scale.
    public static partial class K
    {
        public const string AiCohesion = "ai.cohesion.enabled";
        public const string AiCohesionRadiusDays = "ai.cohesion.radius_days";
        public const string AiCohesionSafeDepthDays = "ai.cohesion.safe_depth_days";
        public const string AiCohesionDangerRatio = "ai.cohesion.danger_ratio";
        public const string AiCohesionAlonePenalty = "ai.cohesion.alone_penalty";
        public const string AiCohesionTogetherBonus = "ai.cohesion.together_bonus";
        public const string AiCohesionRegroupWeight = "ai.cohesion.regroup_weight";
        public const string AiCohesionRegroupMaxDays = "ai.cohesion.regroup_max_days";

        public const string AiFrontline = "ai.frontline.enabled";
        public const string AiFrontlineDefendVillageMult = "ai.frontline.defend_village_mult";
        public const string AiFrontlineBorderPatrolMult = "ai.frontline.border_patrol_mult";
        public const string AiFrontlineBorderDepthDays = "ai.frontline.border_depth_days";

        public const string AiSmallParty = "ai.small_party.enabled";
        public const string AiSmallPartyThreshold = "ai.small_party.threshold";
        public const string AiSmallPartySupportRadiusDays = "ai.small_party.support_radius_days";
        public const string AiSmallPartyEnemyLandPenalty = "ai.small_party.enemy_land_penalty";
        public const string AiSmallPartyFollowWeight = "ai.small_party.follow_weight";
        public const string AiSmallPartyFollowMaxDays = "ai.small_party.follow_max_days";

        // War goals (claims) steer targets; the claims themselves come from the war and diplomacy area (war.*).
        public const string AiGoals = "ai.goals.enabled";
        public const string AiGoalsClaimSiegeMult = "ai.goals.claim_siege_mult";
        public const string AiGoalsClaimRaidMult = "ai.goals.claim_raid_mult";
        public const string AiGoalsDefendClaimedMult = "ai.goals.defend_claimed_mult";
        public const string AiGoalsOverextensionDays = "ai.goals.overextension_days";
        public const string AiGoalsOverextensionMult = "ai.goals.overextension_mult";

        // Looters keep away from towns and villages.
        public const string AiLooters = "ai.looters.enabled";
        public const string AiLootersTownRadius = "ai.looters.town_radius";
        public const string AiLootersVillageRadius = "ai.looters.village_radius";
        public const string AiLootersLargeParty = "ai.looters.large_party";

        // Parties that run from a player's army don't stop on the way.
        public const string AiFleeing = "ai.fleeing.enabled";

        // 1.13.0: lords look after themselves (CA21-CA24).
        public const string AiCaution = "ai.caution.enabled";
        public const string AiCautionWarningHours = "ai.caution.warning_hours";
        public const string AiCautionDangerRatio = "ai.caution.danger_ratio";
        public const string AiCautionRallyHours = "ai.caution.rally_hours";
        public const string AiCautionReliefRatio = "ai.caution.relief_ratio";
        public const string AiHelp = "ai.help.enabled";
        public const string AiHelpRatioFew = "ai.help.ratio_few";
        public const string AiHelpRatioMany = "ai.help.ratio_many";
        public const string AiHelpManyParties = "ai.help.many_parties";

        // 1.13.0: garrisons go to the front, lords into few large armies (CA25, CA26).
        public const string AiMuster = "ai.muster.enabled";
        public const string AiMusterKeepTown = "ai.muster.keep_town";
        public const string AiMusterKeepCastle = "ai.muster.keep_castle";
        public const string AiMusterDeepDays = "ai.muster.deep_days";
        public const string AiMusterMaxDays = "ai.muster.max_days";
        public const string AiMusterFillPercent = "ai.muster.fill_percent";
        public const string AiMusterPriority = "ai.muster.priority";
        public const string AiArmies = "ai.armies.enabled";
        public const string AiArmiesMost = "ai.armies.most";
        public const string AiArmiesFrontShare = "ai.armies.second_front_share";
        public const string AiArmiesLordsPercent = "ai.armies.lords_percent";
        public const string AiArmiesJoinDays = "ai.armies.join_days";

        // 1.13.0: daily XP for AI lords' troops (CA20).
        public const string AiTroopXp = "ai.troop_xp.enabled";
        public const string AiTroopXpBase = "ai.troop_xp.base";
        public const string AiTroopXpKeptPerTier = "ai.troop_xp.kept_per_tier";
        public const string AiTroopXpDifficulty = "ai.troop_xp.difficulty";
        public const string AiTroopXpEasy = "ai.troop_xp.easy_mult";
        public const string AiTroopXpNormal = "ai.troop_xp.normal_mult";
        public const string AiTroopXpHard = "ai.troop_xp.hard_mult";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCampaignAi()
        {
            const string a = AreaNames.CampaignAi;

            Bool(a, K.AiCohesion, true, "Vassals stay together in war",
                "In wartime, lords keep near each other and split up only deep in safe, friendly territory to resupply and recruit.");
            Float(a, K.AiCohesionRadiusDays, 0.5, 0.05, 5, "Company radius (days)",
                "Friendly lords or armies within this many days of travel of a place (or heading there) count as company.");
            Float(a, K.AiCohesionSafeDepthDays, 1.0, 0.1, 5, "Safe depth (days)",
                "A place is safe when it is not enemy land and no enemy lord or army is within this many days of travel. Lords split up freely only in safe places.");
            Float(a, K.AiCohesionDangerRatio, 1.0, 0.25, 4, "Outnumbered ratio",
                "A lord counts as outnumbered at a place when nearby enemy troops exceed this multiple of his own troops plus friendly troops there.");
            Float(a, K.AiCohesionAlonePenalty, 0.5, 0, 1, "Alone or outnumbered penalty",
                "Score multiplier for going somewhere contested while outnumbered, or into enemy land without company. Lower = more careful; 0 = never.");
            Float(a, K.AiCohesionTogetherBonus, 1.25, 1, 3, "Company bonus",
                "Score multiplier for going somewhere contested where friendly lords are (or are heading).");
            Float(a, K.AiCohesionRegroupWeight, 0.9, 0, 3, "Regroup priority",
                "When a lord is outnumbered, or alone in enemy land, he may ride to join a nearby friendly lord or army (larger and closer groups preferred). Score relative to his best field action; 0 = never.");
            Float(a, K.AiCohesionRegroupMaxDays, 2.0, 0.1, 10, "Regroup range (days)",
                "Furthest friendly group (in days of travel) a lord will ride to when regrouping.");

            Bool(a, K.AiFrontline, true, "Lords defend villages",
                "Lords prioritise defending villages from raids, roughly forming a front line, unless gathering into an army.");
            Float(a, K.AiFrontlineDefendVillageMult, 1.5, 0.1, 5, "Village defence priority",
                "Score multiplier for riding to the aid of a raided village. Never outweighs gathering an army.");
            Float(a, K.AiFrontlineBorderPatrolMult, 1.3, 0.1, 5, "Border patrol priority",
                "Score multiplier for patrolling around own settlements near the enemy border (the front line). Never outweighs gathering an army.");
            Float(a, K.AiFrontlineBorderDepthDays, 0.75, 0.1, 5, "Front line depth (days)",
                "Own settlements within this many days of travel of an enemy settlement count as the front line.");

            Bool(a, K.AiSmallParty, true, "Small parties avoid enemy land",
                "AI commanders with small parties avoid entering enemy territory alone and prefer to follow an army.");
            Int(a, K.AiSmallPartyThreshold, 50, 0, 1000, "Small party size",
                "Parties with fewer healthy troops than this count as small. 0 = no party is small.");
            Float(a, K.AiSmallPartySupportRadiusDays, 0.5, 0.05, 5, "Escort radius (days)",
                "A small party is not alone in enemy land when a friendly army or non-small party is (or is heading) within this many days of travel of the place.");
            Float(a, K.AiSmallPartyEnemyLandPenalty, 0.2, 0, 1, "Enemy land penalty",
                "Score multiplier for a small party going into enemy land alone. 0 = never.");
            Float(a, K.AiSmallPartyFollowWeight, 1.2, 0, 3, "Follow army priority",
                "Score for a small party following a nearby friendly army without joining it, relative to its best field action; 0 = never.");
            Float(a, K.AiSmallPartyFollowMaxDays, 1.5, 0.1, 10, "Follow range (days)",
                "Furthest friendly army (in days of travel) a small party will ride to follow.");

            Bool(a, K.AiGoals, true, "Lords pursue war goals",
                "In wartime, lords and armies prefer besieging and raiding the towns their realm claims (and those towns' villages), defend their own towns the enemy claims, and hold back from targets deep in enemy land that nobody claims. Army leaders follow it too.");
            Float(a, K.AiGoalsClaimSiegeMult, 1.5, 0.1, 5, "Claimed town siege priority",
                "Score multiplier for besieging a town the realm claims (also for gathering an army to do so). Never lifts army gathering above its best option.");
            Float(a, K.AiGoalsClaimRaidMult, 1.3, 0.1, 5, "Claimed land raid priority",
                "Score multiplier for raiding a village of a town the realm claims.");
            Float(a, K.AiGoalsDefendClaimedMult, 1.4, 0.1, 5, "Defend claimed towns priority",
                "Score multiplier for defending or patrolling around own towns (and their villages) that an enemy at war claims.");
            Float(a, K.AiGoalsOverextensionDays, 1.0, 0.1, 10, "Overextension depth (days)",
                "Enemy settlements further than this many days of travel from any of the realm's own settlements count as deep.");
            Float(a, K.AiGoalsOverextensionMult, 0.6, 0, 1, "Deep target penalty",
                "Score multiplier for besieging or raiding a deep enemy target the realm does not claim. Lower = less overextension; 1 = off.");
            Bool(a, K.AiFleeing, true, "Lords keep running from players",
                "A lord who runs from a player's army keeps running while it comes after him: he looks a few hours ahead on the " +
                "map's roads and takes the way that leaves the army furthest behind, or the one to a castle or town he reaches " +
                "first. In the base game he stopped or turned back again and again: he forgot the army as soon as he was a little " +
                "ahead, walked towards it on his own errand even while he ran for a castle, or waited two hours where his way was " +
                "blocked. Caravans and villagers do the same. Bandits still think less often and stay easy to catch, and how " +
                "lords run from each other is unchanged.");

            Bool(a, K.AiCaution, true, "Lords look after themselves",
                "In wartime AI lords keep out of the reach of enemies who would beat them. Raiders and besiegers leave before a stronger force arrives, lords coming to relieve a place gather in one of their castles or towns out of the enemy's reach and set out together once they are strong enough, and a lord runs from a faster and stronger enemy early enough to get away. Friends nearby count. In a friendly town or castle they feel safe.");
            Float(a, K.AiCautionWarningHours, 5, 1, 24, "Warning time (hours)",
                "Raiders, besiegers and lords in the field react when a stronger enemy who comes at them is this many hours of his own travel away. One who only passes counts within 40% of it.");
            Float(a, K.AiCautionDangerRatio, 1.15, 0.5, 4, "Danger ratio",
                "An enemy counts as stronger when the enemies near have more than this multiple of the strength of the lord and his friends near. Lower = more careful.");
            Float(a, K.AiCautionRallyHours, 4, 0.5, 24, "Rally distance (hours)",
                "Lords gather against a besieger or raider in the nearest town or castle of theirs that he needs at least this many hours to reach.");
            Float(a, K.AiCautionReliefRatio, 1.1, 0.5, 4, "Relief ratio",
                "Gathered lords set out once they have at least this multiple of the enemy's strength.");
            Bool(a, K.AiHelp, true, "Lords help friends who are caught",
                "AI lords near a battle of a friend join it when that makes it nearly even or better. The fewer parties their realm has, the longer the odds they accept; with many parties they leave him and come back with the others. They don't throw themselves away for a friend with a handful of men left.");
            Float(a, K.AiHelpRatioFew, 0.6, 0.1, 2, "Odds accepted by a small realm",
                "With one or two lord parties in the realm, a lord joins when his side then has at least this share of the enemy's strength.");
            Float(a, K.AiHelpRatioMany, 1.0, 0.1, 2, "Odds accepted by a large realm",
                "The same for a realm with many lord parties (next setting); in between, the odds shift evenly.");
            Int(a, K.AiHelpManyParties, 30, 3, 200, "Many lord parties",
                "A realm with at least this many lord parties counts as large.");

            Bool(a, K.AiMuster, true, "Garrisons go to the front",
                "At war, AI lords fetch the men they have room for from their realm's towns and castles that lie far behind the front with no enemy near, and leave some in weak places near it. Players' own towns and castles are never touched.");
            Int(a, K.AiMusterKeepTown, 125, 0, 2000, "Men kept in a safe town",
                "Garrison that stays in a town far from every enemy.");
            Int(a, K.AiMusterKeepCastle, 75, 0, 2000, "Men kept in a safe castle",
                "Garrison that stays in a castle far from every enemy.");
            Float(a, K.AiMusterDeepDays, 1.0, 0.1, 10, "Safe distance from the front (days)",
                "A town or castle is safe when the nearest enemy settlement is more than this many days of travel away and no serious enemy force is within a day.");
            Float(a, K.AiMusterMaxDays, 3, 0.1, 20, "Longest way to fetch men (days)",
                "Furthest town or castle (in days of travel) a lord goes to for men.");
            Int(a, K.AiMusterFillPercent, 70, 10, 100, "How full parties get (%)",
                "Lords fill up to this percentage of their party's limit from garrisons, as far as they can feed and pay the men.");
            Float(a, K.AiMusterPriority, 1.3, 0, 5, "Priority of fetching men",
                "How much a lord wants to fetch men compared with his best action in the field; more when they add much to his party. 0 = he only takes them where he happens to stop.");
            Bool(a, K.AiArmies, true, "Few large armies",
                "At war, AI realms put most of their lords into one army instead of several small ones. They raise another only for a further serious enemy on their border, and lords on their own join the army there is.");
            Int(a, K.AiArmiesMost, 3, 1, 10, "Most armies of a realm",
                "However many fronts a realm has, its lords raise no more armies than this.");
            Float(a, K.AiArmiesFrontShare, 0.5, 0.05, 1, "Serious second enemy",
                "A further enemy realm on the border makes a front of its own when it has at least this share of the strongest enemy's strength.");
            Int(a, K.AiArmiesLordsPercent, 80, 10, 100, "Lords in armies (%)",
                "At most this percentage of a realm's lord parties is in armies at once; the others guard the realm.");
            Float(a, K.AiArmiesJoinDays, 2.5, 0.1, 20, "Range of an army's call (days)",
                "Lords within this many days of travel join their realm's army.");

            Bool(a, K.AiTroopXp, true, "AI lords train their troops",
                "Every day the ordinary soldiers in an AI lord's own party earn XP on top of the game's: more under a lord with high Leadership and Tactics and of a high clan tier, less for soldiers of higher tiers. Not garrisons, and nobody of a player's clan.");
            Float(a, K.AiTroopXpBase, 20, 0, 500, "Daily XP per soldier",
                "XP a day for a soldier of tier 1 under a lord without Leadership, Tactics or clan tier, on normal difficulty. A lord with 100 in both and clan tier 3 gives 2.2 times as much. (A recruit needs 300 XP for tier 2; the game itself gives 10 to 20 a day.)");
            Float(a, K.AiTroopXpKeptPerTier, 0.6, 0, 1, "Share left per tier",
                "Every further tier earns this share of what the tier below earns: at 0.6 tier 3 earns 36% and tier 5 13%, so armies don't end up all elite. 1 = the same for all.");
            Choice(a, K.AiTroopXpDifficulty, 0, new[] { "Like the campaign", "Easy", "Normal", "Hard" }, "Difficulty of AI training",
                "Which of the three multipliers below applies. Like the campaign: the campaign's combat AI difficulty (very easy = easy, easy = normal, realistic = hard).");
            Float(a, K.AiTroopXpEasy, 0.5, 0, 10, "AI training on easy", "Multiplier on the daily XP on easy difficulty.");
            Float(a, K.AiTroopXpNormal, 1, 0, 10, "AI training on normal", "Multiplier on the daily XP on normal difficulty.");
            Float(a, K.AiTroopXpHard, 1.5, 0, 10, "AI training on hard", "Multiplier on the daily XP on hard difficulty.");

            Bool(a, K.AiLooters, true, "Looters keep away from settlements",
                "Looters stay out of the area around every town, and around every village unless their party is large (below). They patrol open country instead, do not chase anyone into those areas and spawn outside them. Castles, hideouts and other bandits are not affected.");
            Float(a, K.AiLootersTownRadius, 20, 5, 60, "Looter distance from towns",
                "Map distance looters keep from a town's gate, whatever their size. About 20 is 5 hours of looter travel (towns are about 50 apart).");
            Float(a, K.AiLootersVillageRadius, 10, 0, 40, "Looter distance from villages",
                "Map distance small looter parties keep from a village. About 10 is 2.5 hours of looter travel (villages are about 20 apart). 0 = villages are open to all looters.");
            Int(a, K.AiLootersLargeParty, 50, 0, 1000, "Large looter party",
                "Looter parties with at least this many healthy troops may go near villages (never near towns). 0 = no looter party counts as large.");
        }
    }
}
