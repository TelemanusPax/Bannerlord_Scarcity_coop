using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Diplomacy
{
    public class WarPanelTests
    {
        private static readonly WarTuning Defaults = WarTuning.From(SettingsValues.Defaults());
        private static readonly string[] Claimants = { "empire", "empire_s", "empire_w" };

        private static WarLedger Ledger()
        {
            var ledger = new WarLedger();
            var w = ledger.Start("vlandia", "sturgia", 0, "x");
            w.ClaimsChosen = true;
            w.Claims.Add(new WarClaim("vlandia", "town_S2", ClaimKind.War, "sturgia"));
            w.Claims.Add(new WarClaim("sturgia", "town_V1", ClaimKind.Counter, "vlandia"));
            w.Claims.Add(new WarClaim("vlandia", "town_S1", ClaimKind.War, "sturgia"));

            var other = ledger.Start("battania", "sturgia", 0, "x");
            other.Claims.Add(new WarClaim("battania", "town_S1", ClaimKind.War, "sturgia"));

            var ended = ledger.Start("aserai", "sturgia", 0, "x");
            ended.Claims.Add(new WarClaim("aserai", "town_S1", ClaimKind.War, "sturgia"));
            ledger.End(ended, 10);
            return ledger;
        }

        [Theory]
        [InlineData(true, ClaimState.Taken, ClaimView.OursTaken, RowTone.Good)]
        [InlineData(true, ClaimState.Held, ClaimView.OursHeldByEnemy, RowTone.Neutral)]
        [InlineData(true, ClaimState.Elsewhere, ClaimView.OursElsewhere, RowTone.Neutral)]
        [InlineData(false, ClaimState.Held, ClaimView.TheirsHeld, RowTone.Good)]
        [InlineData(false, ClaimState.Taken, ClaimView.TheirsLost, RowTone.Bad)]
        [InlineData(false, ClaimState.Elsewhere, ClaimView.TheirsElsewhere, RowTone.Warning)]
        public void Claim_rows_read_from_the_realms_side(bool ours, ClaimState state, ClaimView view, RowTone tone)
        {
            Assert.Equal(view, WarPanel.ViewOf(ours, state));
            Assert.Equal(tone, WarPanel.ToneOf(view));
        }

        [Theory]
        [InlineData(10f, RowTone.Neutral)]
        [InlineData(30f, RowTone.Warning)]
        [InlineData(59f, RowTone.Warning)]
        [InlineData(60f, RowTone.Bad)]
        public void Own_exhaustion_warns_from_half_the_peace_exhaustion(float exhaustion, RowTone tone)
        {
            Assert.Equal(tone, WarPanel.OwnExhaustionTone(exhaustion, Defaults));
        }

        [Fact]
        public void Enemy_exhaustion_is_good_news_once_they_would_seek_peace()
        {
            Assert.Equal(RowTone.Neutral, WarPanel.EnemyExhaustionTone(59f, Defaults));
            Assert.Equal(RowTone.Good, WarPanel.EnemyExhaustionTone(60f, Defaults));
            Assert.Equal(RowTone.Good, WarPanel.EnemyExhaustionTone(60f, null));
        }

        [Fact]
        public void Our_claims_come_first_then_by_kind_and_id()
        {
            var war = Ledger().Active("vlandia", "sturgia");
            var forSturgia = WarPanel.Ordered(war, "sturgia");
            Assert.Equal("town_V1", forSturgia[0].Settlement);
            Assert.Equal("town_S1", forSturgia[1].Settlement);
            Assert.Equal("town_S2", forSturgia[2].Settlement);

            var forVlandia = WarPanel.Ordered(war, "vlandia");
            Assert.Equal("town_S1", forVlandia[0].Settlement);
            Assert.Equal("town_V1", forVlandia[2].Settlement);
            Assert.Empty(WarPanel.Ordered(null, "vlandia"));
        }

        [Fact]
        public void A_town_shows_every_ongoing_claim_on_it()
        {
            var claims = WarPanel.ClaimsOn("town_S1", true, "sturgia", "sturgia", Ledger(), Claimants, true, true);
            Assert.Equal(2, claims.Count);
            Assert.Equal("battania", claims[0].Claimant);
            Assert.Equal("sturgia", claims[0].Enemy);
            Assert.Equal("vlandia", claims[1].Claimant);
            Assert.False(claims[1].Reunify);
        }

        [Fact]
        public void Imperial_towns_show_the_reunify_claims_of_the_claimants_that_do_not_hold_them()
        {
            var claims = WarPanel.ClaimsOn("town_ES1", true, "empire_s", "empire", new WarLedger(), Claimants, true, true);
            Assert.Equal(2, claims.Count);
            Assert.Equal("empire", claims[0].Claimant);
            Assert.Equal("empire_w", claims[1].Claimant);
            Assert.True(claims[0].Reunify);
            Assert.Null(claims[0].Enemy);

            Assert.Empty(WarPanel.ClaimsOn("castle_ES1", false, "empire_s", "empire", null, Claimants, true, true));
            Assert.Empty(WarPanel.ClaimsOn("town_ES1", true, "empire_s", "empire", null, Claimants, true, false));
            Assert.Empty(WarPanel.ClaimsOn("town_V9", true, "vlandia", "vlandia", null, Claimants, true, true));
        }

        [Fact]
        public void War_claims_hide_when_war_goals_are_off()
        {
            Assert.Empty(WarPanel.ClaimsOn("town_S1", true, "sturgia", "sturgia", Ledger(), Claimants, false, true));
            Assert.Empty(WarPanel.ClaimsOn("", true, "sturgia", "sturgia", Ledger(), Claimants, true, true));
        }

        [Fact]
        public void Declared_claims_are_listed_by_id()
        {
            var war = Ledger().Active("vlandia", "sturgia");
            Assert.Equal(new[] { "town_S1", "town_S2" }, WarPanel.ClaimsBy(war, "vlandia", ClaimKind.War));
            Assert.Equal(new[] { "town_V1" }, WarPanel.ClaimsBy(war, "sturgia", ClaimKind.Counter));
            Assert.Empty(WarPanel.ClaimsBy(war, "sturgia", ClaimKind.War));
            Assert.Empty(WarPanel.ClaimsBy(null, "sturgia", ClaimKind.War));
        }

        [Fact]
        public void A_few_new_wars_are_all_told()
        {
            var ledger = new WarLedger();
            var wars = new[] { ledger.Start("a", "b", 1, "x"), ledger.Start("c", "d", 1, "x"), ledger.Start("e", "f", 1, "x") };
            Assert.Equal(wars, WarPanel.Told(wars, null, 3, out var others));
            Assert.Equal(0, others);
        }

        [Fact]
        public void Of_many_new_wars_only_the_realms_own_are_told()
        {
            var ledger = new WarLedger();
            var wars = new[]
            {
                ledger.Start("a", "b", 1, "x"), ledger.Start("c", "d", 1, "x"), ledger.Start("e", "a", 1, "x"), ledger.Start("f", "g", 1, "x"),
            };
            Assert.Equal(new[] { wars[0], wars[2] }, WarPanel.Told(wars, "a", 3, out var others));
            Assert.Equal(2, others);
            Assert.Empty(WarPanel.Told(wars, null, 3, out others));
            Assert.Equal(4, others);
            Assert.Empty(WarPanel.Told(null, "a", 3, out others));
            Assert.Equal(0, others);
        }

        [Fact]
        public void Peace_lists_the_claims_their_claimant_held_at_the_end()
        {
            var war = Ledger().Active("vlandia", "sturgia");
            war.Claims[0].FinalOwner = "vlandia";
            war.Claims[1].FinalOwner = "vlandia";
            war.Claims[2].FinalOwner = "vlandia";
            var taken = WarPanel.TakenAtEnd(war);
            Assert.Equal(2, taken.Count);
            Assert.Equal("town_S1", taken[0].Settlement);
            Assert.Equal("town_S2", taken[1].Settlement);
            Assert.Empty(WarPanel.TakenAtEnd(null));
        }
    }
}
