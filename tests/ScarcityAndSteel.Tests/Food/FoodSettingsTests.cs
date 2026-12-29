using System.Linq;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Food
{
    public class FoodSettingsTests
    {
        [Fact]
        public void Food_settings_are_in_their_area_and_prefixed()
        {
            var food = SettingsCatalog.All.Where(d => d.Area == SettingsCatalog.AreaNames.Food).ToList();
            Assert.True(food.Count >= 40);
            Assert.All(food, d => Assert.StartsWith("food.", d.Key));
            Assert.All(food, d => Assert.InRange(d.Default, d.Min, d.Max));
            Assert.Contains(food, d => d.Key == K.FoodPanel && d.Kind == SettingKind.Bool);
        }

        [Fact]
        public void Rules_defaults_match_the_settings_defaults()
        {
            // The game fills FoodRules from the settings (Features/Food/FoodGame.cs: FoodConfig): percent settings / 100.
            var r = new FoodRules();
            void Same(string key, double scale, double rule) => Assert.Equal(SettingsCatalog.Get(key).Default * scale, rule, 9);

            Same(K.FoodVillageBase, 1, r.VillageBase);
            Same(K.FoodVillagePer100Hearth, 0.01, r.VillagePerHearth);
            Same(K.FoodVillageOtherPercent, 0.01, r.VillageOtherFactor);
            Same(K.FoodVillageMinShare, 0.01, r.VillageMinShare);
            Same(K.FoodLandsMult, 1, r.LandsMult);
            Same(K.FoodMarketMult, 1, r.MarketMult);
            Same(K.FoodRaidPenalty, 0.01, r.RaidPenalty);
            Same(K.FoodRaidRecoveryDays, 1, r.RaidRecoveryDays);
            Same(K.FoodRefugeeShare, 0.01, r.RefugeeShare);
            Same(K.FoodRefugeePeoplePerHearth, 1, r.PeoplePerHearth);
            Same(K.FoodRefugeeFoodPer100, 1, r.RefugeeFoodPer100);
            Same(K.FoodRefugeeSettleRate, 0.01, r.RefugeeSettleRate);
            Same(K.FoodRefugeeHomeShare, 0.01, r.RefugeeHomeShare);
            Same(K.FoodRefugeeCapPer100, 0.01, r.RefugeeCapPerProsperity);
            Same(K.FoodHoardStartApproval, 1, r.HoardStartApproval);
            Same(K.FoodHoardMaxRate, 0.01, r.HoardMaxRate);
            Same(K.FoodHoardReturnApproval, 1, r.HoardReturnApproval);
            Same(K.FoodHoardReturnRate, 0.01, r.HoardReturnRate);
            Same(K.FoodRequisitionShare, 0.01, r.RequisitionShare);
            Same(K.FoodRequisitionCost, 1, r.RequisitionCost);
            Same(K.FoodRequisitionCooldown, 1, r.RequisitionCooldownDays);
            Same(K.FoodLivestockCapPer100, 0.01, r.HerdCapPerProsperity);
            Same(K.FoodLivestockFillPer100Hearth, 0.01, r.HerdFillPerHearth);
            Same(K.FoodLivestockMinorPercent, 0.01, r.HerdMinorFactor);
            Same(K.FoodLivestockStartShare, 0.01, r.HerdStartShare);
            Same(K.FoodLivestockFodder, 1, r.FodderPerHead);
            Same(K.FoodLivestockStarveLoss, 0.01, r.HerdStarveLoss);
            Same(K.FoodMeatPerHead, 1, r.MeatPerHead);
            Same(K.FoodMeatSpoilRate, 0.01, r.MeatSpoilRate);
            Same(K.FoodShortageDays, 1, r.ShortageDays);
            Same(K.FoodAiSlaughterDays, 1, r.AiSlaughterDays);
            Same(K.FoodAiSlaughterShare, 0.01, r.AiSlaughterShare);
            Same(K.FoodAiRequisitionMinHoard, 1, r.AiRequisitionMinHoard);
            Same(K.FoodAiRequisitionMinApproval, 1, r.AiRequisitionMinApproval);
            Same(K.FoodPerItem, 1, r.FoodPerItem);
            Same(K.FoodMarketFeedBelowDays, 1, r.MarketFeedBelowDays);
            Same(K.FoodMarketFeedKeepDays, 1, r.MarketFeedKeepDays);
            Same(K.FoodMarketFeedPrice, 0.01, r.MarketFeedPrice);
            Same(K.FoodReliefCalmDays, 1, r.ReliefCalmDays);

            foreach (var toggle in new[] { K.FoodVillages, K.FoodRaidRecovery, K.FoodRefugees, K.FoodHoarding, K.FoodRequisition,
                         K.FoodLivestock, K.FoodSlaughter, K.FoodAiDecisions, K.FoodPanel, K.FoodDonation, K.FoodMarketFeed, K.FoodMarketFeedCastles })
                Assert.Equal(1, SettingsCatalog.Get(toggle).Default);
        }

        [Fact]
        public void The_lead_s_numbers_are_the_defaults()
        {
            Assert.Equal(60, SettingsCatalog.Get(K.FoodVillageMinShare).Default);
            Assert.Equal(80, SettingsCatalog.Get(K.FoodRaidPenalty).Default);
            Assert.Equal(42, SettingsCatalog.Get(K.FoodRaidRecoveryDays).Default);
            Assert.Equal(30, SettingsCatalog.Get(K.FoodRefugeeShare).Default);
            Assert.Equal(2, SettingsCatalog.Get(K.FoodRefugeeSettleRate).Default);
            Assert.Equal(50, SettingsCatalog.Get(K.FoodRefugeeHomeShare).Default);
            Assert.Equal(40, SettingsCatalog.Get(K.FoodHoardStartApproval).Default);
            Assert.Equal(3, SettingsCatalog.Get(K.FoodHoardMaxRate).Default);
            Assert.Equal(60, SettingsCatalog.Get(K.FoodHoardReturnApproval).Default);
            Assert.Equal(80, SettingsCatalog.Get(K.FoodRequisitionShare).Default);
            Assert.Equal(10, SettingsCatalog.Get(K.FoodRequisitionCost).Default);
            Assert.Equal(30, SettingsCatalog.Get(K.FoodRequisitionCooldown).Default);
            Assert.Equal(10, SettingsCatalog.Get(K.FoodMeatSpoilRate).Default);
            Assert.Equal(5, SettingsCatalog.Get(K.FoodAiSlaughterDays).Default);
        }
    }
}
