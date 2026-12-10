using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    public class CleaveTests
    {
        [Theory]
        [InlineData(true, false, 251, 0, true)]
        [InlineData(true, false, 250, 300, false)]
        [InlineData(false, true, 0, 251, true)]
        [InlineData(false, true, 300, 250, false)]
        [InlineData(false, false, 300, 300, false)]
        [InlineData(true, true, 100, 251, true)]
        public void Needs_more_than_the_skill_for_the_weapon(bool polearm, bool twoHanded, int polearmSkill, int twoHandedSkill, bool expected)
        {
            Assert.Equal(expected, Cleave.SkillQualifies(polearm, twoHanded, polearmSkill, twoHandedSkill, 250, 250));
        }

        [Fact]
        public void A_sword_swing_the_game_stops_goes_on_to_a_second_man()
        {
            // Vanilla gives a sword 0 after the first man; the cleave keeps 60%.
            var afterFirst = Cleave.RemainingMomentum(1f, 0f, 0.6f, 3);
            Assert.Equal(0.6f, afterFirst, 5);
            Assert.True(afterFirst >= Cleave.MinMomentum);
        }

        [Fact]
        public void With_the_defaults_a_swing_goes_through_three_men_and_stops()
        {
            var m1 = Cleave.RemainingMomentum(1f, 0f, 0.6f, 3);
            var m2 = Cleave.RemainingMomentum(m1, 0f, 0.6f, 3);
            var m3 = Cleave.RemainingMomentum(m2, 0f, 0.6f, 3);
            Assert.Equal(0.6f, m1, 5);
            Assert.Equal(0.36f, m2, 5);
            Assert.Equal(0f, m3);
        }

        [Fact]
        public void At_least_two_men_whatever_the_force_kept()
        {
            for (var keep = 0f; keep <= 1f; keep += 0.05f)
            {
                Assert.True(Cleave.RemainingMomentum(1f, 0f, keep, 2) >= Cleave.MinMomentum, "force kept " + keep);
            }
        }

        [Fact]
        public void Two_men_at_most_stops_after_the_second()
        {
            var m1 = Cleave.RemainingMomentum(1f, 0f, 0.6f, 2);
            Assert.Equal(0.6f, m1, 5);
            Assert.Equal(0f, Cleave.RemainingMomentum(m1, 0f, 0.6f, 2));
        }

        [Fact]
        public void The_cut_off_stops_a_long_cleave()
        {
            // 10 men allowed, 0.5 kept: 1 -> 0.5 -> 0.25 -> (0.125 is below the cut-off) stop.
            var m = 1f;
            var men = 1;
            while (true)
            {
                var next = Cleave.RemainingMomentum(m, 0f, 0.5f, 10);
                if (next < Cleave.MinMomentum) break;
                m = next;
                men++;
            }

            Assert.Equal(3, men);
        }

        [Fact]
        public void Never_less_than_the_game_gives()
        {
            Assert.Equal(0.9f, Cleave.RemainingMomentum(1f, 0.9f, 0.6f, 3), 5);
            Assert.Equal(0.4f, Cleave.RemainingMomentum(0.36f, 0.4f, 0.6f, 3), 5);
            Assert.Equal(0.3f, Cleave.RemainingMomentum(0f, 0.3f, 0.6f, 3), 5);
            Assert.Equal(0.3f, Cleave.RemainingMomentum(1f, 0.3f, 0.6f, 1), 5);
        }

        [Theory]
        [InlineData(1f, 0)]
        [InlineData(0.6f, 1)]
        [InlineData(0.36f, 2)]
        [InlineData(0.216f, 3)]
        public void Men_before_counts_back_from_the_momentum(float momentum, int expected)
        {
            Assert.Equal(expected, Cleave.MenBefore(momentum, 0.6f));
        }

        [Theory]
        [InlineData(0.1f, 0.5f)]
        [InlineData(0.7f, 0.7f)]
        [InlineData(2f, 0.95f)]
        [InlineData(float.NaN, 0.5f)]
        public void Force_kept_is_bounded(float setting, float expected)
        {
            Assert.Equal(expected, Cleave.ForceKept(setting), 5);
        }

        [Fact]
        public void Catalogue_defaults()
        {
            var d = SettingsValues.Defaults();
            Assert.True(d.GetBool(K.SkillsCleave));
            Assert.Equal(250, d.Get(K.SkillsCleavePolearmSkill));
            Assert.Equal(250, d.Get(K.SkillsCleaveTwoHandedSkill));
            Assert.Equal(0.6, d.Get(K.SkillsCleaveForceKept), 6);
            Assert.Equal(3, d.Get(K.SkillsCleaveMaxMen));
            Assert.True(SettingsCatalog.Get(K.SkillsCleaveMaxMen).Min >= 2);
        }
    }
}
