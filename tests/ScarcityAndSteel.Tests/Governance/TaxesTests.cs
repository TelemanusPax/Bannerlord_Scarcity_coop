using ScarcityAndSteel.Core.Governance;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Governance
{
    public class TaxesTests
    {
        [Theory]
        [InlineData(123, 120)]
        [InlineData(125, 130)]
        [InlineData(-5, 0)]
        [InlineData(250, 200)]
        [InlineData(double.NaN, 100)]
        [InlineData(0, 0)]
        [InlineData(200, 200)]
        public void Rates_snap_to_steps_within_range(double input, int expected)
            => Assert.Equal(expected, TaxRates.Normalize(input, 200, 10));

        [Fact]
        public void A_top_that_is_not_a_step_rounds_down_to_one()
        {
            Assert.Equal(200, TaxRates.Normalize(205, 205, 10));
            Assert.Equal(7, TaxRates.Normalize(7.4, 200, 1));
            Assert.Equal(9, TaxRates.Normalize(9, 200, 0)); // a step below 1 counts as 1
        }

        [Fact]
        public void Rates_parse_only_numbers()
        {
            Assert.True(TaxRates.TryParse(" 120 ", out var v));
            Assert.Equal(120, v);
            Assert.True(TaxRates.TryParse("1.5e2", out v));
            Assert.Equal(150, v);
            Assert.False(TaxRates.TryParse("lots", out _));
            Assert.False(TaxRates.TryParse("", out _));
            Assert.False(TaxRates.TryParse(null, out _));
            Assert.False(TaxRates.TryParse("NaN", out _));
            Assert.False(TaxRates.TryParse("Infinity", out _));
        }

        [Fact]
        public void Defaults_match_the_settings_catalogue()
        {
            var d = SettingsValues.Defaults();
            var ai = new AiTaxParams();
            Assert.Equal(d.Get(K.GovTaxAiLowApproval), ai.LowApproval, 6);
            Assert.Equal(d.Get(K.GovTaxAiHighApproval), ai.HighApproval, 6);
            Assert.Equal(d.Get(K.GovTaxAiLowRate), ai.LowRate);
            Assert.Equal(d.Get(K.GovTaxAiHighRate), ai.HighRate);
            Assert.Equal(d.Get(K.GovTaxDefaultRate), ai.Normal);
            Assert.Equal(d.Get(K.GovTaxStep), ai.Step);
            Assert.Equal(d.Get(K.GovTaxMaxRate), ai.Max);
            Assert.Equal(100, d.Get(K.GovTaxDefaultRate));
            Assert.Equal(200, d.Get(K.GovTaxMaxRate));
            Assert.Equal(10, d.Get(K.GovTaxStep));
            Assert.Equal(3, d.Get(K.GovNobleTaxDefault));
            Assert.Equal(10, d.Get(K.GovNobleTaxMax));
            Assert.Equal(30, d.Get(K.GovRebellionUnrestLine));
            Assert.Equal(15, d.Get(K.GovRebellionLine));
            Assert.Equal(14, d.Get(K.GovRebellionDays));
        }

        [Theory]
        [InlineData(100, 50, false, 100)] // steady: stays
        [InlineData(100, 30, false, 90)] // unhappy: one step down
        [InlineData(100, 50, true, 90)] // food short: one step down
        [InlineData(100, 80, true, 90)] // happy but food short: down
        [InlineData(100, 80, false, 110)] // happy and fed: up
        [InlineData(130, 80, false, 130)] // at the high rate: stays
        [InlineData(130, 50, false, 130)] // a raised rate is kept in the middle band
        [InlineData(60, 50, false, 70)] // relief ends: back up toward normal
        [InlineData(60, 20, false, 60)] // at the relief rate: stays
        [InlineData(200, 20, false, 190)] // far above: one step at a time
        public void Ai_moves_one_step_a_day(int current, double approval, bool foodShort, int expected)
            => Assert.Equal(expected, AiTax.Next(current, approval, foodShort, new AiTaxParams()));

        [Fact]
        public void Ai_settles_and_stops()
        {
            var p = new AiTaxParams();
            var rate = 100;
            for (var i = 0; i < 30; i++) rate = AiTax.Next(rate, 20, false, p);
            Assert.Equal(60, rate);
            for (var i = 0; i < 30; i++) rate = AiTax.Next(rate, 90, false, p);
            Assert.Equal(130, rate);
            for (var i = 0; i < 30; i++) rate = AiTax.Next(rate, 50, false, p);
            Assert.Equal(130, rate);
        }

        [Fact]
        public void Hearth_growth_changes_mildly_and_never_turns_decline_worse()
        {
            Assert.Equal(0, HearthTax.Delta(100, 4, 0.25, 0.10), 6);
            Assert.Equal(-1, HearthTax.Delta(200, 4, 0.25, 0.10), 6);
            Assert.Equal(-0.5, HearthTax.Delta(150, 4, 0.25, 0.10), 6);
            Assert.Equal(0.4, HearthTax.Delta(0, 4, 0.25, 0.10), 6);
            Assert.Equal(0.2, HearthTax.Delta(50, 4, 0.25, 0.10), 6);
            Assert.Equal(0, HearthTax.Delta(200, -1, 0.25, 0.10), 6);
            Assert.Equal(0, HearthTax.Delta(0, 0, 0.25, 0.10), 6);
            Assert.Equal(-4, HearthTax.Delta(300, 4, 0.9, 0.10), 6); // capped at the whole growth
        }

        [Theory]
        [InlineData(3, 1000, 30)]
        [InlineData(3, 33, 0)]
        [InlineData(3, 34, 1)]
        [InlineData(0, 1000, 0)]
        [InlineData(3, -100, 0)]
        [InlineData(3, 0, 0)]
        [InlineData(10, 12345.6, 1234)]
        [InlineData(3, double.NaN, 0)]
        public void Noble_tax_is_a_share_of_positive_income_rounded_down(int rate, double income, int expected)
            => Assert.Equal(expected, NobleTax.Charge(rate, income));

        [Fact]
        public void Noble_rates_normalize_to_whole_percent_within_range()
        {
            Assert.Equal(5, NobleTax.Normalize(4.6, 10));
            Assert.Equal(0, NobleTax.Normalize(-1, 10));
            Assert.Equal(10, NobleTax.Normalize(11, 10));
            Assert.Equal(0, NobleTax.Normalize(double.NaN, 10));
        }

        [Fact]
        public void Rebellion_clock_counts_consecutive_days_at_or_below_the_line()
        {
            var days = 0;
            days = RebellionClock.Next(days, 14, 15);
            days = RebellionClock.Next(days, 15, 15);
            Assert.Equal(2, days);
            Assert.False(RebellionClock.Allows(days, 14));
            Assert.Equal(12, RebellionClock.DaysLeft(days, 14));
            for (var i = 0; i < 12; i++) days = RebellionClock.Next(days, 10, 15);
            Assert.Equal(14, days);
            Assert.True(RebellionClock.Allows(days, 14));
            Assert.Equal(0, RebellionClock.DaysLeft(days, 14));
            Assert.Equal(0, RebellionClock.Next(days, 15.5, 15));
            Assert.True(RebellionClock.Allows(0, 0));
            Assert.Equal(RebellionClock.MaxDays, RebellionClock.Next(RebellionClock.MaxDays, 0, 15));
        }
    }
}
