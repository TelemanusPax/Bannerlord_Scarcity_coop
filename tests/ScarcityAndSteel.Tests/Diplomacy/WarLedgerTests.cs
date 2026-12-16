using ScarcityAndSteel.Core.Diplomacy;
using Xunit;

namespace ScarcityAndSteel.Tests.Diplomacy
{
    public class WarLedgerTests
    {
        private static WarLedger Sample()
        {
            var ledger = new WarLedger();
            var war = ledger.Start("vlandia", "sturgia", 120.5, "CausedByKingdomDecision");
            war.ClaimsChosen = true;
            war.ExhaustionDeclarer = 12.5f;
            war.ExhaustionDefender = 33.25f;
            war.Claims.Add(new WarClaim("vlandia", "town_S1", ClaimKind.War, "sturgia"));
            war.Claims.Add(new WarClaim("vlandia", "town_S2", ClaimKind.War, "sturgia"));
            war.Claims.Add(new WarClaim("sturgia", "town_V1", ClaimKind.Counter, "vlandia"));

            var old = ledger.Start("empire", "empire_w", 10, WarRecord.UnknownOrigin);
            old.ClaimsChosen = true;
            old.Claims.Add(new WarClaim("empire", "town_EW1", ClaimKind.War, "empire_w", "empire"));
            old.Claims.Add(new WarClaim("empire_w", "town_EN1", ClaimKind.War, "empire", "aserai"));
            old.ExhaustionDeclarer = 40f;
            old.ExhaustionDefender = 71f;
            ledger.End(old, 500);
            return ledger;
        }

        [Fact]
        public void Start_returns_the_ongoing_war_of_a_pair_either_way_round()
        {
            var ledger = new WarLedger();
            var a = ledger.Start("vlandia", "sturgia", 1, "x");
            var b = ledger.Start("sturgia", "vlandia", 2, "y");
            Assert.Same(a, b);
            Assert.Same(a, ledger.Active("sturgia", "vlandia"));
            Assert.Equal(1, ledger.ActiveCount);
            Assert.Null(ledger.Active("vlandia", "battania"));
        }

        [Fact]
        public void Ending_a_war_keeps_only_the_latest_ended_war_of_the_pair()
        {
            var ledger = new WarLedger();
            var first = ledger.Start("vlandia", "sturgia", 1, "x");
            ledger.End(first, 100);
            Assert.False(first.IsActive);
            Assert.Same(first, ledger.LastEnded("sturgia", "vlandia"));

            var second = ledger.Start("sturgia", "vlandia", 200, "y");
            Assert.NotSame(first, second);
            Assert.Same(first, ledger.LastEnded("vlandia", "sturgia"));
            ledger.End(second, 300);
            Assert.Same(second, ledger.LastEnded("vlandia", "sturgia"));
            Assert.Single(ledger.Wars);
        }

        [Fact]
        public void A_war_without_end_keeps_that_through_the_text()
        {
            var ledger = new WarLedger();
            ledger.Start("empire_w", "empire_s", 1056, "x").Endless = true;
            ledger.Start("vlandia", "isengard", 720, "x");
            var text = WarLedgerCodec.Write(ledger, 0);
            Assert.Contains("endless", text);
            var read = WarLedgerCodec.Read(text, out _);
            Assert.True(read.Active("empire_s", "empire_w").Endless);
            Assert.False(read.Active("isengard", "vlandia").Endless);
            Assert.Equal(2, read.ActiveCount);
        }

        [Fact]
        public void Calradias_text_never_names_a_war_without_end()
        {
            Assert.DoesNotContain("endless", WarLedgerCodec.Write(Sample(), 0));
        }

        [Fact]
        public void A_war_without_end_that_ended_after_all_is_an_ordinary_ended_war()
        {
            var ledger = new WarLedger();
            var war = ledger.Start("empire_w", "empire_s", 1056, "x");
            war.Endless = true;
            ledger.End(war, 2000);
            Assert.False(war.Endless);
            Assert.DoesNotContain("endless", WarLedgerCodec.Write(ledger, 0));
        }

        [Fact]
        public void An_unknown_tenth_word_is_refused()
        {
            var ledger = new WarLedger();
            ledger.Start("empire_w", "empire_s", 1056, "x").Endless = true;
            var text = WarLedgerCodec.Write(ledger, 0).Replace("endless", "sometimes");
            Assert.Null(WarLedgerCodec.Read(text, out var problem));
            Assert.NotNull(problem);
        }

