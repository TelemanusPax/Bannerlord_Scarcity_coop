using ScarcityAndSteel.Core.Food;
using Xunit;

namespace ScarcityAndSteel.Tests.Food
{
    public class FoodMathTests
    {
        private static readonly FoodRules R = new FoodRules();

        [Fact]
        public void Farming_villages_send_base_plus_hearths_and_others_a_share()
        {
            Assert.Equal(40, FoodMath.VillageFood(300, VillageFoodKind.Farming, R), 6);
            Assert.Equal(24, FoodMath.VillageFood(300, VillageFoodKind.Other, R), 6);
            Assert.Equal(10, FoodMath.VillageFood(-5, VillageFoodKind.Farming, R), 6);
        }

        [Fact]
        public void A_median_town_gets_most_of_its_food_from_its_villages_and_runs_a_deficit_without_them()
        {
            // Median v1.5.7 town at the campaign's start: prosperity 3700 (eats 92.5) and 200 garrison (10); three
            // villages of about 300 hearths, two farming; the market brings about 60 food a day.
            var villages = FoodMath.VillageFood(300, VillageFoodKind.Farming, R) * 2 + FoodMath.VillageFood(300, VillageFoodKind.Other, R);
            var lands = 15 * R.LandsMult;
            var market = 60 * FoodMath.MarketFactor(villages, lands, 60, R);
            var consumption = 3700 / 40.0 + 200 / 20.0;
            Assert.True(villages / (villages + lands + market) >= R.VillageMinShare);
            Assert.True(villages + lands + market > consumption - 5);
            Assert.True(lands + market - consumption < -60);
        }

        [Theory]
        [InlineData(double.NaN, 1.0)]
        [InlineData(-3.0, 0.2)]
        [InlineData(0.0, 0.2)]
        [InlineData(21.0, 0.6)]
        [InlineData(42.0, 1.0)]
        [InlineData(100.0, 1.0)]
        public void Raided_fields_recover_linearly(double days, double factor)
        {
            Assert.Equal(factor, FoodMath.RaidFactor(days, R), 6);
        }

        [Fact]
        public void Raid_days_left_count_down_to_zero()
        {
            Assert.Equal(42, FoodMath.RaidDaysLeft(0, R), 6);
            Assert.Equal(12, FoodMath.RaidDaysLeft(30, R), 6);
            Assert.Equal(0, FoodMath.RaidDaysLeft(50, R), 6);
            Assert.Equal(0, FoodMath.RaidDaysLeft(double.NaN, R), 6);
            Assert.Equal(1, FoodMath.RaidFactor(5, new FoodRules { RaidRecoveryDays = 0 }), 6);
        }

        [Fact]
        public void Market_food_is_cut_so_villages_keep_their_share()
        {
            // Allowed beside the villages: 60 * 0.4 / 0.6 = 40, of which the lands use 7.5.
            Assert.Equal(0.325, FoodMath.MarketFactor(60, 7.5, 100, R), 6);
            Assert.Equal(0.5, FoodMath.MarketFactor(60, 7.5, 40, R), 6);
            Assert.Equal(0, FoodMath.MarketFactor(5, 7.5, 40, R), 6);
            Assert.Equal(0.5, FoodMath.MarketFactor(0, 7.5, 40, new FoodRules { VillageMinShare = 0 }), 6);
            Assert.Equal(0.5, FoodMath.MarketFactor(60, 7.5, 0, R), 6);
        }

        [Theory]
        [InlineData(40.0, 0.0)]
        [InlineData(55.0, 0.0)]
        [InlineData(20.0, 0.015)]
        [InlineData(0.0, 0.03)]
        [InlineData(-10.0, 0.03)]
        public void Hoarding_grows_as_approval_falls(double approval, double rate)
        {
            Assert.Equal(rate, FoodMath.HoardRate(approval, R), 6);
        }

