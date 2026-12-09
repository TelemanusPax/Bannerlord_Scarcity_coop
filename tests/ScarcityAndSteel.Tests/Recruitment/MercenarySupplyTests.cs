using System;
using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class MercenarySupplyTests
    {
        [Fact]
        public void Fresh_group_appears_only_with_the_chance()
        {
            Assert.Equal(0, MercenarySupply.AdjustCount(20, false, 0.25, 0.5, appearRoll: 0.25, roundRoll: 0));
            Assert.Equal(0, MercenarySupply.AdjustCount(20, false, 0.25, 0.5, appearRoll: 0.9, roundRoll: 0));
            Assert.Equal(10, MercenarySupply.AdjustCount(20, false, 0.25, 0.5, appearRoll: 0.1, roundRoll: 0.99));
        }

        [Fact]
        public void Daily_growth_is_only_scaled()
        {
            // The appearance roll doesn't matter for an existing group.
            Assert.Equal(1, MercenarySupply.AdjustCount(2, true, 0.25, 0.5, appearRoll: 0.99, roundRoll: 0.99));
            // 3 * 0.5 = 1.5 rounds to 1 or 2.
            Assert.Equal(2, MercenarySupply.AdjustCount(3, true, 0.25, 0.5, 0.5, roundRoll: 0.4));
            Assert.Equal(1, MercenarySupply.AdjustCount(3, true, 0.25, 0.5, 0.5, roundRoll: 0.6));
        }

        [Fact]
        public void Vanilla_values_leave_the_supply_untouched()
        {
            // Imp #3 defaults: vanilla chance and size, so the patch draws no random numbers at all.
            Assert.True(MercenarySupply.IsVanilla(1.0, 1.0));
            Assert.False(MercenarySupply.IsVanilla(0.25, 1.0));
            Assert.False(MercenarySupply.IsVanilla(1.0, 0.5));
            Assert.False(MercenarySupply.IsVanilla(1.0, 2.0));
            for (var roll = 0.0; roll < 1.0; roll += 0.125)
            {
                Assert.Equal(17, MercenarySupply.AdjustCount(17, false, 1.0, 1.0, roll, roll));
                Assert.Equal(2, MercenarySupply.AdjustCount(2, true, 1.0, 1.0, roll, roll));
            }
        }

        [Fact]
        public void Size_above_one_enlarges_groups()
        {
            Assert.Equal(40, MercenarySupply.AdjustCount(20, false, 1.0, 2.0, 0.5, 0.5));
            Assert.Equal(5, MercenarySupply.AdjustCount(3, true, 1.0, 1.5, 0.5, roundRoll: 0.4)); // 4.5 -> 5
        }

        [Fact]
        public void Nothing_changes_when_vanilla_adds_nothing()
        {
            Assert.Equal(0, MercenarySupply.AdjustCount(0, false, 1, 1, 0, 0));
            Assert.Equal(-3, MercenarySupply.AdjustCount(-3, true, 1, 1, 0, 0));
        }

        [Fact]
        public void Randomised_rounding_keeps_the_expected_value()
        {
            var rng = new Random(7);
            double sum = 0;
            const int n = 20000;
            for (var i = 0; i < n; i++) sum += MercenarySupply.RoundRandomized(2.3, rng.NextDouble());
            Assert.Equal(2.3, sum / n, 1);
            Assert.Equal(0, MercenarySupply.RoundRandomized(-1, 0));
        }

        [Fact]
        public void Long_run_stock_is_much_rarer_than_vanilla()
        {
            // Expected size of a fresh tier-1 group: vanilla always ~ 12..30; with x0.25 chance and x0.5 size it is
            // an eighth of that on average.
            var rng = new Random(11);
            double vanilla = 0, modded = 0;
            for (var i = 0; i < 20000; i++)
            {
                var count = 12 + (int)(rng.NextDouble() * rng.NextDouble() * 18);
                vanilla += count;
                modded += MercenarySupply.AdjustCount(count, false, 0.25, 0.5, rng.NextDouble(), rng.NextDouble());
            }
            Assert.InRange(modded / vanilla, 0.11, 0.14);
        }
    }
}
