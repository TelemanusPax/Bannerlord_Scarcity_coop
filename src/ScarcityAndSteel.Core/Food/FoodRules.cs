namespace ScarcityAndSteel.Core.Food
{
    /// <summary>
    /// The food settings as plain numbers (shares as fractions, 0.3 = 30%). The game fills one from the settings each
    /// time it needs them; the defaults here equal the settings' defaults, for tests.
    /// </summary>
    public sealed class FoodRules
    {
        // Switches
        public bool Villages = true;
        public bool RaidRecovery = true;
        public bool Refugees = true;
        public bool Hoarding = true;
        public bool Requisition = true;
        public bool Livestock = true;
        public bool Slaughter = true;
        public bool AiDecisions = true;

        // Villages feed their town
        public double VillageBase = 10;
        public double VillagePerHearth = 0.07;
        public double VillageOtherFactor = 0.6;
        public double VillageMinShare = 0.6;
        public double LandsMult = 0.5;
        public double MarketMult = 0.5;

        // Raids
        public double RaidPenalty = 0.8;
        public double RaidRecoveryDays = 42;

        // Refugees
        public double RefugeeShare = 0.3;
        public double PeoplePerHearth = 5;
        public double RefugeeFoodPer100 = 2.5;
        public double RefugeeSettleRate = 0.02;
        public double RefugeeHomeShare = 0.5;
        public double RefugeeCapPerProsperity = 0.25;

        // Hoarding and requisition
        public double HoardStartApproval = 40;
        public double HoardMaxRate = 0.03;
        public double HoardReturnApproval = 60;
        public double HoardReturnRate = 0.05;
        public double RequisitionShare = 0.8;
        public double RequisitionCost = 10;
        public int RequisitionCooldownDays = 30;

        // Livestock and meat
        public double HerdCapPerProsperity = 0.02;
        public double HerdFillPerHearth = 0.005;
        public double HerdMinorFactor = 0.25;
        public double HerdStartShare = 0.5;
        public double FodderPerHead = 0.03;
        public double HerdStarveLoss = 0.1;
        public double MeatPerHead = 5;
        public double MeatSpoilRate = 0.1;
        public double ShortageDays = 10;

        // AI owners
        public double AiSlaughterDays = 5;
        public double AiSlaughterShare = 0.25;
        public double AiRequisitionMinHoard = 50;
        public double AiRequisitionMinApproval = 20;

        // Donations, and the market feeding the players' own fiefs
        public bool Donation = true;
        public bool MarketFeed = true;
        public bool MarketFeedCastles = true;
        public double FoodPerItem = 1;
        public double MarketFeedBelowDays = 10;
        public double MarketFeedKeepDays = 20;
        public double MarketFeedPrice = 0;
        public double ReliefCalmDays = 3;
    }
}
