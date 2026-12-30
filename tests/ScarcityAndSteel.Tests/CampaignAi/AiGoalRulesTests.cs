using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.CampaignAi
{
    public class AiGoalRulesTests
    {
        private static readonly AiTuning Defaults = AiTuning.From(SettingsValues.Defaults());

        // Groups: 0 = us, 1 = enemy, 2 = neutral. war[a * 3 + b].
        private static readonly bool[] War =
        {
            false, true, false,
            true, false, false,
            false, false, false
        };

        private static AiTuning With(string key, double value) => AiTuning.From(SettingsValues.Defaults().With(key, value));

        [Fact]
        public void Defaults_match_the_design()
        {
            Assert.True(Defaults.Goals);
            Assert.True(Defaults.AnyActive);
            Assert.Equal(1.5f, Defaults.ClaimSiegeMult);
            Assert.Equal(1.3f, Defaults.ClaimRaidMult);
            Assert.Equal(1.4f, Defaults.DefendClaimedMult);
            Assert.Equal(1.0f, Defaults.OverextensionDays);
            Assert.Equal(0.6f, Defaults.OverextensionMult);
            Assert.Equal(80f, new AiRanges(Defaults, 80f).Overextension, 3);
        }

        [Fact]
        public void Goals_alone_keep_the_receiver_working()
        {
            var t = AiTuning.From(SettingsValues.Defaults().With(K.AiCohesion, 0).With(K.AiFrontline, 0).With(K.AiSmallParty, 0));
            Assert.False(t.AnyEnabled);
            Assert.True(t.AnyActive);
            Assert.False(AiTuning.From(SettingsValues.Defaults().With(K.AiCohesion, 0).With(K.AiFrontline, 0)
                .With(K.AiSmallParty, 0).With(K.AiGoals, 0)
                .With(K.AiCaution, 0).With(K.AiHelp, 0).With(K.AiMuster, 0).With(K.AiArmies, 0)).AnyActive);
        }

        [Fact]
        public void Claim_bits_cover_64_groups()
        {
            Assert.Equal(1UL, AiGoalRules.Bit(0));
            Assert.Equal(1UL << 63, AiGoalRules.Bit(63));
            Assert.Equal(0UL, AiGoalRules.Bit(64));
            Assert.Equal(0UL, AiGoalRules.Bit(-1));
            var mask = AiGoalRules.Bit(3) | AiGoalRules.Bit(10);
            Assert.True(AiGoalRules.HasClaim(mask, 3));
            Assert.True(AiGoalRules.HasClaim(mask, 10));
            Assert.False(AiGoalRules.HasClaim(mask, 4));
            Assert.False(AiGoalRules.HasClaim(mask, 70));
        }

        [Fact]
        public void An_own_town_is_threatened_only_by_claims_of_an_enemy_at_war()
        {
            Assert.True(AiGoalRules.ClaimedByEnemyOf(AiGoalRules.Bit(1), War, 3, 0));
            Assert.False(AiGoalRules.ClaimedByEnemyOf(AiGoalRules.Bit(2), War, 3, 0));
            Assert.False(AiGoalRules.ClaimedByEnemyOf(0, War, 3, 0));
        }

        [Fact]
        public void Facts_of_an_enemy_town_we_claim()
        {
            var g = AiGoalRules.Facts(AiGoalRules.Bit(0), 0, 1, War, 3, 500f, 80f);
            Assert.True(g.ClaimedByUs);
            Assert.False(g.Deep);
            Assert.False(g.OwnClaimedByEnemy);
        }

        [Fact]
        public void Facts_of_an_unclaimed_enemy_town_depend_on_depth()
        {
            Assert.True(AiGoalRules.Facts(0, 0, 1, War, 3, 81f, 80f).Deep);
            Assert.False(AiGoalRules.Facts(0, 0, 1, War, 3, 80f, 80f).Deep);
            Assert.False(AiGoalRules.Facts(AiGoalRules.Bit(2), 0, 1, War, 3, 10f, 80f).ClaimedByUs);
        }

        [Fact]
        public void Facts_of_an_own_town_an_enemy_claims()
        {
            var g = AiGoalRules.Facts(AiGoalRules.Bit(1), 0, 0, War, 3, 0f, 80f);
            Assert.True(g.OwnClaimedByEnemy);
            Assert.False(g.ClaimedByUs);
            Assert.False(g.Deep);
        }

        [Fact]
        public void Neutral_or_unknown_targets_carry_no_goal()
        {
            var neutral = AiGoalRules.Facts(AiGoalRules.Bit(0), 0, 2, War, 3, 500f, 80f);
            Assert.False(neutral.ClaimedByUs);
            Assert.False(neutral.Deep);
            var unknown = AiGoalRules.Facts(AiGoalRules.Bit(0), 0, -1, War, 3, 500f, 80f);
            Assert.False(unknown.ClaimedByUs);
        }

        [Fact]
        public void Claimed_targets_are_preferred_and_deep_ones_held_back()
        {
            var claimed = new GoalFacts { ClaimedByUs = true };
            var deep = new GoalFacts { Deep = true };
            var threatened = new GoalFacts { OwnClaimedByEnemy = true };
            Assert.Equal(1.5f, AiGoalRules.Multiplier(AiOptionKind.Besiege, claimed, Defaults), 3);
            Assert.Equal(1.3f, AiGoalRules.Multiplier(AiOptionKind.Raid, claimed, Defaults), 3);
            Assert.Equal(0.6f, AiGoalRules.Multiplier(AiOptionKind.Besiege, deep, Defaults), 3);
            Assert.Equal(0.6f, AiGoalRules.Multiplier(AiOptionKind.Raid, deep, Defaults), 3);
            Assert.Equal(1.4f, AiGoalRules.Multiplier(AiOptionKind.Defend, threatened, Defaults), 3);
            Assert.Equal(1.4f, AiGoalRules.Multiplier(AiOptionKind.Patrol, threatened, Defaults), 3);
            Assert.Equal(1f, AiGoalRules.Multiplier(AiOptionKind.Visit, claimed, Defaults));
            Assert.Equal(1f, AiGoalRules.Multiplier(AiOptionKind.Engage, claimed, Defaults));
            Assert.Equal(1f, AiGoalRules.Multiplier(AiOptionKind.Besiege, default, Defaults));
        }

        [Fact]
        public void Switched_off_goals_change_nothing()
        {
            var off = With(K.AiGoals, 0);
            Assert.Equal(1f, AiGoalRules.Multiplier(AiOptionKind.Besiege, new GoalFacts { ClaimedByUs = true }, off));
            Assert.Equal(1f, AiGoalRules.Multiplier(AiOptionKind.Besiege, new GoalFacts { Deep = true }, off));
            Assert.Equal(1f, AiGoalRules.Multiplier(AiOptionKind.Besiege, new GoalFacts { Deep = true }, null));
        }

        [Fact]
        public void A_gathering_option_is_steered_but_never_lifted_above_the_best_gathering()
        {
            Assert.Equal(10f, AiGoalRules.ApplyToGather(8f, 1.5f, 10f), 3);
            Assert.Equal(6f, AiGoalRules.ApplyToGather(4f, 1.5f, 10f), 3);
            Assert.Equal(10f, AiGoalRules.ApplyToGather(10f, 1.5f, 10f), 3);
            Assert.Equal(6f, AiGoalRules.ApplyToGather(10f, 0.6f, 10f), 3);
            Assert.Equal(0f, AiGoalRules.ApplyToGather(0f, 1.5f, 10f));
            Assert.Equal(12f, AiGoalRules.ApplyToGather(8f, 1.5f, 0f), 3);
        }

        [Fact]
        public void Depth_is_the_distance_to_the_nearest_point_of_the_group()
        {
            var s = new PointSet();
            s.Add(0, 0, 0, 0, 0);
            s.Add(10, 0, 0, 0, 0);
            s.Add(3, 4, 0, 1, 0);
            Assert.Equal(5f, Proximity.NearestInGroupDistance(s, 0, 10, 5), 3);
            Assert.Equal(0f, Proximity.NearestInGroupDistance(s, 1, 3, 4), 3);
            Assert.Equal(float.PositiveInfinity, Proximity.NearestInGroupDistance(s, 2, 0, 0));
            Assert.Equal(float.PositiveInfinity, Proximity.NearestInGroupDistance(s, -1, 0, 0));
            Assert.Equal(float.PositiveInfinity, Proximity.NearestInGroupDistance(null, 0, 0, 0));
        }
    }
}
