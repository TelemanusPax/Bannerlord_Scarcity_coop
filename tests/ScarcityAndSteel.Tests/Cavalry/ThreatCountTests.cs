using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class ThreatCountTests
    {
        // Riders of team 0 (the asking side), team 1 (enemy) and team 2 (an ally of team 0).
        private static readonly float[] Xs = { 0f, 10f, 20f, 30f, 40f, 5f };
        private static readonly float[] Ys = { 0f, 0f, 0f, 0f, 0f, 0f };
        private static readonly int[] Teams = { 0, 1, 1, 1, 1, 2 };
        private static readonly bool[] EnemyOfTeam0 = { false, true, false };

        [Fact]
        public void Counts_only_enemy_riders_inside_the_radius()
        {
            Assert.Equal(3, ThreatCount.CountWithin(Xs, Ys, Teams, Xs.Length, EnemyOfTeam0, 0f, 0f, 35f, 10));
            Assert.Equal(1, ThreatCount.CountWithin(Xs, Ys, Teams, Xs.Length, EnemyOfTeam0, 0f, 0f, 10f, 10));
        }

        [Fact]
        public void Stops_at_the_number_needed()
        {
            Assert.Equal(2, ThreatCount.CountWithin(Xs, Ys, Teams, Xs.Length, EnemyOfTeam0, 0f, 0f, 100f, 2));
        }

        [Fact]
        public void Reads_only_the_filled_part_and_ignores_unknown_teams()
        {
            Assert.Equal(1, ThreatCount.CountWithin(Xs, Ys, Teams, 2, EnemyOfTeam0, 0f, 0f, 100f, 10));
            Assert.Equal(0, ThreatCount.CountWithin(Xs, Ys, new[] { 7, 7, 7, 7, 7, 7 }, Xs.Length, EnemyOfTeam0, 0f, 0f, 100f, 10));
            Assert.Equal(0, ThreatCount.CountWithin(Xs, Ys, Teams, Xs.Length, EnemyOfTeam0, 0f, 0f, 0f, 10));
        }
    }
}
