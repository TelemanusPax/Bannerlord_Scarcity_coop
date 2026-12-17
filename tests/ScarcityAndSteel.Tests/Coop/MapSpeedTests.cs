using ScarcityAndSteel.Core.Coop;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    /// <summary>What the server tells the players about the speed of its fast-forward.</summary>
    public class MapSpeedTests
    {
        [Theory]
        [InlineData(4, false, "4")]
        [InlineData(8, true, "8 extra")]
        [InlineData(2.5, true, "2.5 extra")]
        [InlineData(16, false, "16")]
        public void It_reads_back_what_it_writes(double times, bool extra, string text)
        {
            var speed = new MapSpeed(times, extra);
            Assert.Equal(text, speed.ToString());
            Assert.True(MapSpeed.TryParse(text, out var read));
            Assert.Equal(speed, read);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" extra")]
        [InlineData("extra")]
        [InlineData("fast")]
        [InlineData("0")]
        [InlineData("0.5 extra")]
        [InlineData("-4")]
        [InlineData("1e9")]
        [InlineData("1000")]
        [InlineData("NaN")]
        [InlineData("4,5")]
        public void Anything_else_is_refused(string text)
        {
            Assert.False(MapSpeed.TryParse(text, out var speed));
            Assert.Equal(0, speed.Times);
        }

        [Fact]
        public void The_same_speed_with_and_without_the_extra_button_is_not_the_same_state()
            => Assert.NotEqual(new MapSpeed(8, false), new MapSpeed(8, true));
    }
}
