using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    public class SkillXpRulesTests
    {
        [Fact]
        public void Player_like_heroes_get_the_spec_multiplier_of_four()
        {
            var mult = SettingsValues.Defaults().Get(K.SkillsXpMult);
            Assert.Equal(4f, SkillXpRules.Multiplier(1f, true, true, mult, false), 5);
        }

        [Fact]
        public void Multiplier_stacks_on_the_game_base_value()
        {
            // Vanilla gives companions +20 % with the main hero's Natural Leader perk.
            Assert.Equal(4.8f, SkillXpRules.Multiplier(1.2f, true, true, 4, false), 5);
        }

        [Theory]
        [InlineData(false, true, false)] // lord of another clan
        [InlineData(true, false, false)] // boost switched off
        [InlineData(true, true, true)] // "+N levels" grant (character creation, education)
        public void Base_multiplier_is_kept_when_the_boost_does_not_apply(bool playerLike, bool enabled, bool levelGrant)
        {
            Assert.Equal(1.2f, SkillXpRules.Multiplier(1.2f, playerLike, enabled, 4, levelGrant), 5);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-3)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void Invalid_boost_values_fall_back_to_the_base(double boost)
        {
            Assert.Equal(1f, SkillXpRules.Multiplier(1f, true, true, boost, false), 5);
        }

        [Fact]
        public void Companions_and_family_get_five_times_more_on_top_of_the_clan_boost()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.SkillsCompanionXp));
            var clan = SkillXpRules.Multiplier(1f, true, true, defaults.Get(K.SkillsXpMult), false);
            var companion = SkillXpRules.CompanionAndFamilyMultiplier(clan, true, true, defaults.Get(K.SkillsCompanionXpMult), false);
            Assert.Equal(20f, companion, 5);
            // The human players keep the clan boost alone.
            Assert.Equal(4f, SkillXpRules.CompanionAndFamilyMultiplier(clan, false, true, defaults.Get(K.SkillsCompanionXpMult), false), 5);
        }

        [Theory]
        [InlineData(false, true, false)] // a human player
        [InlineData(true, false, false)] // switched off
        [InlineData(true, true, true)] // "+N levels" grant
        public void Companion_multiplier_is_left_alone_when_it_does_not_apply(bool companionOrFamily, bool enabled, bool levelGrant)
        {
            Assert.Equal(4f, SkillXpRules.CompanionAndFamilyMultiplier(4f, companionOrFamily, enabled, 5, levelGrant), 5);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        public void Invalid_companion_multipliers_change_nothing(double extra)
        {
            Assert.Equal(4f, SkillXpRules.CompanionAndFamilyMultiplier(4f, true, true, extra, false), 5);
        }

        [Fact]
        public void Companion_multiplier_works_without_the_clan_boost()
        {
            var clan = SkillXpRules.Multiplier(1f, true, false, 4, false);
            Assert.Equal(5f, SkillXpRules.CompanionAndFamilyMultiplier(clan, true, true, 5, false), 5);
        }

        [Fact]
        public void Multiplier_follows_the_setting()
        {
            Assert.Equal(10f, SkillXpRules.Multiplier(1f, true, true, 10, false), 5);
            Assert.Equal(1f, SkillXpRules.Multiplier(1f, true, true, 1, false), 5);
        }

        [Fact]
        public void Vanilla_learning_rate_falls_past_the_limit()
        {
            var limit = (int)SkillXpRules.ReferenceLearningLimit(5, 2); // 40 + 60 = 100
            Assert.Equal(100, limit);
            var atLimit = SkillXpRules.ReferenceLearningRate(5, 2, limit, limit);
            var over = SkillXpRules.ReferenceLearningRate(5, 2, limit + 10, limit);
            Assert.True(over < atLimit);
            Assert.Equal(0, SkillXpRules.ReferenceLearningRate(5, 2, limit + 200, limit));
        }

        [Fact]
        public void Clamped_skill_value_keeps_the_full_rate_at_every_level_up_to_the_cap()
        {
            var limit = SkillXpRules.ReferenceLearningLimit(5, 2);
            var full = SkillXpRules.ReferenceLearningRate(5, 2, 0, (int)limit);
            foreach (var level in new[] { 0, 50, 100, 101, 150, 300, 1000, 2332 })
            {
                var clamped = SkillXpRules.SkillValueWithoutDecay(level, (float)limit);
                Assert.True(clamped <= limit);
                Assert.Equal(full, SkillXpRules.ReferenceLearningRate(5, 2, clamped, (int)limit), 9);
            }
        }

        [Theory]
        [InlineData(120, 99.6f, 99)]
        [InlineData(50, 99.6f, 50)]
        [InlineData(10, 0f, 0)]
        [InlineData(10, float.NaN, 0)]
        public void SkillValueWithoutDecay_uses_the_floor_of_the_limit(int skill, float limit, int expected)
        {
            Assert.Equal(expected, SkillXpRules.SkillValueWithoutDecay(skill, limit));
        }

        [Theory]
        [InlineData(5, 5f)]
        [InlineData(0.5, 0.5f)]
        [InlineData(20, 20f)]
        [InlineData(0, SkillXpRules.VanillaBaseLearningRate)]
        [InlineData(-3, SkillXpRules.VanillaBaseLearningRate)]
        [InlineData(double.NaN, SkillXpRules.VanillaBaseLearningRate)]
        [InlineData(double.PositiveInfinity, SkillXpRules.VanillaBaseLearningRate)]
        public void The_flat_learning_rate_is_the_setting_or_vanillas_base(double configured, float expected)
        {
            Assert.Equal(expected, SkillXpRules.FlatLearningRate(configured));
        }

        [Fact]
        public void The_default_flat_rate_matches_a_well_trained_vanilla_skill()
        {
            // Attribute 3 with two focus points, below the learning limit: 1.25 x (1 + 0.4 x 3 + 2) = 5.25.
            var vanilla = SkillXpRules.ReferenceLearningRate(3, 2, 0, 1000);
            Assert.Equal(5.25, vanilla, 3);
            Assert.InRange(SkillXpRules.FlatLearningRate(5), vanilla - 0.5, vanilla + 0.5);
        }
    }
}
