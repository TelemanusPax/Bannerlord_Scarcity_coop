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
            Assert.Equal(31, FoodMath.VillageFood(300, VillageFoodKind.Farming, R), 6);
            Assert.Equal(18.6, FoodMath.VillageFood(300, VillageFoodKind.Other, R), 6);
            Assert.Equal(10, FoodMath.VillageFood(-5, VillageFoodKind.Farming, R), 6);
        }

        [Fact]
        public void A_median_town_gets_most_of_its_food_from_its_villages_and_runs_a_deficit_without_them()
        {
            // Median v1.5.7 town at the campaign's start: prosperity 3700 (eats 92.5) and 269 garrison (13.5); three
            // villages of about 300 hearths (the game: 12 each), two farming; the market brings about 69 food a day.
            var potential = FoodMath.VillageFood(300, VillageFoodKind.Farming, R) * 2 + FoodMath.VillageFood(300, VillageFoodKind.Other, R);
            var split = FoodMath.Split(36, 15, 69, potential, true, 0, R);
            var consumption = 3700 / 40.0 + 269 / 20.0;
            Assert.True(split.VillageShare >= R.VillageMinShare);
            Assert.True(split.Total >= 36 + 15 + 69);
            Assert.True(split.Total > consumption);
            Assert.True(split.Lands + split.Market - consumption < -60);
        }

        [Fact]
        public void Peacetime_split_when_the_game_gives_more_than_the_villages_and_own_food_moves_food_to_the_villages()
        {
            // Small villages (P > V + N): P = 12 + 15 + 95.5 = 122.5; N = 7.5 + 47.75 = 55.25; V + N = 89.25.
            var split = FoodMath.Split(12, 15, 95.5, 34, true, 0, R);
            Assert.False(split.KeepVanilla);
            Assert.Equal(122.5, split.Vanilla, 6);
            Assert.Equal(122.5, split.Total, 6);
            Assert.Equal(7.5, split.Lands, 6);
            Assert.Equal(122.5 * 0.4 - 7.5, split.Market, 6);
            Assert.Equal(122.5 * 0.6, split.Villages, 6);
            Assert.Equal(122.5 * 0.6 / 34, split.VillageScale, 6);
            Assert.Equal(0.5, split.LandsFactor, 6);
            Assert.Equal(41.5 / 95.5, split.MarketFactor, 6);
            Assert.Equal(0.6, split.VillageShare, 6);

            // Without the share cap binding: the multipliers' cut goes to the villages, nothing is lost.
            split = FoodMath.Split(30, 15, 40, 40, true, 0, R);
            Assert.Equal(85, split.Total, 6);
            Assert.Equal(7.5, split.Lands, 6);
            Assert.Equal(20, split.Market, 6);
            Assert.Equal(57.5, split.Villages, 6);
        }

        [Fact]
        public void Peacetime_split_when_the_villages_and_own_food_give_more_than_the_game_keeps_the_villages_own_food()
        {
            // Strong villages (P < V + N): P = 36 + 15 + 60 = 111; V + N = 104 + 7.5 + 30 = 141.5.
            var split = FoodMath.Split(36, 15, 60, 104, true, 0, R);
            Assert.Equal(111, split.Vanilla, 6);
            Assert.Equal(141.5, split.Total, 6);
            Assert.Equal(104, split.Villages, 6);
            Assert.Equal(1, split.VillageScale, 6);
            Assert.Equal(7.5, split.Lands, 6);
            Assert.Equal(30, split.Market, 6);
            Assert.Equal(0.5, split.MarketFactor, 6);

            // A big market beside big villages: P = 327 < V + N = 357.5, and the lands and market keep at most 40%.
            split = FoodMath.Split(12, 15, 300, 200, true, 0, R);
            Assert.Equal(357.5, split.Total, 6);
            Assert.Equal(357.5 * 0.4 - 7.5, split.Market, 6);
            Assert.Equal(357.5 * 0.6, split.Villages, 6);
        }

        [Fact]
        public void Without_villages_the_game_s_amounts_stand()
        {
            var split = FoodMath.Split(0, 15, 60, 0, false, 2, R);
            Assert.True(split.KeepVanilla);
            Assert.Equal(75, split.Total, 6);
            Assert.Equal(15, split.Lands, 6);
            Assert.Equal(60, split.Market, 6);
            Assert.Equal(1, split.LandsFactor, 6);
            Assert.Equal(1, split.MarketFactor, 6);

            Assert.True(FoodMath.Split(12, 15, 60, 0, true, 0, R).KeepVanilla);
        }

        [Fact]
        public void The_herd_s_fodder_is_covered_in_peacetime()
        {
            var split = FoodMath.Split(12, 15, 95.5, 34, true, 2.2, R);
            Assert.Equal(124.7, split.Total, 6);
            Assert.Equal(124.7 * 0.6, split.Villages, 6);

            // Strong villages pay it from their surplus.
            Assert.Equal(141.5, FoodMath.Split(36, 15, 60, 104, true, 2.2, R).Total, 6);
        }

        [Fact]
        public void The_share_setting_moves_more_or_less_but_never_removes_food()
        {
            var none = FoodMath.Split(12, 15, 95.5, 34, true, 0, new FoodRules { VillageMinShare = 0 });
            Assert.Equal(122.5, none.Total, 6);
            Assert.Equal(55.25, none.Lands + none.Market, 6);
            Assert.Equal(122.5 - 55.25, none.Villages, 6);

            var all = FoodMath.Split(12, 15, 95.5, 34, true, 0, new FoodRules { VillageMinShare = 1 });
            Assert.Equal(122.5, all.Total, 6);
            Assert.Equal(0, all.Lands + all.Market, 6);
            Assert.Equal(122.5, all.Villages, 6);
        }

        [Fact]
        public void Peacetime_split_never_falls_below_the_game_and_keeps_the_villages_share()
        {
            foreach (var share in new[] { 0.0, 0.3, 0.6, 0.9, 1.0 })
            foreach (var mult in new[] { 0.0, 0.5, 1.0, 2.0 })
            foreach (var villages in new[] { 0.0, 6.0, 36.0, 90.0 })
            foreach (var lands in new[] { 0.0, 10.0, 15.0 })
            foreach (var market in new[] { 0.0, 20.0, 100.0, 300.0 })
            foreach (var potential in new[] { 1.0, 34.0, 104.0, 400.0 })
            foreach (var upkeep in new[] { 0.0, 2.5 })
            {
                var r = new FoodRules { VillageMinShare = share, LandsMult = mult, MarketMult = mult };
                var split = FoodMath.Split(villages, lands, market, potential, true, upkeep, r);
                var vanilla = villages + lands + market;
                Assert.True(split.Total >= vanilla + upkeep - 1e-9);
                Assert.True(split.Villages >= share * split.Total - 1e-9);
                Assert.True(split.Villages >= potential - 1e-9);
                Assert.True(split.Lands <= lands * mult + 1e-9 && split.Lands >= 0);
                Assert.True(split.Market <= market * mult + 1e-9 && split.Market >= 0);
                Assert.Equal(split.Total, split.Villages + split.Lands + split.Market, 6);
            }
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
