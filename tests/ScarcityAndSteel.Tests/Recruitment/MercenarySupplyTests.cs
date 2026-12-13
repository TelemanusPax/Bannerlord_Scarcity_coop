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

        [Fact]
        public void Rarity_one_or_less_is_vanilla()
        {
            Assert.Equal(1.0, MercenarySupply.ChanceForRarity(1), 9);
            Assert.Equal(1.0, MercenarySupply.ChanceForRarity(0.5), 9);
            Assert.Equal(1.0, MercenarySupply.ChanceForRarity(double.NaN), 9);
            Assert.True(MercenarySupply.IsVanilla(MercenarySupply.ChanceForRarity(1), 1));
        }

        [Theory]
        [InlineData(2)]
        [InlineData(5)]
        [InlineData(10)]
        [InlineData(50)]
        public void Chance_gives_a_group_on_one_day_in_rarity(double rarity)
        {
            var chance = MercenarySupply.ChanceForRarity(rarity);
            Assert.InRange(chance, 0, 1);
            Assert.Equal(1 / rarity, MercenarySupply.PresenceShare(chance), 9);
        }

        [Fact]
        public void Rarity_five_is_a_chance_of_about_014()
        {
            // RE43: the user's "5x as rare". (3 - sqrt(9 - 8/5)) / 2 = 0.1399.
            Assert.Equal(0.1399, MercenarySupply.ChanceForRarity(5), 4);
        }

        [Fact]
        public void Simulated_towns_have_a_group_on_a_fifth_of_the_days_at_rarity_five()
        {
            // The game's own rolls (RecruitmentCampaignBehavior.DailyTickTown): every town rolls a fresh group on even
            // days; on odd days a town with a group keeps it (it grows), a town without one rolls. No hires.
            var chance = MercenarySupply.ChanceForRarity(5);
            var rng = new Random(5);
            const int towns = 200, days = 4000;
            var hasGroup = new bool[towns];
            long present = 0;
            for (var day = 0; day < days; day++)
            {
                for (var t = 0; t < towns; t++)
                {
                    if (day % 2 == 0 || !hasGroup[t])
                        hasGroup[t] = MercenarySupply.AdjustCount(20, false, chance, 1, rng.NextDouble(), rng.NextDouble()) > 0;
                    if (hasGroup[t]) present++;
                }
            }

            Assert.InRange(present / (double)(towns * days), 0.19, 0.21);
        }
    }
}
