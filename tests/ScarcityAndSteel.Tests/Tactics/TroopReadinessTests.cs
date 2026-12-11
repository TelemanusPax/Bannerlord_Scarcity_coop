using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using Xunit;

namespace ScarcityAndSteel.Tests.Tactics
{
    public class TroopReadinessTests
    {
        [Theory]
        [InlineData(3, false)] // alarmed: what the game's end-of-deployment wake leaves
        [InlineData(0, true)] // unalerted: what deployment starts with (the reported idle sellswords)
        [InlineData(1, true)] // cautious
        [InlineData(2, true)] // patrolling
        [InlineData(3 | 8, true)] // alarmed, but the AI is paused
        [InlineData(8, true)] // deployment state: unalerted and paused
        [InlineData(3 | 16, false)] // other bits (moving to a usable object) do not matter
        [InlineData(3 | 32, false)] // using a usable object
        public void Needs_the_wake_when_unalerted_or_paused(int flags, bool expected)
        {
            Assert.Equal(expected, TroopReadiness.NeedsWake(flags));
        }

        [Fact]
        public void Alert_and_pause_are_read_from_their_own_bits()
        {
            Assert.True(TroopReadiness.IsAlerted(3 | 8 | 16));
            Assert.False(TroopReadiness.IsAlerted(1 | 8));
            Assert.True(TroopReadiness.IsPaused(8 | 3));
            Assert.False(TroopReadiness.IsPaused(3 | 16 | 32));
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(0, 0.25)]
        [InlineData(-5, 0.25)]
        [InlineData(0.1, 0.25)]
        [InlineData(10, 10)]
        [InlineData(60, 10)]
        [InlineData(double.NaN, 1)]
        public void Check_interval_is_clamped(double setting, double expected)
        {
            Assert.Equal(expected, TroopReadiness.CheckInterval(setting), 6);
        }

        [Fact]
        public void On_by_default_checking_every_second()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.TacticsTroopWake));
            Assert.Equal(1, defaults.Get(K.TacticsTroopWakeSeconds), 6);
            var interval = SettingsCatalog.Get(K.TacticsTroopWakeSeconds);
            Assert.Equal(TroopReadiness.MinIntervalSeconds, interval.Min, 6);
            Assert.Equal(TroopReadiness.MaxIntervalSeconds, interval.Max, 6);
        }
    }
}
