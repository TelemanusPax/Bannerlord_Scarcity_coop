using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Ammunition
{
    public class AmmoSupplyTests
    {
        [Theory]
        [InlineData(0, 50, 5, 0.0)]
        [InlineData(5, 50, 5, 0.5)]
        [InlineData(10, 50, 5, 1.0)]
        [InlineData(30, 50, 5, 1.0)] // capped at 100 %
        [InlineData(1, 3, 5, 1.0)]
        [InlineData(3, 0, 5, 1.0)] // no ranged troops: nothing to supply
        [InlineData(0, 0, 5, 1.0)]
        public void Supply_fraction_is_supplies_times_soldiers_per_supply_over_ranged_troops(int items, int ranged, double perItem, double expected)
        {
            Assert.Equal(expected, AmmoSupply.SupplyFraction(items, ranged, perItem), 9);
        }

        [Fact]
        public void Carried_fraction_respects_the_minimum()
        {
            Assert.Equal(0.25, AmmoSupply.CarriedFraction(0, 40, 5, 25), 9);
            Assert.Equal(0.5, AmmoSupply.CarriedFraction(4, 40, 5, 25), 9);
            Assert.Equal(0.0, AmmoSupply.CarriedFraction(0, 40, 5, 0), 9);
        }

        [Theory]
        [InlineData(30, 1.0, 30)]
        [InlineData(30, 0.5, 15)]
        [InlineData(30, 0.25, 8)] // 7.5 rounds away from zero
        [InlineData(30, 0.0, 0)]
        [InlineData(1, 0.4, 0)]
        [InlineData(1, 0.5, 1)]
        [InlineData(24, 1.5, 24)] // never more than the full slot
        [InlineData(0, 0.5, 0)]
        public void Ammo_in_a_slot_scales_with_the_carried_fraction(int full, double fraction, int expected)
        {
            Assert.Equal(expected, AmmoSupply.ScaleAmmo(full, fraction));
        }

        [Fact]
        public void Supplies_needed_rounds_up()
        {
            Assert.Equal(10, AmmoSupply.SuppliesNeeded(50, 5, 100));
            Assert.Equal(11, AmmoSupply.SuppliesNeeded(51, 5, 100));
            Assert.Equal(5, AmmoSupply.SuppliesNeeded(50, 5, 50));
            Assert.Equal(0, AmmoSupply.SuppliesNeeded(0, 5, 100));
            Assert.Equal(0, AmmoSupply.SuppliesNeeded(50, 5, 0));
            // Exactly enough supplies give exactly 100 %.
            Assert.Equal(1.0, AmmoSupply.SupplyFraction(AmmoSupply.SuppliesNeeded(37, 5, 100), 37, 5), 9);
        }

        [Fact]
        public void Estimated_use_never_exceeds_the_stock()
        {
            // With five soldiers per supply: 100 archers fully supplied by 20 supplies fire 60 % of their loads: 12 supplies' worth.
            var carried = AmmoSupply.SupplyFraction(20, 100, 5);
            var spent = AmmoSupply.SuppliesSpent(AmmoSupply.EstimateLoadsSpent(100, carried, 60), 5);
            Assert.Equal(12.0, spent, 9);

            // Half supplied (10 supplies): they carry half and fire 60 % of that: 6 supplies' worth.
            carried = AmmoSupply.SupplyFraction(10, 100, 5);
            Assert.Equal(6.0, AmmoSupply.SuppliesSpent(AmmoSupply.EstimateLoadsSpent(100, carried, 60), 5), 9);

            // Even firing everything cannot use more supplies than the party has.
            for (var items = 0; items <= 40; items++)
            {
                var f = AmmoSupply.SupplyFraction(items, 100, 5);
                Assert.True(AmmoSupply.SuppliesSpent(AmmoSupply.EstimateLoadsSpent(100, f, 100), 5) <= items + 1e-9);
            }
        }

        [Fact]
        public void Measured_use_per_agent_counts_shots_not_pickups()
        {
            Assert.Equal(0.5, AmmoSupply.LoadsSpentByAgent(30, 15, 30), 9);
            Assert.Equal(1.0, AmmoSupply.LoadsSpentByAgent(30, 0, 30), 9);
            Assert.Equal(0.0, AmmoSupply.LoadsSpentByAgent(15, 20, 30), 9); // picked up arrows
            Assert.Equal(0.25, AmmoSupply.LoadsSpentByAgent(15, 7, 32), 9); // half-supplied archer fired 8 of 32
            Assert.Equal(0.0, AmmoSupply.LoadsSpentByAgent(10, 0, 0), 9);
        }

        [Fact]
        public void Winners_recover_part_of_what_they_fired_losers_nothing()
        {
            var recovery = SettingsValues.Defaults().Get(K.AmmoWinRecoveryPercent);
            Assert.Equal(50, recovery, 9);
            Assert.Equal(6.0, AmmoSupply.NetSuppliesConsumed(12, true, recovery), 9);
            Assert.Equal(12.0, AmmoSupply.NetSuppliesConsumed(12, false, recovery), 9); // lost or retreated
            Assert.Equal(0.0, AmmoSupply.NetSuppliesConsumed(12, true, 100), 9);
            Assert.Equal(12.0, AmmoSupply.NetSuppliesConsumed(12, true, 0), 9);
        }

        [Fact]
        public void Supplies_to_remove_is_capped_by_the_stock_and_deterministic()
        {
            Assert.Equal(6, AmmoSupply.SuppliesToRemove(20, 12, true, 50, 123));
            Assert.Equal(12, AmmoSupply.SuppliesToRemove(20, 12, false, 50, 123));
            Assert.Equal(3, AmmoSupply.SuppliesToRemove(3, 12, false, 50, 123));
            Assert.Equal(0, AmmoSupply.SuppliesToRemove(0, 12, false, 50, 123));
            Assert.Equal(AmmoSupply.SuppliesToRemove(20, 7.3, false, 50, 99), AmmoSupply.SuppliesToRemove(20, 7.3, false, 50, 99));
        }

        [Fact]
        public void Stochastic_rounding_stays_between_floor_and_ceiling_and_averages_out()
        {
            var total = 0;
            const int n = 10000;
            for (uint h = 0; h < n; h++)
            {
                var r = AmmoSupply.RoundStochastic(2.3, h * 2654435761u);
                Assert.InRange(r, 2, 3);
                total += r;
            }

            Assert.InRange(total / (double)n, 2.25, 2.35);
            Assert.Equal(4, AmmoSupply.RoundStochastic(4.0, 12345));
            Assert.Equal(0, AmmoSupply.RoundStochastic(-1, 12345));
        }

        [Fact]
        public void Towns_restock_up_to_their_stock()
        {
            Assert.Equal(5, AmmoSupply.TownRestock(0, 25, 5));
            Assert.Equal(3, AmmoSupply.TownRestock(22, 25, 5));
            Assert.Equal(0, AmmoSupply.TownRestock(25, 25, 5));
            Assert.Equal(0, AmmoSupply.TownRestock(40, 25, 5));
            Assert.Equal(0, AmmoSupply.TownRestock(0, 25, 0));
        }

        [Fact]
        public void Ai_buys_what_it_needs_and_can_afford()
        {
            Assert.Equal(10, AmmoSupply.SuppliesToBuy(0, 10, 25, 100000, 20, 1000));
            Assert.Equal(4, AmmoSupply.SuppliesToBuy(6, 10, 25, 100000, 20, 1000));
            Assert.Equal(3, AmmoSupply.SuppliesToBuy(0, 10, 3, 100000, 20, 1000)); // market stock
            Assert.Equal(5, AmmoSupply.SuppliesToBuy(0, 10, 25, 1100, 20, 1000)); // only 100 spare gold
            Assert.Equal(0, AmmoSupply.SuppliesToBuy(0, 10, 25, 900, 20, 1000));
            Assert.Equal(0, AmmoSupply.SuppliesToBuy(12, 10, 25, 100000, 20, 1000));
        }
    }
}