        [Fact]
        public void Hoard_returns_only_from_the_return_threshold()
        {
            Assert.Equal(5, FoodMath.HoardReturn(100, 60, R), 6);
            Assert.Equal(0, FoodMath.HoardReturn(100, 59.9, R), 6);
            Assert.Equal(0, FoodMath.HoardReturn(0, 90, R), 6);
            Assert.Equal(3, FoodMath.Hoarded(100, 0, R), 6);
        }

        [Fact]
        public void Requisition_seizes_its_share_but_only_what_fits()
        {
            Assert.Equal(80, FoodMath.RequisitionAmount(100, 100, 300, R), 6);
            Assert.Equal(50, FoodMath.RequisitionAmount(100, 250, 300, R), 6);
            Assert.Equal(0, FoodMath.RequisitionAmount(100, 320, 300, R), 6);
        }

        [Fact]
        public void Requisition_cooldown_counts_days()
        {
            Assert.Equal(0, FoodMath.CooldownLeft(-1, 50, R));
            Assert.Equal(20, FoodMath.CooldownLeft(10, 20, R));
            Assert.Equal(0, FoodMath.CooldownLeft(10, 40, R));
            Assert.Equal(0, FoodMath.CooldownLeft(10, 11, new FoodRules { RequisitionCooldownDays = 0 }));
        }

        [Fact]
        public void Lost_hearths_come_from_the_raid_start_or_an_estimate()
        {
            Assert.Equal(200, FoodMath.LostHearth(500, 300), 6);
            Assert.Equal(0, FoodMath.LostHearth(250, 300), 6);
            Assert.Equal(300 * (1 / 0.607 - 1), FoodMath.LostHearth(-1, 300), 6);
        }

        [Fact]
        public void Refugees_are_people_who_eat_like_townsfolk()
        {
            Assert.Equal(300, FoodMath.FleeingPeople(200, R), 6);
            Assert.Equal(7.5, FoodMath.RefugeeFood(300, R), 6);
            Assert.Equal(925, FoodMath.RefugeeCap(3700, R), 6);
            Assert.Equal(1, FoodMath.ProsperityPerSettler(40, R), 6);
            Assert.Equal(0.2, FoodMath.HearthPerReturner(R), 6);
        }

        [Fact]
        public void Herd_fills_from_herding_villages_up_to_a_cap()
        {
            Assert.Equal(74, FoodMath.HerdCap(3700, R), 6);
            Assert.Equal(1.5, FoodMath.HerdFill(300, HerdKind.Major, 1, R), 6);
            Assert.Equal(0.375, FoodMath.HerdFill(300, HerdKind.Minor, 1, R), 6);
            Assert.Equal(0.3, FoodMath.HerdFill(300, HerdKind.Major, 0.2, R), 6);
            Assert.Equal(0, FoodMath.HerdFill(300, HerdKind.None, 1, R), 6);
            Assert.Equal(2.4, FoodMath.Fodder(80, R), 6);
        }

        [Fact]
        public void Slaughter_takes_its_share_but_only_what_fits_in_the_stores()
        {
            Assert.Equal(20, FoodMath.SlaughterHeads(80, 0.25, 100, 300, R), 6);
            Assert.Equal(10, FoodMath.SlaughterHeads(80, 0.25, 250, 300, R), 6);
            Assert.Equal(0, FoodMath.SlaughterHeads(80, 1, 300, 300, R), 6);
            Assert.Equal(0, FoodMath.SlaughterHeads(80, 1, 100, 300, new FoodRules { MeatPerHead = 0 }), 6);
            Assert.Equal(1.5, FoodMath.MeatSpoil(15, R), 6);
        }

        [Fact]
        public void Shortage_means_starving_or_few_days_left()
        {
            Assert.True(double.IsPositiveInfinity(FoodMath.DaysLeft(100, 0)));
            Assert.Equal(5, FoodMath.DaysLeft(100, -20), 6);
            Assert.True(FoodMath.Shortage(100, -20, false, R));
            Assert.False(FoodMath.Shortage(300, -20, false, R));
            Assert.False(FoodMath.Shortage(300, 5, false, R));
            Assert.True(FoodMath.Shortage(300, 5, true, R));
            Assert.True(FoodMath.Shortage(0, 5, false, R));
        }
    }
}
