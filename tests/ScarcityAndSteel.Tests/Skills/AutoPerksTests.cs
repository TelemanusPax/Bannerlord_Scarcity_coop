using System.Collections.Generic;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    /// <summary>Companions and family take their perks by themselves and earn a share of the skill XP (DECISIONS SK44-SK46).</summary>
    public class AutoPerksTests
    {
        /// <summary>Tiers 25 (A or B), 50 (C or D) and a single perk at 75 (E).</summary>
        private static IReadOnlyList<PerkTier> Tiers() => SkillTree.BuildTiers(new[]
        {
            new PerkInfo("E", 75), new PerkInfo("C", 50, "D"), new PerkInfo("D", 50, "C"), new PerkInfo("A", 25, "B"), new PerkInfo("B", 25, "A")
        });

        [Theory]
        [InlineData(0, "")]
        [InlineData(24, "")]
        [InlineData(25, "A B")]
        [InlineData(74, "A B C D")]
        [InlineData(75, "A B C D E")]
        [InlineData(2332, "A B C D E")]
        public void Both_perks_of_every_tier_the_skill_reaches(int level, string expected)
        {
            Assert.Equal(expected, string.Join(" ", SkillTree.Reached(Tiers(), level, id => false)));
        }

        [Fact]
        public void Only_what_is_missing_also_below_a_tier_that_was_skipped()
        {
            var picked = new HashSet<string> { "B", "C" };
            Assert.Equal(new[] { "A", "D" }, SkillTree.Reached(Tiers(), 60, picked.Contains));
            Assert.Empty(SkillTree.Reached(Tiers(), 25, new HashSet<string> { "A", "B" }.Contains));
            Assert.Empty(SkillTree.Reached(null, 100, id => false));
        }

        [Fact]
        public void Once_taken_nothing_is_left_to_pick()
        {
            var picked = new HashSet<string>();
            foreach (var id in SkillTree.Reached(Tiers(), 60, picked.Contains)) picked.Add(id);
            Assert.Equal(0, SkillTree.PicksWaiting(Tiers(), 60, picked.Contains));
            Assert.Empty(SkillTree.Reached(Tiers(), 60, picked.Contains));
        }

        [Fact]
        public void Companions_and_family_earn_85_percent_of_what_they_earned()
        {
            var before = SkillXpRules.CompanionAndFamilyMultiplier(SkillXpRules.Multiplier(1f, true, true, 4, false), true, true, 5, false);
            Assert.Equal(20f, before);
            Assert.Equal(17f, SkillXpRules.AutoPerkMultiplier(before, true, 85, false), 3);
            Assert.Equal(20f, SkillXpRules.AutoPerkMultiplier(before, false, 85, false)); // the player, or the rule off
            Assert.Equal(1f, SkillXpRules.AutoPerkMultiplier(1f, true, 85, true)); // "+N levels" stays whole
        }

        [Theory]
        [InlineData(10000, true, 85, 8500)]
        [InlineData(10000, false, 85, 10000)]
        [InlineData(10000, true, 100, 10000)]
        [InlineData(1, true, 10, 1)]
        [InlineData(0, true, 85, 0)]
        [InlineData(10000, true, 500, 10000)]
        public void Awards_are_shared_the_same_way(long xp, bool applies, int percent, long expected)
        {
            Assert.Equal(expected, SkillXpRules.AutoPerkAward(xp, applies, percent));
        }

        [Fact]
        public void On_at_85_percent_and_nobody_s_xp_is_spent_for_them()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.SkillsAutoPerks));
            Assert.Equal(85, defaults.GetInt(K.SkillsAutoPerksXpPercent));
            Assert.Equal("Nobody", SettingsCatalog.Get(K.SkillsPoolAutoSpend).Format(defaults.GetInt(K.SkillsPoolAutoSpend)));
        }

        [Fact]
        public void A_settings_file_from_before_moves_to_spending_by_hand()
        {
            // 1.11.0 wrote every value down, so its default ("Companions and family") stands in every player's file under the old name.
            var parsed = SettingsValues.Parse("skills.pool.auto_invest = Companions and family\n");
            Assert.Equal("Nobody", SettingsCatalog.Get(K.SkillsPoolAutoSpend).Format(parsed.GetInt(K.SkillsPoolAutoSpend)));
            Assert.True(parsed.GetBool(K.SkillsAutoPerks));
        }
    }
}
