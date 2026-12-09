using System.Linq;
using ScarcityAndSteel.Core.Food;
using Xunit;

namespace ScarcityAndSteel.Tests.Food
{
    public class FoodDayTests
    {
        private static readonly FoodRules R = new FoodRules();

        private static TownDayInputs Inputs(double stocks = 200, double approval = 50, bool isTown = true,
            double fill = 0, double cap = 100, double eating = 0, long day = 7) => new TownDayInputs
        {
            Day = day,
            IsTown = isTown,
            Stocks = stocks,
            Approval = approval,
            HerdFill = fill,
            HerdCap = cap,
            DailyEating = eating,
        };

        [Fact]
        public void Herd_grows_from_the_villages_up_to_the_cap_and_eats_fodder()
        {
            var town = new TownFood("town_a") { Herd = 40 };
            var plan = FoodDay.Plan(town, Inputs(fill: 2), R);
            Assert.Equal(42, town.Herd, 6);
            Assert.Equal(2, plan.HerdAdded, 6);
            Assert.Equal(42 * 0.03, plan.Fodder, 6);
            Assert.Equal(7, plan.Day);
            Assert.Same(plan, town.Plan);

            town.Herd = 99.5;
            FoodDay.Plan(town, Inputs(fill: 2), R);
            Assert.Equal(100, town.Herd, 6);

            town.Herd = 120;
            plan = FoodDay.Plan(town, Inputs(fill: 2), R);
            Assert.Equal(120, town.Herd, 6);
            Assert.Equal(0, plan.HerdAdded, 6);
            Assert.Equal(120 * 0.03, plan.Fodder, 6);
        }

        [Fact]
        public void Without_food_for_fodder_the_herd_shrinks_instead()
        {
            var town = new TownFood("town_a") { Herd = 100 };
            var plan = FoodDay.Plan(town, Inputs(stocks: 1, cap: 200), R);
            Assert.Equal(0, plan.Fodder, 6);
            Assert.Equal(10, plan.HerdLost, 6);
            Assert.Equal(90, town.Herd, 6);
        }

        [Fact]
        public void Meat_is_eaten_first_and_the_rest_spoils()
        {
            var town = new TownFood("town_a") { Meat = 100 };
            var plan = FoodDay.Plan(town, Inputs(eating: 30), R);
            Assert.Equal(10, plan.Spoiled, 6);
            Assert.Equal(60, town.Meat, 6);

            town.Meat = 100;
            FoodDay.Plan(town, Inputs(stocks: 50, eating: 0), R);
            Assert.Equal(45, town.Meat, 6);
        }

        [Fact]
        public void Townsfolk_hoard_at_low_approval_and_give_back_at_high()
        {
            var town = new TownFood("town_a");
            var plan = FoodDay.Plan(town, Inputs(stocks: 200, approval: 20), R);
            Assert.Equal(3, plan.Hoarded, 6);
            Assert.Equal(3, town.Hoard, 6);

            town.Hoard = 100;
            plan = FoodDay.Plan(town, Inputs(stocks: 200, approval: 75), R);
            Assert.Equal(0, plan.Hoarded, 6);
            Assert.Equal(5, plan.Returned, 6);
            Assert.Equal(95, town.Hoard, 6);

            plan = FoodDay.Plan(town, Inputs(stocks: 200, approval: 50), R);
            Assert.Equal(0, plan.Hoarded + plan.Returned, 6);
        }

        [Fact]
        public void Castles_have_no_townsfolk_to_hoard_and_switched_off_parts_do_nothing()
        {
            var castle = new TownFood("castle_a") { Herd = 10, Meat = 10 };
            var plan = FoodDay.Plan(castle, Inputs(approval: 0, isTown: false), R);
            Assert.Equal(0, plan.Hoarded, 6);
            Assert.Equal(0, castle.Hoard, 6);

            var off = new FoodRules { Livestock = false, Hoarding = false };
            var town = new TownFood("town_a") { Herd = 10, Meat = 10 };
            plan = FoodDay.Plan(town, Inputs(approval: 0, fill: 5), off);
            Assert.Equal(0, plan.Fodder + plan.Spoiled + plan.Hoarded + plan.HerdAdded, 6);
            Assert.Equal(10, town.Herd, 6);
            Assert.Equal(10, town.Meat, 6);
        }

        [Fact]
        public void Refugees_are_taken_in_up_to_the_town_s_room()
        {
            var town = new TownFood("town_a");
            Assert.Equal(300, FoodDay.Admit(town, "village_a", 300, 500), 6);
            Assert.Equal(200, FoodDay.Admit(town, "village_b", 300, 500), 6);
            Assert.Equal(0, FoodDay.Admit(town, "village_c", 300, 500), 6);
            Assert.Equal(500, town.RefugeeTotal, 6);
            Assert.Equal(100, FoodDay.Admit(town, "village_a", 100, 600), 6);
            Assert.Equal(400, town.Refugees["village_a"], 6);
        }

        [Fact]
        public void Refugees_settle_half_home_half_in_town()
        {
            var town = new TownFood("town_a");
            town.Refugees["village_b"] = 100;
            town.Refugees["village_a"] = 300;
            var result = FoodDay.Settle(town, 1000, R);
            Assert.Equal(new[] { "village_a", "village_b" }, result.Home.Select(kv => kv.Key).ToArray());
            Assert.Equal(3, result.Home[0].Value, 6);
            Assert.Equal(1, result.Home[1].Value, 6);
            Assert.Equal(4, result.JoinTown, 6);
            Assert.Equal(0, result.TurnedAway, 6);
            Assert.Equal(392, town.RefugeeTotal, 6);
        }

        [Fact]
        public void The_last_few_refugees_settle_at_once_and_extra_ones_leave()
        {
            var town = new TownFood("town_a");
            town.Refugees["village_a"] = 1.01;
            var result = FoodDay.Settle(town, 1000, R);
            Assert.Empty(town.Refugees);
            Assert.Equal(1.01, result.HomeTotal + result.JoinTown, 6);

            town.Refugees["village_a"] = 300;
            town.Refugees["village_b"] = 100;
            result = FoodDay.Settle(town, 200, R);
            Assert.Equal(200, result.TurnedAway, 6);
            Assert.Equal(200 * 0.98, town.RefugeeTotal, 6);

            var none = new FoodRules { RefugeeSettleRate = 0 };
            town.Refugees.Clear();
            town.Refugees["village_a"] = 0.5;
            result = FoodDay.Settle(town, 1000, none);
            Assert.Equal(0.5, town.RefugeeTotal, 6);
            Assert.Equal(0, result.JoinTown, 6);
        }
    }
}
