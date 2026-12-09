using System;
using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Governance
{
    public class ApprovalTests
    {
        private static readonly ApprovalParams P = new ApprovalParams();

        private static ApprovalInputs Town(double prosperity, double stocks = 500, double change = 5, double security = 50, int rate = 100)
            => new ApprovalInputs { Prosperity = prosperity, FoodStocks = stocks, FoodChange = change, Security = security, TaxRatePercent = rate };

        private static ApprovalInputs Castle(double prosperity, double stocks = 300, double change = 1, double security = 50, int rate = 100)
            => new ApprovalInputs { IsCastle = true, Prosperity = prosperity, FoodStocks = stocks, FoodChange = change, Security = security, TaxRatePercent = rate };

        [Fact]
        public void Defaults_match_the_settings_catalogue()
        {
            var d = SettingsValues.Defaults();
            Assert.Equal(d.Get(K.GovApprovalRateUp), P.RateUp, 6);
            Assert.Equal(d.Get(K.GovApprovalRateDown), P.RateDown, 6);
            Assert.Equal(d.Get(K.GovApprovalMaxDailyMove), P.MaxDailyMove, 6);
            Assert.Equal(d.Get(K.GovApprovalLivingPoor), P.LivingPoor, 6);
            Assert.Equal(d.Get(K.GovApprovalLivingRich), P.LivingRich, 6);
            Assert.Equal(d.Get(K.GovApprovalTownPoor), P.TownPoorProsperity, 6);
            Assert.Equal(d.Get(K.GovApprovalTownRich), P.TownRichProsperity, 6);
            Assert.Equal(d.Get(K.GovApprovalCastlePoor), P.CastlePoorProsperity, 6);
            Assert.Equal(d.Get(K.GovApprovalCastleRich), P.CastleRichProsperity, 6);
            Assert.Equal(d.Get(K.GovApprovalLowFoodDays), P.LowFoodDays, 6);
            Assert.Equal(d.Get(K.GovApprovalLowFoodShare), P.LowFoodShare, 6);
            Assert.Equal(d.Get(K.GovApprovalStarvingShare), P.StarvingShare, 6);
            Assert.Equal(d.Get(K.GovApprovalSecurityPivot), P.SecurityPivot, 6);
            Assert.Equal(d.Get(K.GovApprovalSecurityLow), P.SecurityLow, 6);
            Assert.Equal(d.Get(K.GovApprovalSecurityHigh), P.SecurityHigh, 6);
            Assert.Equal(d.Get(K.GovApprovalPolicyStrength), P.PolicyStrength, 6);
            Assert.Equal(d.Get(K.GovApprovalOtherStrength), P.OtherStrength, 6);
            Assert.Equal(d.Get(K.GovApprovalPovertyHardship), P.PovertyHardship, 6);
            Assert.Equal(d.Get(K.GovApprovalForeignRule), P.ForeignRule, 6);
            Assert.Equal(d.Get(K.GovTaxHighWeight), P.TaxHighWeight, 6);
            Assert.Equal(d.Get(K.GovTaxMinHardship), P.TaxMinHardship, 6);
            Assert.Equal(d.Get(K.GovTaxLowWeight), P.TaxLowWeight, 6);
            Assert.Equal(d.Get(K.GovTaxLowBaseShare), P.TaxLowBaseShare, 6);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1500)]
        [InlineData(1700)]
        public void Poorest_fed_town_settles_between_45_and_50(double prosperity)
        {
            var b = Approval.Target(Town(prosperity), P);
            Assert.InRange(b.Target, 45, 50);
            Assert.Equal(FoodState.Fed, b.FoodState);
        }

        [Theory]
        [InlineData(7500)]
        [InlineData(12000)]
        public void Richest_fed_town_settles_between_75_and_80(double prosperity)
            => Assert.InRange(Approval.Target(Town(prosperity), P).Target, 75, 80);

        [Fact]
        public void Castles_use_their_own_prosperity_scale()
        {
            Assert.InRange(Approval.Target(Castle(400), P).Target, 45, 50);
            Assert.InRange(Approval.Target(Castle(1400), P).Target, 75, 80);
            // 1,000 prosperity is a rich castle but a poor town.
            Assert.True(Approval.Target(Castle(1000), P).Target > Approval.Target(Town(1000), P).Target + 10);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(4500)]
        [InlineData(9000)]
        public void Starving_settlements_settle_between_0_and_15(double prosperity)
        {
            var b = Approval.Target(Town(prosperity, stocks: 0, change: -20), P);
            Assert.Equal(FoodState.Starving, b.FoodState);
            Assert.InRange(b.Target, 0, 15);
        }

        [Fact]
        public void Richer_is_happier_whether_or_not_fed()
        {
            foreach (var stocks in new[] { 0.0, 30, 500 })
            {
                var previous = double.MinValue;
                for (var p = 0; p <= 9000; p += 500)
                {
                    var t = Approval.Target(Town(p, stocks, -10), P).Target;
                    Assert.True(t >= previous, "stocks " + stocks + ", prosperity " + p);
                    previous = t;
                }

                Assert.True(Approval.Target(Town(9000, stocks, -10), P).Target > Approval.Target(Town(0, stocks, -10), P).Target);
            }
        }

        [Fact]
        public void Low_stocks_hurt_more_as_the_last_day_nears()
        {
            var fed = Approval.Target(Town(4500, stocks: 500, change: -10), P); // 50 days left
            var week = Approval.Target(Town(4500, stocks: 70, change: -10), P); // 7 days
            var day = Approval.Target(Town(4500, stocks: 5, change: -10), P); // half a day
            var empty = Approval.Target(Town(4500, stocks: 0, change: -10), P);
            Assert.Equal(FoodState.Fed, fed.FoodState);
            Assert.Equal(0, fed.Food);
            Assert.Equal(FoodState.Low, week.FoodState);
            Assert.Equal(7, week.DaysOfFood, 6);
            Assert.Equal(-62 * 0.4 * 0.5, week.Food, 6);
            Assert.True(day.Food < week.Food);
            Assert.True(empty.Food < day.Food);
            Assert.True(fed.Target > week.Target && week.Target > day.Target && day.Target > empty.Target);
        }

        [Fact]
        public void Growing_stores_are_fed_however_small()
        {
            var b = Approval.Target(Town(3000, stocks: 2, change: 0.5), P);
            Assert.Equal(FoodState.Fed, b.FoodState);
            Assert.Equal(0, b.Food);
            Assert.True(double.IsPositiveInfinity(b.DaysOfFood));
        }

        [Fact]
        public void Security_is_a_minor_need()
        {
            Assert.Equal(-10, Approval.SecurityEffect(0, P), 6);
            Assert.Equal(0, Approval.SecurityEffect(50, P), 6);
            Assert.Equal(4, Approval.SecurityEffect(100, P), 6);
            Assert.Equal(-5, Approval.SecurityEffect(25, P), 6);
            // Even a lawless poor town stays out of unrest while fed.
            Assert.True(Approval.Target(Town(0, security: 0), P).Target > 30);
        }

        [Fact]
        public void Full_tax_never_hurts()
        {
            foreach (var h in new[] { 0.0, 0.3, 0.6, 1 }) Assert.Equal(0, Approval.TaxEffect(100, h, P));
            Assert.Equal(0, Approval.Target(Town(1500), P).Taxes);
            Assert.Equal(0, Approval.Target(Town(1500, stocks: 0, change: -5), P).Taxes);
        }

        [Fact]
        public void High_taxes_bite_in_proportion_to_hardship()
        {
            var richFed = Approval.Target(Town(9000, rate: 200), P);
            var poorFed = Approval.Target(Town(1000, rate: 200), P);
            var starving = Approval.Target(Town(4500, stocks: 0, change: -5, rate: 200), P);
            Assert.InRange(richFed.Taxes, -5, -0.1); // a little
            Assert.True(poorFed.Taxes < -15); // a lot
            Assert.True(starving.Taxes <= -29.99); // the most
            Assert.True(Approval.TaxEffect(150, 0.5, P) > Approval.TaxEffect(200, 0.5, P));
            // Rich, fed and taxed double: still content.
            Assert.True(richFed.Target > 70);
        }

        [Fact]
        public void Low_taxes_give_a_small_bonus_larger_in_hardship()
        {
            var rich = Approval.TaxEffect(0, 0, P);
            var hard = Approval.TaxEffect(0, 1, P);
            Assert.InRange(rich, 0.1, 5);
            Assert.InRange(hard, rich, 10);
            Assert.True(Approval.TaxEffect(50, 0.5, P) > 0);
            Assert.True(Approval.TaxEffect(50, 0.5, P) < Approval.TaxEffect(0, 0.5, P));
        }

        [Fact]
        public void Policies_count_at_half_the_game_effect()
        {
            var plain = Approval.Target(Town(4500), P);
            var forgiveness = Approval.Target(new ApprovalInputs { Prosperity = 4500, FoodStocks = 500, FoodChange = 5, Security = 50, TaxRatePercent = 100, PolicyDaily = 2 }, P);
            Assert.Equal(10, forgiveness.Policies, 6); // +2 a day in the game settles loyalty 20 higher; half of it
            Assert.Equal(plain.Target + 10, forgiveness.Target, 6);
            var other = Approval.Target(new ApprovalInputs { Prosperity = 4500, FoodStocks = 500, FoodChange = 5, Security = 50, TaxRatePercent = 100, OtherDaily = -1 }, P);
            Assert.Equal(-5, other.Others, 6);
        }

        [Fact]
        public void Target_stays_within_0_and_100()
        {
            var high = Approval.Target(new ApprovalInputs { Prosperity = 9000, FoodStocks = 500, FoodChange = 5, Security = 100, TaxRatePercent = 0, PolicyDaily = 10 }, P);
            var low = Approval.Target(new ApprovalInputs { Prosperity = 0, FoodStocks = 0, FoodChange = -5, Security = 0, TaxRatePercent = 200, PolicyDaily = -10 }, P);
            Assert.Equal(100, high.Target);
            Assert.True(high.RawTarget > 100);
            Assert.Equal(0, low.Target);
            Assert.True(low.RawTarget < 0);
        }

        [Fact]
        public void Step_moves_a_share_of_the_gap_capped_and_never_past_the_target()
        {
            Assert.Equal(2, Approval.Step(40, 60, P), 6); // 0.10 of 20
            Assert.Equal(-3, Approval.Step(60, 40, P), 6); // 0.15 of 20
            Assert.Equal(5, Approval.Step(0, 100, P), 6); // capped
            Assert.Equal(-5, Approval.Step(100, 0, P), 6);
            Assert.Equal(0, Approval.Step(50, 50, P), 6);
            var p = new ApprovalParams { RateUp = 1, RateDown = 1, MaxDailyMove = 50 };
            Assert.Equal(3, Approval.Step(47, 50, p), 6);
            Assert.Equal(-3, Approval.Step(53, 50, p), 6);
        }

        [Theory]
        [InlineData(1000)]
        [InlineData(4500)]
        public void A_fed_town_that_starts_starving_falls_below_15_within_two_weeks(double prosperity)
        {
            var fed = Approval.Target(Town(prosperity), P).Target;
            var starving = Approval.Target(Town(prosperity, stocks: 0, change: -20), P).Target;
            var approval = fed;
            var days = 0;
            while (approval >= 15 && days < 100)
            {
                approval += Approval.Step(approval, starving, P);
                days++;
            }

            Assert.InRange(days, 7, 14);
        }

        [Fact]
        public void The_richest_town_takes_a_little_longer_but_still_falls()
        {
            var fed = Approval.Target(Town(9000), P).Target;
            var starving = Approval.Target(Town(9000, stocks: 0, change: -20), P).Target;
            var approval = fed;
            var days = 0;
            while (approval >= 15 && days < 100)
            {
                approval += Approval.Step(approval, starving, P);
                days++;
            }

            Assert.InRange(days, 10, 21);
        }

        [Fact]
        public void A_poor_fed_town_starting_in_unrest_leaves_it_on_day_one()
        {
            // Lead's measurement: a fresh campaign starts with towns as low as 30 loyalty.
            var target = Approval.Target(Town(1700, security: 40), P).Target;
            Assert.True(target > 40);
            var next = 29.5 + Approval.Step(29.5, target, P);
            Assert.True(next > 30);
            // And a town a little above the line never sinks into it.
            Assert.True(Approval.Step(31, target, P) > 0);
        }

        [Fact]
        public void Every_starting_town_that_is_fed_and_reasonably_safe_has_a_target_well_above_unrest()
        {
            // Starting prosperity of the 53 towns spans 1,700 to 5,600; security 30 is a bad start.
            for (var prosperity = 1700; prosperity <= 5600; prosperity += 100)
                Assert.True(Approval.Target(Town(prosperity, security: 30), P).Target >= 40, prosperity.ToString());
            // Castles span 420 to 1,100.
            for (var prosperity = 420; prosperity <= 1100; prosperity += 20)
                Assert.True(Approval.Target(Castle(prosperity, security: 30), P).Target >= 40, prosperity.ToString());
        }

        [Fact]
        public void Zones_follow_the_lines_at_or_below_like_the_game()
        {
            Assert.Equal(ApprovalZone.RebellionRisk, Approval.Zone(14.9, 15, 30, 60));
            Assert.Equal(ApprovalZone.RebellionRisk, Approval.Zone(15, 15, 30, 60));
            Assert.Equal(ApprovalZone.Unrest, Approval.Zone(15.1, 15, 30, 60));
            Assert.Equal(ApprovalZone.Unrest, Approval.Zone(30, 15, 30, 60));
            Assert.Equal(ApprovalZone.Steady, Approval.Zone(30.1, 15, 30, 60));
            Assert.Equal(ApprovalZone.Steady, Approval.Zone(59.9, 15, 30, 60));
            Assert.Equal(ApprovalZone.Content, Approval.Zone(60, 15, 30, 60));
            Assert.Equal(ApprovalZone.RebellionRisk, Approval.Zone(double.NaN, 15, 30, 60));
        }

        [Theory]
        [InlineData(1, -10)]
        [InlineData(0.5, -5)]
        [InlineData(0, 0)]
        [InlineData(-1, 0)]
        [InlineData(double.NaN, 0)]
        public void Foreign_rule_costs_its_share_of_the_points(double weight, double expected)
        {
            var input = Town(3000);
            input.ForeignWeight = weight;
            var b = Approval.Target(input, P);
            Assert.Equal(expected, b.ForeignRule, 6);
            var native = Approval.Target(Town(3000), P);
            Assert.Equal(native.Target + expected, b.Target, 6);
        }

        [Fact]
        public void Foreign_rule_fades_as_the_realms_culture_spreads()
        {
            var previous = double.NegativeInfinity;
            for (var realmShare = 0.0; realmShare <= 1.0001; realmShare += 0.1)
            {
                var input = Town(2500);
                input.ForeignWeight = 1 - realmShare;
                var target = Approval.Target(input, P).Target;
                Assert.True(target >= previous);
                previous = target;
            }
        }

        [Fact]
        public void A_fresh_conquest_that_is_fed_stays_out_of_unrest()
        {
            // The poorest starting town, fully foreign, with poor security: a steady target above the unrest line.
            var input = Town(1700, security: 30);
            input.ForeignWeight = 1;
            Assert.True(Approval.Target(input, P).Target > 30);
            var castle = Castle(420, security: 30);
            castle.ForeignWeight = 1;
            Assert.True(Approval.Target(castle, P).Target > 30);
        }

        [Fact]
        public void Bad_inputs_do_not_poison_the_result()
        {
            var b = Approval.Target(new ApprovalInputs { Prosperity = double.NaN, FoodStocks = double.NaN, FoodChange = double.NegativeInfinity, Security = double.NaN, TaxRatePercent = 100 }, P);
            Assert.False(double.IsNaN(b.Target));
            Assert.InRange(b.Target, 0, 100);
            Assert.Equal(0, Approval.Step(double.NaN, 50, P));
            Assert.Throws<ArgumentNullException>(() => Approval.Target(default, null));
        }
    }
}
