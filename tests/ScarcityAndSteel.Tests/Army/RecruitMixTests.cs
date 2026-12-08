using System;
using System.Linq;
using ScarcityAndSteel.Core.Army;
using Xunit;

namespace ScarcityAndSteel.Tests.Army
{
    public class RecruitMixTests
    {
        [Fact]
        public void Template_mean_averages_a_cultures_two_templates()
        {
            Assert.Equal(new[] { 0.15, 0, 0, 0.15, 0.70 }, RecruitMix.TemplateMean("khuzait").Select(v => Math.Round(v, 9)));
            Assert.Null(RecruitMix.TemplateMean("looters"));
        }

        [Theory]
        [InlineData("empire", 0.20)]
        [InlineData("aserai", 0.37)]
        [InlineData("sturgia", 0.10)]
        [InlineData("vlandia", 0.33)]
        [InlineData("battania", 0.55)]
        [InlineData("khuzait", 0.60)]
        public void Noble_recruit_share_matches_the_templates_within_the_limits(string culture, double expected)
        {
            var g = VanillaLines.Graph();
            var line = VanillaLines.Cultures.Single(c => c.culture == culture);
            var share = RecruitMix.OptimalEliteShare(g.RoleVector(line.basic), g.RoleVector(line.elite), RecruitMix.TemplateMean(culture), 0.10, 0.70);
            Assert.Equal(expected, share, 9);
        }

        [Fact]
        public void Limits_cap_the_noble_share()
        {
            var g = VanillaLines.Graph();
            Assert.Equal(0.5, RecruitMix.OptimalEliteShare(g.RoleVector("khuzait_nomad"), g.RoleVector("khuzait_noble_son"),
                RecruitMix.TemplateMean("khuzait"), 0.1, 0.5), 9);
            Assert.Equal(0.25, RecruitMix.OptimalEliteShare(g.RoleVector("sturgian_recruit"), g.RoleVector("sturgian_warrior_son"),
                RecruitMix.TemplateMean("sturgia"), 0.25, 0.7), 9);
        }

        [Fact]
        public void Castle_villages_give_nobles_first()
        {
            RecruitMix.SplitByCastleVillages(0.6, 0.25, out var castle, out var other);
            Assert.Equal(1, castle, 9);
            Assert.Equal(0.35 / 0.75, other, 9);
            Assert.Equal(0.6, 0.25 * castle + 0.75 * other, 9);

            RecruitMix.SplitByCastleVillages(0.2, 0.5, out castle, out other);
            Assert.Equal(0.4, castle, 9);
            Assert.Equal(0, other, 9);

            RecruitMix.SplitByCastleVillages(0.3, 0, out castle, out other);
            Assert.Equal(0.3, castle, 9);
            Assert.Equal(0.3, other, 9);
        }

        [Fact]
        public void Strength_blends_from_vanilla_to_template()
        {
            Assert.Equal(1, RecruitMix.Blend(1, 0.4, 0), 9);
            Assert.Equal(0.4, RecruitMix.Blend(1, 0.4, 1), 9);
            Assert.Equal(0.25, RecruitMix.Blend(0, 0.5, 0.5), 9);
        }

        [Fact]
        public void Rolls_are_deterministic_and_fair()
        {
            Assert.Equal(RecruitMix.Roll("notable_1:120", 0.5), RecruitMix.Roll("notable_1:120", 0.5));
            Assert.False(RecruitMix.Roll("x", 0));
            Assert.True(RecruitMix.Roll("x", 1));
            foreach (var p in new[] { 0.1, 0.37, 0.6 })
            {
                var hits = Enumerable.Range(0, 20000).Count(i => RecruitMix.Roll("notable_" + (i % 400) + ":" + (i / 400), p));
                Assert.InRange(hits / 20000.0, p - 0.02, p + 0.02);
            }
        }
    }
}
