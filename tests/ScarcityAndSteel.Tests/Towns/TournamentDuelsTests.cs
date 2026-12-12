using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Towns;
using Xunit;

namespace ScarcityAndSteel.Tests.Towns
{
    public class TournamentDuelsTests
    {
        [Theory]
        [InlineData(0, 16, false)]
        [InlineData(1, 16, false)]
        [InlineData(2, 16, true)]
        [InlineData(3, 16, true)]
        [InlineData(4, 16, true)]
        [InlineData(2, 2, false)]
        [InlineData(2, 15, false)]
        [InlineData(2, 4, true)]
        public void AppliesWithTwoPlayersAndAnEvenField(int players, int participants, bool expected)
        {
            Assert.Equal(expected, TournamentDuels.Applies(players, participants));
        }

        [Fact]
        public void RoundOneOfSixteenIsEightMatchesOfTwo()
        {
            Assert.Equal(8, TournamentDuels.Matches(16));
            Assert.Equal(2, TournamentDuels.Teams);
            Assert.Equal(1, TournamentDuels.Matches(0));
        }

        [Fact]
        public void PlayersComeFirstAndEveryoneKeepsTheirDrawnOrder()
        {
            var field = new List<string> { "a", "P2", "b", "c", "P1", "d", "P3" };
            var order = TournamentDuels.PlayersFirst(field, s => s.StartsWith("P"));
            Assert.Equal(new[] { "P2", "P1", "P3", "a", "b", "c", "d" }, order);
            Assert.Equal(7, field.Count);
        }

        [Fact]
        public void PlayersFirstHandlesNoPlayersAndNoField()
        {
            var field = new List<string> { "a", "b" };
            Assert.Equal(field, TournamentDuels.PlayersFirst(field, s => false));
            Assert.Empty(TournamentDuels.PlayersFirst<string>(null, s => true));
            Assert.Equal(field, TournamentDuels.PlayersFirst(field, null));
        }

        [Fact]
        public void PairsFillMatchesTwoAtATime()
        {
            // The game fills round one's matches in order, two fighters each: the first two players meet.
            var field = Enumerable.Range(0, 16).Select(i => i == 3 || i == 9 || i == 12 || i == 14 ? "P" + i : "f" + i).ToList();
            var order = TournamentDuels.PlayersFirst(field, s => s.StartsWith("P"));
            var matches = Enumerable.Range(0, TournamentDuels.Matches(16)).Select(m => order.Skip(m * 2).Take(2).ToList()).ToList();
            Assert.Equal(new[] { "P3", "P9" }, matches[0]);
            Assert.Equal(new[] { "P12", "P14" }, matches[1]);
            Assert.All(matches.Skip(2), m => Assert.All(m, s => Assert.StartsWith("f", s)));
        }

        [Fact]
        public void DescribeNamesTheTownAndTheOddPlayerOut()
        {
            Assert.Equal("2 players entered the tournament in Pravend: round one is one against one and the players are drawn against each other.",
                TournamentDuels.Describe(2, "Pravend"));
            Assert.EndsWith("in pairs; the odd player out faces a fighter.", TournamentDuels.Describe(3, "Pravend"));
            Assert.EndsWith("in pairs.", TournamentDuels.Describe(4, null));
            Assert.StartsWith("4 players entered the tournament:", TournamentDuels.Describe(4, ""));
        }
    }
}
