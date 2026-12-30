using ScarcityAndSteel.Core.Siege;
using Xunit;

namespace ScarcityAndSteel.Tests.Siege
{
    public class SiegeWatchRulesTests
    {
        [Theory]
        [InlineData(8, 400, false, 8)]
        [InlineData(8, 400, true, 16)]
        [InlineData(8, 30, false, 3)]
        [InlineData(8, 10, true, 5)]
        [InlineData(0, 400, false, 0)]
        [InlineData(0, 400, true, 0)]
        [InlineData(8, 0, true, 0)]
        public void Guards_follow_the_setting_the_garrison_and_the_alarm(int wanted, int defenders, bool alarm, int expected)
            => Assert.Equal(expected, SiegeWatchRules.Guards(wanted, defenders, alarm, 1));

        [Theory]
        [InlineData(28, 503, 42)]
        [InlineData(5, 503, 16)]
        [InlineData(200, 300, 100)]
        public void Many_intruders_bring_more_men_to_the_gate(int intruders, int defenders, int expected)
            => Assert.Equal(expected, SiegeWatchRules.Guards(8, defenders, true, intruders));

        [Fact]
        public void A_man_at_the_foot_of_the_wall_is_further_away_than_one_on_it()
            => Assert.True(SiegeWatchRules.Way(2, 0, 10) > SiegeWatchRules.Way(20, 0, 0));

        [Fact]
        public void Push_speed_stays_sane()
        {
            Assert.Equal(1.6f, SiegeWatchRules.PushSpeed(1.6), 3);
            Assert.Equal(1f, SiegeWatchRules.PushSpeed(0), 3);
            Assert.Equal(1f, SiegeWatchRules.PushSpeed(double.NaN), 3);
        }
    }
}