        [Fact]
        public void A_war_never_ends_before_it_started()
        {
            var ledger = new WarLedger();
            var w = ledger.Start("a", "b", 50, "x");
            ledger.End(w, 10);
            Assert.Equal(50, w.EndHour);
            Assert.False(w.IsActive);
        }

        [Fact]
        public void Claims_report_their_state_against_the_owner()
        {
            var c = new WarClaim("vlandia", "town_S1", ClaimKind.War, "sturgia");
            Assert.Equal(ClaimState.Held, c.StateFor("sturgia"));
            Assert.Equal(ClaimState.Taken, c.StateFor("vlandia"));
            Assert.Equal(ClaimState.Elsewhere, c.StateFor("battania"));
            Assert.Equal(ClaimState.Held, c.StateFor(null));
        }

        [Fact]
        public void Record_helpers_know_both_sides()
        {
            var w = new WarRecord("vlandia", "sturgia", 0, null);
            Assert.False(w.KnownDeclarer);
            Assert.Equal(WarRecord.UnknownOrigin, w.Origin);
            Assert.True(w.Involves("sturgia"));
            Assert.False(w.Involves("battania"));
            Assert.Equal("vlandia", w.OtherSide("sturgia"));
            Assert.Null(w.OtherSide("battania"));
            w.SetExhaustion("sturgia", 44f);
            w.SetExhaustion("battania", 99f);
            Assert.Equal(44f, w.ExhaustionOf("sturgia"));
            Assert.Equal(0f, w.ExhaustionOf("vlandia"));
            Assert.Equal(0f, w.ExhaustionOf("battania"));
        }

        [Fact]
        public void Active_claims_on_a_town_ignore_ended_wars()
        {
            var ledger = Sample();
            Assert.Single(ledger.ActiveClaimsOn("town_S1"));
            Assert.Empty(ledger.ActiveClaimsOn("town_EW1"));
            var claim = ledger.ActiveClaimsOn("town_V1")[0];
            Assert.Same(ledger.Active("vlandia", "sturgia"), ledger.WarOf(claim));
        }

        [Fact]
        public void Codec_round_trips_wars_and_claims()
        {
            var ledger = Sample();
            var text = WarLedgerCodec.Write(ledger);
            Assert.StartsWith(WarLedgerCodec.Header + "\n", text);

            var read = WarLedgerCodec.Read(text, out var problem);
            Assert.Null(problem);
            Assert.NotNull(read);
            Assert.Equal(2, read.Wars.Count);
            Assert.Equal(ledger.Fingerprint(), read.Fingerprint());
            Assert.Equal(text, WarLedgerCodec.Write(read));

            var war = read.Active("sturgia", "vlandia");
            Assert.NotNull(war);
            Assert.Equal("vlandia", war.Declarer);
            Assert.Equal(120.5, war.StartHour);
            Assert.Equal("CausedByKingdomDecision", war.Origin);
            Assert.True(war.ClaimsChosen);
            Assert.Equal(12.5f, war.ExhaustionDeclarer);
            Assert.Equal(33.25f, war.ExhaustionDefender);
            Assert.Equal(3, war.Claims.Count);
            Assert.Equal(ClaimKind.Counter, war.Claims[2].Kind);
            Assert.Null(war.Claims[0].FinalOwner);

            var old = read.LastEnded("empire", "empire_w");
            Assert.NotNull(old);
            Assert.Equal(500, old.EndHour);
            Assert.False(old.KnownDeclarer);
            Assert.Equal("empire", old.Claims[0].FinalOwner);
            Assert.Equal(ClaimState.Elsewhere, old.Claims[1].StateFor(old.Claims[1].FinalOwner));
        }

        [Fact]
        public void Codec_can_leave_out_wars_that_ended_long_ago()
        {
            var ledger = Sample();
            var recent = WarLedgerCodec.Read(WarLedgerCodec.Write(ledger, 400), out _);
            Assert.Equal(2, recent.Wars.Count);
            var activeOnly = WarLedgerCodec.Read(WarLedgerCodec.Write(ledger, 600), out _);
            Assert.Single(activeOnly.Wars);
            Assert.True(activeOnly.Wars[0].IsActive);
            var none = WarLedgerCodec.Read(WarLedgerCodec.Write(ledger, double.PositiveInfinity), out _);
            Assert.Single(none.Wars);
        }

