using ScarcityAndSteel.Core.Tactics;
using Xunit;

namespace ScarcityAndSteel.Tests.Tactics
{
    public class IdleArchersTests
    {
        [Theory]
        [InlineData(0f, 20f, ArcherStance.InLine)]
        [InlineData(2f, 20f, ArcherStance.Turned)]
        [InlineData(2f, 95f, ArcherStance.InLine)] // too far to be theirs
        [InlineData(60f, -1f, ArcherStance.InLine)] // nobody there
        public void OneInTheLineTurnsOnceIdle(float idle, float enemy, ArcherStance next) => Assert.Equal(next, IdleArchers.Next(ArcherStance.InLine, idle, enemy, 1f));

        [Fact]
        public void OneFarFromTheirPlaceWalksThereFirstThenGoesLoose()
        {
            Assert.Equal(ArcherStance.InLine, IdleArchers.Next(ArcherStance.InLine, 3f, 20f, 30f));
            Assert.Equal(ArcherStance.Loose, IdleArchers.Next(ArcherStance.InLine, 7f, 20f, 30f));
        }

        [Theory]
        [InlineData(3f, 1f, ArcherStance.Turned)]
        [InlineData(7f, 1f, ArcherStance.Loose)]
        [InlineData(3f, 13f, ArcherStance.InLine)] // the line has moved on
        public void OneTurnedShootsOrLeavesTheLine(float idle, float place, ArcherStance next) => Assert.Equal(next, IdleArchers.Next(ArcherStance.Turned, idle, 30f, place));

        [Theory]
        [InlineData(5f, 40f, true)]
        [InlineData(35f, 40f, false)]
        [InlineData(0f, 0f, false)]
        public void AnIdleArcherTakesAMuchCloserEnemy(float nearest, float target, bool takes) => Assert.Equal(takes, IdleArchers.Closer(nearest, target));

        [Theory]
        [InlineData(0f, 100f, 10f, ArcherStance.Loose)]
        [InlineData(0f, 111f, 10f, ArcherStance.InLine)]
        [InlineData(0f, 30f, 71f, ArcherStance.InLine)]
        [InlineData(0f, -1f, 10f, ArcherStance.InLine)]
        public void OneLooseComesBackWhenItIsQuietOrTheLineIsFar(float idle, float enemy, float place, ArcherStance next) =>
            Assert.Equal(next, IdleArchers.Next(ArcherStance.Loose, idle, enemy, place));
    }
}
