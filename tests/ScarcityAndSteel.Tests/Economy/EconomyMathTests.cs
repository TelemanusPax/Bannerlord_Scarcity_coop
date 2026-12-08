using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Economy
{
    public class EconomyMathTests
    {
        [Theory]
        [InlineData(100f, 0f, 0.2f)]
        [InlineData(100f, -0.3f, 0.2f)]
        [InlineData(100f, 0.5f, 7f)]
        [InlineData(37f, 0.15f, 7f)]
        [InlineData(250f, -0.5f, 1f)]
        public void Adding_the_scale_addend_multiplies_the_result_exactly(float baseNumber, float factors, float mult)
        {
            var before = EconomyMath.ExplainedResult(baseNumber, factors);
            var after = EconomyMath.ExplainedResult(baseNumber + EconomyMath.ScaleAddend(baseNumber, mult), factors);
            Assert.Equal(before * mult, after, 3);
        }

        [Fact]
        public void A_factor_would_not_have_been_multiplicative()
        {
            // Why Add(base * (m - 1)) and not AddFactor(m - 1): with a -30% perk, AddFactor(-0.8) gives 0 wages.
            var withFactor = EconomyMath.ExplainedResult(100f, -0.3f + (0.2f - 1f));
            Assert.True(withFactor <= 0f);
            var exact = EconomyMath.ExplainedResult(100f + EconomyMath.ScaleAddend(100f, 0.2f), -0.3f);
            Assert.Equal(14f, exact, 3);
        }

        [Fact]
        public void Integer_scaling_rounds_and_saturates()
        {
            Assert.Equal(5000, EconomyMath.ScaleInt(1000, 5));
            Assert.Equal(3, EconomyMath.ScaleInt(5, 0.5));
            Assert.Equal(int.MaxValue, EconomyMath.ScaleInt(int.MaxValue / 2, 5));
            Assert.Equal(0, EconomyMath.ScaleInt(1000, 0));
        }

        [Fact]
        public void Workshop_bonus_is_mult_minus_one_times_the_payout()
        {
            Assert.Equal(1400, EconomyMath.WorkshopBonus(100, 15));
            Assert.Equal(0, EconomyMath.WorkshopBonus(100, 1));
            Assert.Equal(0, EconomyMath.WorkshopBonus(0, 15));
            Assert.Equal(0, EconomyMath.WorkshopBonus(-50, 15));
            // Owner receives vanilla payout + bonus = 15x.
            Assert.Equal(1500, 100 + EconomyMath.WorkshopBonus(100, 15));
        }

        [Theory]
        [InlineData(3)]
        [InlineData(10)]
        public void Escape_time_scales_by_the_multiplier(double mult)
        {
            var p = EscapeMath.VanillaBaseDailyChance;
            var vanillaDays = EscapeMath.ExpectedDays(p);
            var scaledDays = EscapeMath.ExpectedDays(EscapeMath.ScaledDailyChance(p, mult));
            Assert.Equal(vanillaDays * mult, scaledDays, 6);
            Assert.Equal(1 / mult, EscapeMath.PassProbability(mult), 9);
        }

        [Fact]
        public void Escape_multiplier_below_one_keeps_vanilla()
        {
            Assert.Equal(1.0, EscapeMath.PassProbability(1));
            Assert.Equal(1.0, EscapeMath.PassProbability(0.5));
            Assert.True(double.IsPositiveInfinity(EscapeMath.ExpectedDays(0)));
        }

        // The spec multipliers, end to end: catalogue default -> the maths the game models apply.
        private static double Default(string key) => SettingsValues.Defaults().Get(key);

        [Fact]
        public void Lord_ransom_is_five_times_vanilla_by_default()
        {
            Assert.Equal(5 * 1234, EconomyMath.ScaleInt(1234, Default(K.CaptivityRansomMult)));
        }

        [Fact]
        public void Wages_are_a_fifth_and_upgrades_seven_times_vanilla_by_default()
        {
            // Wage and upgrade models add ScaleAddend(base, mult) to the game's ExplainedNumber.
            var wage = 250f;
            Assert.Equal(50f, wage + EconomyMath.ScaleAddend(wage, (float)Default(K.EconomyWageMult)), 3);
            var upgrade = 120f;
            Assert.Equal(840f, upgrade + EconomyMath.ScaleAddend(upgrade, (float)Default(K.EconomyUpgradeMult)), 3);
        }

        [Fact]
        public void Workshop_revenue_is_fifteen_times_vanilla_by_default()
        {
            Assert.Equal(15 * 80, 80 + EconomyMath.WorkshopBonus(80, Default(K.EconomyWorkshopMult)));
        }

        [Fact]
        public void Escape_takes_three_times_longer_in_a_party_and_ten_times_in_a_dungeon_by_default()
        {
            const double vanillaDaily = 0.04;
            var vanillaDays = EscapeMath.ExpectedDays(vanillaDaily);
            Assert.Equal(3 * vanillaDays, EscapeMath.ExpectedDays(EscapeMath.ScaledDailyChance(vanillaDaily, Default(K.CaptivityEscapePartyMult))), 6);
            Assert.Equal(10 * vanillaDays, EscapeMath.ExpectedDays(EscapeMath.ScaledDailyChance(vanillaDaily, Default(K.CaptivityEscapeDungeonMult))), 6);
        }
    }
}