        [Fact]
        public void Codec_reads_an_empty_ledger()
        {
            var read = WarLedgerCodec.Read(WarLedgerCodec.Write(new WarLedger()), out var problem);
            Assert.Null(problem);
            Assert.Empty(read.Wars);
            Assert.Equal(WarLedgerCodec.Header + "\n", WarLedgerCodec.Write(null));
        }

        [Fact]
        public void Codec_skips_ids_it_cannot_write()
        {
            var ledger = new WarLedger();
            ledger.Start("bad id", "sturgia", 1, "x");
            var ok = ledger.Start("vlandia", "sturgia", 1, "x");
            ok.Claims.Add(new WarClaim("vlandia", "town with space", ClaimKind.War, "sturgia"));
            ok.Claims.Add(new WarClaim("vlandia", "town_S1", ClaimKind.War, "sturgia"));
            var read = WarLedgerCodec.Read(WarLedgerCodec.Write(ledger), out var problem);
            Assert.Null(problem);
            Assert.Single(read.Wars);
            Assert.Single(read.Wars[0].Claims);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not a ledger")]
        [InlineData("sns_war 2\n")]
        [InlineData("sns_war 1\nw vlandia sturgia 1 - x 1 0 0\nc battania town_S1 w sturgia -\n")]
        [InlineData("sns_war 1\nw vlandia sturgia 1 - x 1 0 0\nc vlandia town_S1 w vlandia -\n")]
        [InlineData("sns_war 1\nc vlandia town_S1 w sturgia -\n")]
        [InlineData("sns_war 1\nw vlandia vlandia 1 - x 1 0 0\n")]
        [InlineData("sns_war 1\nw vlandia sturgia abc - x 1 0 0\n")]
        [InlineData("sns_war 1\nw vlandia sturgia 1 -5 x 1 0 0\n")]
        [InlineData("sns_war 1\nw vlandia sturgia 1 - x 2 0 0\n")]
        [InlineData("sns_war 1\nw vlandia sturgia 1 - x 1 101 0\n")]
        [InlineData("sns_war 1\nw vlandia sturgia 1 - x 1 0 NaN\n")]
        [InlineData("sns_war 1\nw vlandia sturgia 1 - x 1 0\n")]
        [InlineData("sns_war 1\nc vlandia town_S1 x sturgia -\n")]
        [InlineData("sns_war 1\nzzz\n")]
        public void Codec_rejects_garbled_text(string text)
        {
            Assert.Null(WarLedgerCodec.Read(text, out var problem));
            Assert.False(string.IsNullOrEmpty(problem));
        }

        [Fact]
        public void Codec_keeps_one_ongoing_war_per_pair()
        {
            var text = "sns_war 1\nw vlandia sturgia 1 - x 1 0 0\nw sturgia vlandia 2 - y 1 0 0\nw vlandia sturgia 0 5 z 1 0 0\n";
            var read = WarLedgerCodec.Read(text, out var problem);
            Assert.Null(problem);
            Assert.Equal(2, read.Wars.Count);
            Assert.Equal("x", read.Active("vlandia", "sturgia").Origin);
        }

        [Fact]
        public void Codec_tolerates_windows_line_ends_and_blank_lines()
        {
            var text = "sns_war 1\r\n\r\nw vlandia sturgia 1 - x 1 0 0\r\nc vlandia town_S1 w sturgia -\r\n";
            var read = WarLedgerCodec.Read(text, out var problem);
            Assert.Null(problem);
            Assert.Single(read.Wars[0].Claims);
        }

        [Fact]
        public void Pair_key_ignores_order()
        {
            Assert.Equal(WarLedgerCodec.PairKey("a", "b"), WarLedgerCodec.PairKey("b", "a"));
            Assert.NotEqual(WarLedgerCodec.PairKey("a", "b"), WarLedgerCodec.PairKey("a", "c"));
        }

        [Fact]
        public void Fingerprint_changes_with_the_claims()
        {
            var ledger = Sample();
            var before = ledger.Fingerprint();
            ledger.Active("vlandia", "sturgia").Claims.Add(new WarClaim("vlandia", "town_S3", ClaimKind.War, "sturgia"));
            Assert.NotEqual(before, ledger.Fingerprint());
        }
    }
}
