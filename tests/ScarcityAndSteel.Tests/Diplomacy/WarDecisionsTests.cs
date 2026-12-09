using System.Collections.Generic;
using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Diplomacy
{
    public class WarDecisionsTests
    {
        private static readonly WarTuning Defaults = WarTuning.From(SettingsValues.Defaults());

        private static WarTuning With(string key, double value) => WarTuning.From(SettingsValues.Defaults().With(key, value));

        private static WarRecord War()
        {
            var w = new WarRecord("vlandia", "sturgia", 0, "CausedByKingdomDecision") { ClaimsChosen = true };
            w.Claims.Add(new WarClaim("vlandia", "s1", ClaimKind.War, "sturgia"));
            w.Claims.Add(new WarClaim("vlandia", "s2", ClaimKind.War, "sturgia"));
            w.Claims.Add(new WarClaim("sturgia", "v1", ClaimKind.Counter, "vlandia"));
            return w;
        }

        private static ClaimTally Tally(int total, int open, int taken, int openDeclared) =>
            new ClaimTally { Total = total, Open = open, Taken = taken, OpenDeclared = openDeclared };

        [Fact]
        public void Tally_counts_one_sides_claims_against_the_current_owners()
        {
            var owners = new Dictionary<string, string> { ["s1"] = "vlandia", ["s2"] = "sturgia", ["v1"] = "vlandia" };
            var attacker = WarDecisions.Tally("vlandia", "sturgia", War(), null, id => owners[id]);
            Assert.Equal(2, attacker.Total);
            Assert.Equal(1, attacker.Taken);
            Assert.Equal(1, attacker.Open);
            Assert.Equal(1, attacker.OpenDeclared);

            var defender = WarDecisions.Tally("sturgia", "vlandia", War(), null, id => owners[id]);
            Assert.Equal(1, defender.Total);
            Assert.Equal(1, defender.Open);
            Assert.Equal(0, defender.OpenDeclared);
        }

        [Fact]
        public void Tally_leaves_out_towns_a_third_realm_holds()
        {
            var attacker = WarDecisions.Tally("vlandia", "sturgia", War(), null, id => "battania");
            Assert.Equal(2, attacker.Total);
            Assert.Equal(0, attacker.Open);
            Assert.Equal(0, attacker.Taken);
        }

        [Fact]
        public void Tally_adds_reunify_claims_once()
        {
            var w = new WarRecord("empire", "empire_s", 0, "x") { ClaimsChosen = true };
            w.Claims.Add(new WarClaim("empire", "t1", ClaimKind.War, "empire_s"));
            var tally = WarDecisions.Tally("empire", "empire_s", w, new[] { "t1", "t2", "t3" }, id => "empire_s");
            Assert.Equal(3, tally.Total);
            Assert.Equal(3, tally.Open);
            Assert.Equal(1, tally.OpenDeclared);

            var noWar = WarDecisions.Tally("empire", "empire_s", null, new[] { "t1" }, id => "empire_s");
            Assert.Equal(1, noWar.Total);
            Assert.Equal(0, noWar.OpenDeclared);
        }

        [Fact]
        public void Tally_ignores_a_war_between_other_kingdoms()
        {
            var tally = WarDecisions.Tally("vlandia", "battania", War(), null, id => "sturgia");
            Assert.Equal(0, tally.Total);
        }

        [Fact]
        public void Exhausted_kingdoms_seek_peace_and_fresh_ones_fight_on()
        {
            var none = default(ClaimTally);
            Assert.Equal(-1f, WarDecisions.PeaceBias(0f, none, Defaults), 3);
            Assert.Equal(-0.5f, WarDecisions.PeaceBias(30f, none, Defaults), 3);
            Assert.Equal(2f, WarDecisions.PeaceBias(60f, none, Defaults), 3);
            Assert.Equal(3f, WarDecisions.PeaceBias(80f, none, Defaults), 3);
            Assert.Equal(4f, WarDecisions.PeaceBias(100f, none, Defaults), 3);
        }

        [Fact]
        public void Untaken_claims_hold_a_kingdom_in_the_war_and_taken_ones_let_it_go()
        {
            Assert.Equal(-1.5f, WarDecisions.PeaceBias(30f, Tally(2, 2, 0, 2), Defaults), 3);
            Assert.Equal(-0.5f, WarDecisions.PeaceBias(30f, Tally(2, 1, 1, 1), Defaults), 3);
            Assert.Equal(0.5f, WarDecisions.PeaceBias(30f, Tally(2, 0, 2, 0), Defaults), 3);
        }

        [Fact]
        public void Peace_bias_is_zero_when_the_ai_part_is_off()
        {
            Assert.Equal(0f, WarDecisions.PeaceBias(90f, Tally(2, 2, 0, 2), With(K.WarAi, 0)));
            Assert.Equal(0f, WarDecisions.PeaceBias(90f, Tally(2, 2, 0, 2), null));
        }

        [Fact]
        public void Without_exhaustion_only_claims_bend_peace()
        {
            var t = With(K.WarExhaustion, 0);
            Assert.Equal(0f, WarDecisions.PeaceBias(90f, default, t));
            Assert.Equal(-1f, WarDecisions.PeaceBias(0f, Tally(1, 1, 0, 1), t), 3);
        }

        [Fact]
        public void Empire_kingdoms_make_no_peace_until_one_is_badly_exhausted()
        {
            var none = default(ClaimTally);
            Assert.True(WarDecisions.RefusesPeace(true, 65f, 20f, none, Defaults));
            Assert.True(WarDecisions.RefusesPeace(true, 20f, 69f, none, Defaults));
            Assert.False(WarDecisions.RefusesPeace(true, 70f, 20f, none, Defaults));
            Assert.False(WarDecisions.RefusesPeace(true, 20f, 75f, none, Defaults));
            Assert.False(WarDecisions.RefusesPeace(false, 20f, 20f, none, Defaults));
            Assert.False(WarDecisions.RefusesPeace(true, 20f, 20f, none, With(K.WarReunify, 0)));
        }

        [Fact]
        public void An_attacker_with_untaken_claims_refuses_peace_until_exhausted()
        {
            Assert.True(WarDecisions.RefusesPeace(false, 79f, 40f, Tally(2, 1, 1, 1), Defaults));
            Assert.False(WarDecisions.RefusesPeace(false, 79f, 60f, Tally(2, 1, 1, 1), Defaults));
            Assert.False(WarDecisions.RefusesPeace(false, 79f, 40f, Tally(2, 0, 2, 0), Defaults));
            // Counter-claims don't hold a defender in the war.
            Assert.False(WarDecisions.RefusesPeace(false, 79f, 10f, Tally(1, 1, 0, 0), Defaults));
            Assert.False(WarDecisions.RefusesPeace(false, 79f, 40f, Tally(2, 1, 1, 1), With(K.WarClaims, 0)));
        }

        [Fact]
        public void A_beaten_enemy_gets_peace_even_with_claims_untaken()
        {
            // The 90-day soak: a fresh attacker with an untaken claim held a 94-exhaustion enemy in the war for
            // two months while taking nothing more.
            Assert.False(WarDecisions.RefusesPeace(false, 80f, 0f, Tally(2, 1, 1, 1), Defaults));
            Assert.False(WarDecisions.RefusesPeace(false, 94f, 0f, Tally(2, 1, 1, 1), Defaults));
            Assert.True(WarDecisions.RefusesPeace(false, 94f, 0f, Tally(2, 1, 1, 1), With(K.WarAiSurrenderAt, 100)));
            // Two empire kingdoms: the imperial line (70) lets the peace through, the claims hold it to 80.
            Assert.True(WarDecisions.RefusesPeace(true, 75f, 0f, Tally(2, 1, 1, 1), Defaults));
            Assert.False(WarDecisions.RefusesPeace(true, 85f, 0f, Tally(2, 1, 1, 1), Defaults));
        }

        [Fact]
        public void Refusals_need_exhaustion_and_the_ai_part()
        {
            Assert.False(WarDecisions.RefusesPeace(true, 0f, 0f, Tally(2, 2, 0, 2), With(K.WarExhaustion, 0)));
            Assert.False(WarDecisions.RefusesPeace(true, 0f, 0f, Tally(2, 2, 0, 2), With(K.WarAi, 0)));
            Assert.False(WarDecisions.RefusesPeace(true, 0f, 0f, Tally(2, 2, 0, 2), null));
        }

        [Fact]
        public void Empire_kingdoms_want_war_again_once_rested()
        {
            Assert.Equal(3f - 0.1f, WarDecisions.WarBias(true, 10f, 0f, Defaults), 3);
            Assert.Equal(-0.5f, WarDecisions.WarBias(true, 50f, 0f, Defaults), 3);
            Assert.Equal(0f, WarDecisions.WarBias(false, 0f, 0f, Defaults), 3);
        }

        [Fact]
        public void An_empire_kingdom_worn_out_by_another_war_wants_no_new_imperial_war()
        {
            Assert.True(WarDecisions.WantsImperialWar(true, 0f, 59f, Defaults));
            Assert.False(WarDecisions.WantsImperialWar(true, 0f, 60f, Defaults));
            Assert.False(WarDecisions.WantsImperialWar(true, 30f, 0f, Defaults));
            Assert.False(WarDecisions.WantsImperialWar(false, 0f, 0f, Defaults));
            Assert.Equal(-0.6f, WarDecisions.WarBias(true, 0f, 60f, Defaults), 3);
        }

        [Fact]
        public void A_wanted_imperial_war_sets_the_games_objections_aside()
        {
            // The 15-day soak: each empire kingdom, already at war abroad, scored -0.7M to -1.5M for war on another
            // against a threshold of about 0.3M, so +3 thresholds never got a war proposed.
            const float unit = 300000f;
            Assert.Equal(2.9f * unit, WarDecisions.WarScore(-1500000f, unit, true, 0f, 10f, Defaults), 0);
            Assert.Equal(200000f + 2.9f * unit, WarDecisions.WarScore(200000f, unit, true, 0f, 10f, Defaults), 0);
            // Not wanted (worn out, or not an imperial pair): the game's score plus the bias.
            Assert.Equal(-1500000f - 0.7f * unit, WarDecisions.WarScore(-1500000f, unit, true, 0f, 70f, Defaults), 0);
            Assert.Equal(-1500000f - 0.1f * unit, WarDecisions.WarScore(-1500000f, unit, false, 0f, 10f, Defaults), 0);
        }

        [Fact]
        public void A_winner_accepts_peace_once_its_goals_are_met_or_the_enemy_is_beaten()
        {
            // The full-build 90-day soak: Aserai held both its claims and two more towns, the southern Empire was at
            // 100 exhaustion, and the game's consent test kept them at war.
            Assert.True(WarDecisions.AcceptsPeace(false, 100f, 0f, Tally(2, 0, 2, 0), Defaults));
            Assert.True(WarDecisions.AcceptsPeace(false, 10f, 0f, Tally(2, 0, 1, 0), Defaults));
            // Goals not met: only a beaten proposer (80) or the accepter's own exhaustion (60) brings acceptance.
            Assert.False(WarDecisions.AcceptsPeace(false, 70f, 0f, Tally(2, 1, 1, 1), Defaults));
            Assert.True(WarDecisions.AcceptsPeace(false, 80f, 0f, Tally(2, 1, 1, 1), Defaults));
            Assert.True(WarDecisions.AcceptsPeace(false, 10f, 60f, Tally(2, 1, 1, 1), Defaults));
            // A claim nobody took (held by a third realm) is no goal met.
            Assert.False(WarDecisions.AcceptsPeace(false, 10f, 0f, Tally(1, 0, 0, 0), Defaults));
            // Two empire kingdoms: no acceptance while both are below the imperial line.
            Assert.False(WarDecisions.AcceptsPeace(true, 65f, 20f, Tally(3, 3, 0, 0), Defaults));
            Assert.True(WarDecisions.AcceptsPeace(true, 85f, 20f, Tally(3, 3, 0, 0), Defaults));
            Assert.False(WarDecisions.AcceptsPeace(false, 100f, 0f, Tally(2, 0, 2, 0), With(K.WarAi, 0)));
        }

        [Fact]
        public void An_exhausted_kingdom_proposes_peace_whatever_the_game_thinks()
        {
            const float unit = 300000f;
            var none = default(ClaimTally);
            Assert.Equal(2f * unit, WarDecisions.PeaceScore(-900000f, unit, 60f, none, Defaults), 0);
            Assert.Equal(-900000f - unit / 60f, WarDecisions.PeaceScore(-900000f, unit, 59f, none, Defaults), 0);
            Assert.Equal(100000f + 2f * unit, WarDecisions.PeaceScore(100000f, unit, 60f, none, Defaults), 0);
            // Untaken claims hold it back by up to a threshold: from 65 an attacker with none taken still proposes.
            Assert.True(WarDecisions.PeaceScore(-900000f, unit, 65f, Tally(2, 2, 0, 2), Defaults) > unit);
            Assert.False(WarDecisions.SeeksPeace(90f, With(K.WarExhaustion, 0)));
        }

        [Fact]
        public void Exhaustion_holds_any_kingdom_back_from_new_wars()
        {
            Assert.Equal(-0.8f, WarDecisions.WarBias(false, 20f, 80f, Defaults), 3);
            Assert.Equal(-0.4f, WarDecisions.WarBias(false, 40f, 10f, Defaults), 3);
        }

        [Fact]
        public void Without_exhaustion_empire_kingdoms_always_want_war()
        {
            var t = With(K.WarExhaustion, 0);
            Assert.Equal(3f, WarDecisions.WarBias(true, 90f, 90f, t), 3);
            Assert.Equal(0f, WarDecisions.WarBias(false, 90f, 90f, t), 3);
            Assert.Equal(0f, WarDecisions.WarBias(true, 0f, 0f, With(K.WarAi, 0)));
            Assert.Equal(0f, WarDecisions.WarBias(true, 0f, 0f, With(K.WarReunify, 0)), 3);
        }

        [Fact]
        public void Biases_are_measured_in_the_decision_threshold()
        {
            Assert.Equal(400000f, WarDecisions.Unit(400000f));
            Assert.Equal(WarDecisions.MinUnit, WarDecisions.Unit(0f));
            Assert.Equal(WarDecisions.MinUnit, WarDecisions.Unit(-5f));
            Assert.Equal(WarDecisions.MinUnit, WarDecisions.Unit(float.NaN));
        }

        [Theory]
        [InlineData(0, 1f)]
        [InlineData(1, 0.5f)]
        [InlineData(2, 0f)]
        [InlineData(3, 0f)]
        public void Each_claimed_town_taken_cuts_the_tribute(int taken, float factor)
        {
            Assert.Equal(factor, WarDecisions.TributeFactor(taken, Defaults), 3);
        }

        [Fact]
        public void Tribute_is_untouched_without_war_goals()
        {
            Assert.Equal(1f, WarDecisions.TributeFactor(2, With(K.WarClaims, 0)));
            Assert.Equal(1f, WarDecisions.TributeFactor(2, null));
        }

        [Theory]
        [InlineData(450, 0.5f, 220)]
        [InlineData(450, 1f, 450)]
        [InlineData(450, 0f, 0)]
        [InlineData(0, 0.5f, 0)]
        [InlineData(-40, 0.5f, -40)]
        [InlineData(15, 0.5f, 0)]
        public void Scaled_tribute_rounds_down_to_tens(int tribute, float factor, int expected)
        {
            Assert.Equal(expected, WarDecisions.ScaleTribute(tribute, factor));
        }
    }
}
