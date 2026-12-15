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
