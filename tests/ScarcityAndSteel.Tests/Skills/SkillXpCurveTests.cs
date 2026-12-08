using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    public class SkillXpCurveTests
    {
        /// <summary>The game's table construction (v1.5.7), rebuilt step by step: level 1 = 30, step grows by 10 + i.</summary>
        private static int[] VanillaTableByLoop()
        {
            var table = new int[1024];
            var step = 30;
            table[0] = step;
            for (var i = 1; i < 1024; i++)
            {
                step += 10 + i;
                table[i] = table[i - 1] + step;
            }

            return table;
        }

        [Fact]
        public void Closed_form_matches_the_vanilla_table_for_every_level()
        {
            var table = VanillaTableByLoop();
            for (var level = 1; level <= 1024; level++)
            {
                Assert.Equal(table[level - 1], SkillXpCurve.Formula(level));
                Assert.Equal(table[level - 1], SkillXpCurve.VanillaTable(level, false));
            }

            Assert.Equal(0, SkillXpCurve.Formula(0));
            Assert.Equal(30, SkillXpCurve.Formula(1));
            Assert.Equal(71, SkillXpCurve.Formula(2));
        }

        [Fact]
        public void Fast_mode_matches_the_game_scaling()
        {
            var table = VanillaTableByLoop();
            foreach (var level in new[] { 1, 2, 10, 300, 1024 })
            {
                Assert.Equal((int)(float)(table[level - 1] * 0.3f), SkillXpCurve.VanillaTable(level, true));
            }
        }

        [Fact]
        public void Vanilla_table_repeats_the_last_value_above_1024()
        {
            Assert.Equal(SkillXpCurve.VanillaTable(1024, false), SkillXpCurve.VanillaTable(1500, false));
        }

        [Fact]
        public void Continuation_is_smooth_at_1024_and_keeps_growing_to_the_cap()
        {
            foreach (var fast in new[] { false, true })
            {
                var previous = SkillXpCurve.XpRequired(1023, fast);
                var previousStep = SkillXpCurve.XpRequired(1023, fast) - SkillXpCurve.XpRequired(1022, fast);
                for (var level = 1024; level <= SkillXpCurve.HighestRepresentableLevel; level++)
                {
                    var value = SkillXpCurve.XpRequired(level, fast);
                    var step = value - previous;
                    Assert.True(step > 0, "curve must rise at level " + level);
                    // Steps keep growing (allow 1 XP of rounding wobble in fast mode).
                    Assert.True(step >= previousStep - 1, "step shrank at level " + level);
                    previous = value;
                    previousStep = step;
                }
            }
        }

        [Fact]
        public void Continuation_uses_the_vanilla_polynomial_exactly_at_normal_speed()
        {
            Assert.Equal(SkillXpCurve.Formula(1025), SkillXpCurve.XpRequired(1025, false));
            Assert.Equal(SkillXpCurve.Formula(2332), SkillXpCurve.XpRequired(2332, false));
            Assert.Equal(2140905426L, SkillXpCurve.Formula(2332));
        }

        [Fact]
        public void Spec_max_level_fits_the_game_xp_type_and_2334_is_the_last_level_that_does()
        {
            var specMax = (int)SettingsValues.Defaults().Get(K.SkillsMaxLevel);
            Assert.Equal(2332, specMax);
            Assert.True(SkillXpCurve.Formula(specMax) <= int.MaxValue);
            Assert.True(SkillXpCurve.Formula(SkillXpCurve.HighestRepresentableLevel) <= int.MaxValue);
            Assert.True(SkillXpCurve.Formula(SkillXpCurve.HighestRepresentableLevel + 1) > int.MaxValue);
            Assert.Equal(SkillXpCurve.HighestRepresentableLevel, (int)SettingsCatalog.Get(K.SkillsMaxLevel).Max);
        }

        [Fact]
        public void Continuation_scales_with_the_game_value_at_1024()
        {
            // A game (or mod) table scaled by one half continues with half-size steps.
            var half = (int)(SkillXpCurve.Formula(1024) / 2);
            var step = SkillXpCurve.Continue(1025, half) - half;
            var normalStep = SkillXpCurve.Formula(1025) - SkillXpCurve.Formula(1024);
            Assert.InRange(step, normalStep / 2 - 1, normalStep / 2 + 1);
            Assert.Equal(SkillXpCurve.Continue(SkillXpCurve.HighestRepresentableLevel, half), SkillXpCurve.Continue(9999, half));
        }

        [Fact]
        public void Levels_gained_stop_at_the_configured_maximum()
        {
            double Req(int l) => SkillXpCurve.XpRequired(l, false);
            Assert.Equal(0, SkillXpCurve.LevelsGained(10, Req(10) + 1, 2332, Req));
            Assert.Equal(1, SkillXpCurve.LevelsGained(10, Req(11), 2332, Req));
            Assert.Equal(5, SkillXpCurve.LevelsGained(10, Req(15) + 1, 2332, Req));
            Assert.Equal(2, SkillXpCurve.LevelsGained(10, Req(15), 12, Req));
            Assert.Equal(0, SkillXpCurve.LevelsGained(12, Req(15), 12, Req));
            Assert.Equal(2332 - 1100, SkillXpCurve.LevelsGained(1100, int.MaxValue, 2332, Req));
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(300, 300)]
        [InlineData(2332, 2332)]
        [InlineData(5000, 2334)]
        public void Effective_max_level_is_clamped(int configured, int expected)
        {
            Assert.Equal(expected, SkillXpCurve.EffectiveMaxLevel(configured));
        }
    }
}
