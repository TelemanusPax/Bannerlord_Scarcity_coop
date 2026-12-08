namespace ScarcityAndSteel.Core.Settings
{
    // Owner: campaign AI work package. Spec section 2 (strategy).
    public static partial class K
    {
        public const string AiCohesion = "ai.cohesion.enabled";
        public const string AiFrontline = "ai.frontline.enabled";
        public const string AiSmallParty = "ai.small_party.enabled";
        public const string AiSmallPartyThreshold = "ai.small_party.threshold";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCampaignAi()
        {
            const string a = AreaNames.CampaignAi;
            Bool(a, K.AiCohesion, true, "Vassals stay together in war",
                "In wartime, lords keep near each other and split up only deep in safe, friendly territory to resupply and recruit.");
            Bool(a, K.AiFrontline, true, "Lords defend villages",
                "Lords prioritise defending villages from raids, roughly forming a front line, unless gathering into an army.");
            Bool(a, K.AiSmallParty, true, "Small parties avoid enemy land",
                "AI commanders with small parties avoid entering enemy territory alone and prefer to follow an army.");
            Int(a, K.AiSmallPartyThreshold, 50, 0, 1000, "Small party size",
                "Parties with fewer troops than this count as small.");
        }
    }
}
