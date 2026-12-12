using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Towns;
using Xunit;

namespace ScarcityAndSteel.Tests.Towns
{
    public class TournamentPrizesTests
    {
        private static List<PrizeCandidate> Pool()
        {
            var pool = new List<PrizeCandidate>();
            for (var i = 0; i < 40; i++) pool.Add(new PrizeCandidate("armour" + i, 1600 + i * 80, PrizeClass.Armour));
            for (var i = 0; i < 24; i++) pool.Add(new PrizeCandidate("weapon" + i, 1700 + i * 130, PrizeClass.Weapon));
            for (var i = 0; i < 8; i++) pool.Add(new PrizeCandidate("banner" + i, 1000 + i * 500, PrizeClass.Standard));
            for (var i = 0; i < 10; i++) pool.Add(new PrizeCandidate("horse" + i, 2000 + i * 300, PrizeClass.Other));
            return pool;
        }

        [Fact]
        public void Percentile_is_the_position_in_the_pool_sorted_by_value()
        {
            var pool = new List<PrizeCandidate>
            {
                new PrizeCandidate("c", 300, PrizeClass.Weapon), new PrizeCandidate("a", 100, PrizeClass.Armour),
                new PrizeCandidate("b", 200, PrizeClass.Standard)
            };
            Assert.Equal(0, TournamentPrizes.Percentile(pool, "a", 100));
            Assert.Equal(0.5, TournamentPrizes.Percentile(pool, "b", 200));
            Assert.Equal(1, TournamentPrizes.Percentile(pool, "c", 300));
            Assert.Equal(2.0 / 3, TournamentPrizes.Percentile(pool, "missing", 250), 6);
            Assert.Equal(0.5, TournamentPrizes.Percentile(new List<PrizeCandidate>(), "a", 1));
        }

        [Theory]
        [InlineData(PrizeClass.Armour)]
        [InlineData(PrizeClass.Weapon)]
        [InlineData(PrizeClass.Standard)]
        public void Pick_returns_an_item_of_the_class(PrizeClass prizeClass)
        {
            var pool = Pool();
            var id = TournamentPrizes.Pick(pool, prizeClass, 0.5, "town_A1|horse3");
            Assert.Equal(prizeClass, pool.Single(c => c.Id == id).Class);
        }

        [Fact]
        public void Pick_is_deterministic()
        {
            var pool = Pool();
            var first = TournamentPrizes.Pick(pool, PrizeClass.Armour, 0.3, "town_A1|weapon5");
            var shuffled = pool.AsEnumerable().Reverse().ToList();
            Assert.Equal(first, TournamentPrizes.Pick(shuffled, PrizeClass.Armour, 0.3, "town_A1|weapon5"));
        }

        [Fact]
        public void Pick_follows_the_percentile_within_a_quarter_window()
        {
            var pool = Pool();
            var armour = pool.Where(c => c.Class == PrizeClass.Armour).OrderBy(c => c.Value).Select(c => c.Id).ToList();
            for (var s = 0; s < 50; s++)
            {
                var low = armour.IndexOf(TournamentPrizes.Pick(pool, PrizeClass.Armour, 0, "seed" + s));
                var high = armour.IndexOf(TournamentPrizes.Pick(pool, PrizeClass.Armour, 1, "seed" + s));
                var mid = armour.IndexOf(TournamentPrizes.Pick(pool, PrizeClass.Armour, 0.5, "seed" + s));
                Assert.InRange(low, 0, 9);
                Assert.InRange(high, 30, 39);
                Assert.InRange(mid, 14, 24);
            }
        }

        [Fact]
        public void Different_tournaments_get_different_items()
        {
            var pool = Pool();
            var ids = Enumerable.Range(0, 30).Select(s => TournamentPrizes.Pick(pool, PrizeClass.Armour, 0.5, "town" + s + "|x")).Distinct().Count();
            Assert.True(ids > 3, ids.ToString());
        }

        [Fact]
        public void Pick_returns_null_when_the_class_is_missing()
        {
            var pool = Pool().Where(c => c.Class != PrizeClass.Standard).ToList();
            Assert.Null(TournamentPrizes.Pick(pool, PrizeClass.Standard, 0.5, "x"));
            Assert.Null(TournamentPrizes.Pick(null, PrizeClass.Armour, 0.5, "x"));
        }

        [Fact]
        public void Pick_handles_tiny_lists_and_bad_percentiles()
        {
            var pool = new List<PrizeCandidate> { new PrizeCandidate("only", 5, PrizeClass.Weapon) };
            Assert.Equal("only", TournamentPrizes.Pick(pool, PrizeClass.Weapon, double.NaN, "x"));
            Assert.Equal("only", TournamentPrizes.Pick(pool, PrizeClass.Weapon, -3, "x"));
            Assert.Equal("only", TournamentPrizes.Pick(pool, PrizeClass.Weapon, 7, "x"));
        }

        [Fact]
        public void Replacement_class_is_armour_or_weapon_and_stable()
        {
            var classes = Enumerable.Range(0, 40).Select(i => TournamentPrizes.ReplacementClass("t" + i + "|horse")).ToList();
            Assert.All(classes, c => Assert.True(c == PrizeClass.Armour || c == PrizeClass.Weapon));
            Assert.Contains(PrizeClass.Armour, classes);
            Assert.Contains(PrizeClass.Weapon, classes);
            Assert.Equal(TournamentPrizes.ReplacementClass("a|b"), TournamentPrizes.ReplacementClass("a|b"));
        }

        [Fact]
        public void Hash_is_stable()
        {
            Assert.Equal(2166136261u, TournamentPrizes.Hash(null));
            Assert.Equal(TournamentPrizes.Hash("town_EN1|sword"), TournamentPrizes.Hash("town_EN1|sword"));
            Assert.NotEqual(TournamentPrizes.Hash("town_EN1|sword"), TournamentPrizes.Hash("town_EN2|sword"));
        }

        [Fact]
        public void Names_are_joined_in_english()
        {
            Assert.Equal("A, B and C", TournamentPrizes.JoinNames(new[] { "A", "B", "C" }));
            Assert.Equal("A and C", TournamentPrizes.JoinNames(new[] { "A", null, "C" }));
            Assert.Equal("A", TournamentPrizes.JoinNames(new[] { " A " }));
            Assert.Equal("", TournamentPrizes.JoinNames(null));
        }
    }
}
