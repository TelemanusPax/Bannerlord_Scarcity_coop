using ScarcityAndSteel.Core.Governance;
using Xunit;

namespace ScarcityAndSteel.Tests.Governance
{
    public class GovStateTests
    {
        private static GovState Sample()
        {
            var s = new GovState();
            s.SetTaxRate("town_V1", 120, 100);
            s.SetTaxRate("village_V1_2", 40, 100);
            s.SetNobleRate("empire", 5);
            s.SetDays("town_V1", 3);
            s.AddToLedger("empire", 412);
            return s;
        }

        [Fact]
        public void Rates_equal_to_the_default_are_not_stored()
        {
            var s = new GovState();
            s.SetTaxRate("town_V1", 120, 100);
            Assert.Equal(120, s.TaxRate("town_V1", 100));
            s.SetTaxRate("town_V1", 100, 100);
            Assert.Empty(s.TaxRates);
            Assert.Equal(90, s.TaxRate("town_V1", 90)); // follows a changed default
            Assert.Equal(100, s.TaxRate(null, 100));
        }

        [Fact]
        public void Noble_rates_remember_whether_a_ruler_decreed_one()
        {
            var s = new GovState();
            Assert.False(s.HasNobleRate("empire"));
            Assert.Equal(3, s.NobleRate("empire", 3));
            s.SetNobleRate("empire", 3);
            Assert.True(s.HasNobleRate("empire"));
            s.SetNobleRate("empire", 0);
            Assert.Equal(0, s.NobleRate("empire", 3));
        }

        [Fact]
        public void Ledger_adds_up_and_is_emptied_when_taken()
        {
            var s = new GovState();
            s.AddToLedger("empire", 30);
            s.AddToLedger("empire", 12);
            s.AddToLedger("empire", 0);
            s.AddToLedger("empire", -5);
            s.AddToLedger("sturgia", 7);
            Assert.Equal(42, s.Owed("empire"));
            Assert.Equal(42, s.TakeFromLedger("empire"));
            Assert.Equal(0, s.TakeFromLedger("empire"));
            Assert.Equal(7, s.Owed("sturgia"));
            s.AddToLedger("big", int.MaxValue);
            s.AddToLedger("big", 5);
            Assert.Equal(int.MaxValue, s.Owed("big"));
        }

        [Fact]
        public void Days_of_zero_are_forgotten()
        {
            var s = new GovState();
            s.SetDays("town_V1", 4);
            Assert.Equal(4, s.Days("town_V1"));
            s.SetDays("town_V1", 0);
            Assert.Empty(s.DaysBelow);
            Assert.Equal(0, s.Days("nowhere"));
        }

        [Fact]
        public void Save_text_round_trips()
        {
            var s = Sample();
            var text = GovSerializer.Write(s);
            Assert.StartsWith(GovSerializer.Header + "\n", text);
            var back = GovSerializer.Read(text, out var problem);
            Assert.Null(problem);
            Assert.NotNull(back);
            Assert.Equal(s.Fingerprint(), back.Fingerprint());
            Assert.Equal(120, back.TaxRate("town_V1", 100));
            Assert.Equal(40, back.TaxRate("village_V1_2", 100));
            Assert.Equal(5, back.NobleRate("empire", 3));
            Assert.Equal(3, back.Days("town_V1"));
            Assert.Equal(412, back.Owed("empire"));
            Assert.Equal(text, GovSerializer.Write(back)); // stable order
        }

        [Fact]
        public void Fingerprint_changes_with_the_state()
        {
            var a = Sample();
            var b = Sample();
            Assert.Equal(a.Fingerprint(), b.Fingerprint());
            b.SetTaxRate("town_V1", 130, 100);
            Assert.NotEqual(a.Fingerprint(), b.Fingerprint());
            var c = Sample();
            c.AddToLedger("empire", 1);
            Assert.NotEqual(a.Fingerprint(), c.Fingerprint());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("sns_gov 2\nt town_V1 120\n")]
        [InlineData("garbage")]
        public void Missing_or_foreign_text_is_not_read(string text)
        {
            Assert.Null(GovSerializer.Read(text, out var problem));
            Assert.NotNull(problem);
        }

        [Fact]
        public void Bad_lines_are_skipped_and_reported()
        {
            var text = "sns_gov 1\r\nt town_V1 120\nt town_V2\nx town_V3 5\nt town_V4 -10\nn empire five\nd town_V1 2\n\nl empire 0\n";
            var s = GovSerializer.Read(text, out var problem);
            Assert.NotNull(s);
            Assert.Equal(120, s.TaxRate("town_V1", 100));
            Assert.Equal(2, s.Days("town_V1"));
            Assert.Single(s.TaxRates);
            Assert.Empty(s.NobleRates);
            Assert.Empty(s.CrownLedger);
            Assert.Contains("4 unreadable", problem);
        }

        [Fact]
        public void Ids_with_spaces_are_never_written()
        {
            var s = new GovState();
            s.TaxRates["bad id"] = 120;
            s.TaxRates["good_id"] = 80;
            var back = GovSerializer.Read(GovSerializer.Write(s), out var problem);
            Assert.Null(problem);
            Assert.Single(back.TaxRates);
            Assert.True(GovSerializer.ValidId("town_V1"));
            Assert.False(GovSerializer.ValidId("a b"));
            Assert.False(GovSerializer.ValidId(""));
            Assert.False(GovSerializer.ValidId(null));
        }

        [Fact]
        public void State_query_keys_and_answers_parse()
        {
            Assert.Equal("s:town_V1", GovStateText.SettlementKey("town_V1"));
            Assert.Equal("k:empire", GovStateText.KingdomKey("empire"));
            Assert.True(GovStateText.TryParseKey("s:town_V1", out var kind, out var id));
            Assert.Equal('s', kind);
            Assert.Equal("town_V1", id);
            Assert.True(GovStateText.TryParseKey("k:empire", out kind, out id));
            Assert.Equal('k', kind);
            Assert.False(GovStateText.TryParseKey("x:town_V1", out _, out _));
            Assert.False(GovStateText.TryParseKey("s:", out _, out _));
            Assert.False(GovStateText.TryParseKey("s:a b", out _, out _));
            Assert.False(GovStateText.TryParseKey(null, out _, out _));

            var fields = GovStateText.Parse(GovStateText.FormatSettlement(120, 3));
            Assert.Equal(120, fields["rate"]);
            Assert.Equal(3, fields["days"]);
            fields = GovStateText.Parse(GovStateText.FormatKingdom(5, true));
            Assert.Equal(5, fields["noble"]);
            Assert.Equal(1, fields["decreed"]);
            fields = GovStateText.Parse("rate=abc;=4;days=2;junk");
            Assert.False(fields.ContainsKey("rate"));
            Assert.Equal(2, fields["days"]);
            Assert.Empty(GovStateText.Parse(null));
        }
    }
}
