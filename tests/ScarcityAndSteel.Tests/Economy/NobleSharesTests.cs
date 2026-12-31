using System.Linq;
using ScarcityAndSteel.Core.Economy;
using Xunit;

namespace ScarcityAndSteel.Tests.Economy
{
    public class NobleSharesTests
    {
        private static int[] Deal(double[] contributions, bool[] players, int nobles, bool share = true)
        {
            var shares = new NobleShares(contributions, players, share);
            var taken = new int[contributions.Length];
            for (var i = 0; i < nobles; i++)
            {
                var next = shares.Next();
                if (next >= 0) taken[next]++;
            }

            return taken;
        }

        [Fact]
        public void TwoPlayersShareEvenlyWhateverEachDid()
        {
            Assert.Equal(new[] { 5, 5 }, Deal(new[] { 9000.0, 300 }, new[] { true, true }, 10));
            Assert.Equal(new[] { 2, 1 }, Deal(new[] { 9000.0, 300 }, new[] { true, true }, 3));
        }

        [Fact]
        public void APlayerWhoseShareTheGameLostStillGetsTheirs()
            => Assert.Equal(new[] { 2, 2 }, Deal(new[] { 9000.0, 0 }, new[] { true, true }, 4));

        [Fact]
        public void TheFirstGoesToThePlayerWhoDidMost()
            => Assert.Equal(new[] { 0, 1 }, Deal(new[] { 100.0, 200 }, new[] { true, true }, 1));

        [Fact]
        public void AlliesTakeByWhatTheyDid()
        {
            // Two players did half of it together, one lord the other half; one who did nothing gets nobody.
            Assert.Equal(new[] { 3, 2, 5, 0 }, Deal(new[] { 400.0, 100, 500, 0 }, new[] { true, true, false, false }, 10));
        }

        [Fact]
        public void WithoutSharingEachPlayerCountsForThemselves()
            => Assert.Equal(new[] { 9, 1 }, Deal(new[] { 900.0, 100 }, new[] { true, true }, 10, share: false));

        [Fact]
        public void EveryNobleIsTaken()
        {
            for (var nobles = 0; nobles < 40; nobles++)
                Assert.Equal(nobles, Deal(new[] { 10.0, 700, 3, 55 }, new[] { false, true, true, false }, nobles).Sum());
        }

        [Fact]
        public void NobodyThereTakesNobody()
        {
            Assert.Equal(-1, new NobleShares(new double[0], new bool[0], true).Next());
            Assert.Equal(-1, new NobleShares(new[] { 0.0 }, new[] { false }, true).Next());
        }

        [Fact]
        public void SoldiersAreCapturedAtTheShareSet()
        {
            Assert.Equal(0.6f, NobleShares.SoldierChance(0.6f, 100, 0.15f), 4);
            Assert.Equal(0.15f, NobleShares.SoldierChance(0.6f, 25, 0.15f), 4);
            Assert.Equal(0f, NobleShares.SoldierChance(0.6f, 0, 0.15f), 4);
            Assert.Equal(0.15f, NobleShares.SoldierChance(0.6f, double.NaN, 0.15f), 4);
        }
    }
}
