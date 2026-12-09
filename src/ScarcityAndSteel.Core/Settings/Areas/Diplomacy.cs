namespace ScarcityAndSteel.Core.Settings
{
    // Owner: war and diplomacy work package (docs/features/diplomacy.md).
    // Exhaustion is per kingdom per war, 0 to 100. AI weights are in units of vanilla's "decision threshold" (the
    // score a kingdom needs before it proposes war or peace), so they keep their meaning for small and large realms.
    public static partial class K
    {
        public const string WarExhaustion = "war.exhaustion.enabled";
        public const string WarExhaustionTownLost = "war.exhaustion.town_lost";
        public const string WarExhaustionCastleLost = "war.exhaustion.castle_lost";
        public const string WarExhaustionVillageLooted = "war.exhaustion.village_looted";
        public const string WarExhaustionPer1000Casualties = "war.exhaustion.per_1000_casualties";
        public const string WarExhaustionPerWeek = "war.exhaustion.per_week";
        public const string WarExhaustionFortTaken = "war.exhaustion.fort_taken";
        public const string WarExhaustionRecoveryPerWeek = "war.exhaustion.recovery_per_week";

        public const string WarClaims = "war.claims.enabled";
        public const string WarClaimsPerWar = "war.claims.per_war";
        public const string WarClaimsCounter = "war.claims.counter";
        public const string WarClaimsTributeCut = "war.claims.tribute_cut";

        public const string WarReunify = "war.reunify.enabled";

        public const string WarAi = "war.ai.enabled";
        public const string WarAiPeaceAt = "war.ai.peace_at";
        public const string WarAiImperialPeaceAt = "war.ai.imperial_peace_at";
        public const string WarAiSeekPeaceWeight = "war.ai.seek_peace_weight";
        public const string WarAiFightOnWeight = "war.ai.fight_on_weight";
        public const string WarAiClaimsWeight = "war.ai.claims_weight";
        public const string WarAiImperialWarWeight = "war.ai.imperial_war_weight";
        public const string WarAiImperialRewarBelow = "war.ai.imperial_rewar_below";
        public const string WarAiExhaustedWarWeight = "war.ai.exhausted_war_weight";
        public const string WarAiSurrenderAt = "war.ai.surrender_at";

        public const string WarMessages = "war.messages.enabled";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterDiplomacy()
        {
            const string a = AreaNames.Diplomacy;

            Bool(a, K.WarExhaustion, true, "War exhaustion",
                "Each kingdom builds up exhaustion (0 to 100) in each of its wars, mostly from the towns it loses, and seeks peace when it runs high. Shown in the Governance window's Wars section.");
            Float(a, K.WarExhaustionTownLost, 25, 0, 100, "Town lost",
                "Exhaustion for each town the enemy takes in a siege.");
            Float(a, K.WarExhaustionCastleLost, 10, 0, 100, "Castle lost",
                "Exhaustion for each castle the enemy takes in a siege.");
            Float(a, K.WarExhaustionVillageLooted, 1, 0, 20, "Village looted",
                "Exhaustion for each own village the enemy loots.");
            Float(a, K.WarExhaustionPer1000Casualties, 1, 0, 20, "Per 1,000 men lost",
                "Exhaustion for every 1,000 of the kingdom's troops killed or wounded in battles of this war.");
            Float(a, K.WarExhaustionPerWeek, 0.5, 0, 10, "Per week of war",
                "Exhaustion added for each week the war lasts, so stalemates end too.");
            Float(a, K.WarExhaustionFortTaken, 10, 0, 100, "Relief per town or castle taken",
                "Exhaustion removed for each town or castle the kingdom takes from this enemy.");
            Float(a, K.WarExhaustionRecoveryPerWeek, 5, 0, 100, "Recovery per week of peace",
                "After a war ends, the exhaustion it left falls by this much per week. Lingering exhaustion makes a kingdom slow to start new wars.");

            Bool(a, K.WarClaims, true, "War goals (claims)",
                "When a war starts, the declarer claims the enemy towns nearest its border and the defender makes a counter-claim. AI lords focus on them, and peace comes cheaper once they are taken.");
            Int(a, K.WarClaimsPerWar, 2, 0, 5, "Claims per war",
                "Enemy towns the declaring kingdom claims when a war starts (the ones nearest its own towns and castles).");
            Int(a, K.WarClaimsCounter, 1, 0, 5, "Counter-claims",
                "Towns of the declarer that the defending kingdom claims in return.");
            Float(a, K.WarClaimsTributeCut, 0.5, 0, 1, "Tribute cut per claim taken",
                "When a kingdom has taken claimed towns from the side asking for peace, the daily tribute that side would pay shrinks by this share per town taken: the land is the price of peace.");

            Bool(a, K.WarReunify, true, "Reunify the Empire",
                "The three empire kingdoms claim every town the Empire built that another realm holds. They stay hostile to each other: no peace between them until one side is badly exhausted, no alliances between them, and new wars soon after a peace.");

            Bool(a, K.WarAi, true, "AI war and peace follow exhaustion",
                "AI kingdoms weigh exhaustion and war goals when they propose war or peace: exhausted kingdoms seek peace, fresh ones fight on, attackers with untaken claims refuse peace.");
            Float(a, K.WarAiPeaceAt, 60, 0, 100, "Seek peace at exhaustion",
                "From this exhaustion a kingdom seeks peace; below it, an attacker whose claims are still untaken refuses peace.");
            Float(a, K.WarAiSurrenderAt, 80, 0, 100, "Beaten enemies get peace at exhaustion",
                "An attacker holding out for its untaken claims still accepts peace once the other side's exhaustion reaches this: that war is won, and the tribute is larger for every claim not taken.");
            Float(a, K.WarAiImperialPeaceAt, 70, 0, 100, "Imperial peace at exhaustion",
                "Two empire kingdoms make peace only once one of them has at least this exhaustion (needs Reunify the Empire).");
            Float(a, K.WarAiSeekPeaceWeight, 2, 0, 10, "Seek peace weight",
                "How strongly an exhausted kingdom wants peace (in units of the score a kingdom needs to propose it; doubles at 100 exhaustion).");
            Float(a, K.WarAiFightOnWeight, 1, 0, 10, "Fight on weight",
                "How strongly a fresh kingdom (exhaustion 0) avoids peace; fades to nothing at the seek-peace exhaustion.");
            Float(a, K.WarAiClaimsWeight, 1, 0, 10, "Claims weight",
                "Untaken claims make a kingdom avoid peace and taken claims make it welcome peace, by up to this much.");
            Float(a, K.WarAiImperialWarWeight, 3, 0, 10, "Imperial war weight",
                "How strongly an empire kingdom wants war with another empire kingdom when it is not exhausted.");
            Float(a, K.WarAiImperialRewarBelow, 30, 0, 100, "Imperial new war below exhaustion",
                "An empire kingdom wants a new war with another empire kingdom once its exhaustion left from their last war is below this. The game itself allows no new war within 20 days of a peace.");
            Float(a, K.WarAiExhaustedWarWeight, 1, 0, 10, "Exhausted kingdoms avoid new wars",
                "How strongly exhaustion (left from a recent war with the target, or from the kingdom's worst ongoing war) holds a kingdom back from declaring a new war; full weight at 100.");

            Bool(a, K.WarMessages, true, "War and peace messages",
                "Messages when wars start (with their claims) and end (with the claims taken and both sides' exhaustion).");
        }
    }
}
