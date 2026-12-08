using System.Linq;
using ScarcityAndSteel.Core.Army;
using Xunit;

namespace ScarcityAndSteel.Tests.Army
{
    public class TroopGraphTests
    {
        [Fact]
        public void A_recruit_counts_as_what_it_can_become()
        {
            var g = VanillaLines.Graph();

            // Inf, Archer, Crossbow, Cavalry, HorseArcher
            Assert.Equal(new[] { 0.25, 0.25, 0, 0.25, 0.25 }, g.RoleVector("khuzait_nomad"));
            Assert.Equal(new[] { 0.25, 0, 0.5, 0.25, 0 }, g.RoleVector("vlandian_recruit"));
            Assert.Equal(new[] { 0, 0, 0, 0, 1.0 }, g.RoleVector("khuzait_noble_son"));
            Assert.Equal(new[] { 0, 0.25, 0.5, 0, 0.25 }, g.RoleVector("imperial_trained_archer"));
            Assert.Null(g.RoleVector("unknown"));

            foreach (var c in VanillaLines.Cultures)
            {
                Assert.Equal(1.0, g.RoleVector(c.basic).Sum(), 9);
                Assert.Equal(1.0, g.RoleVector(c.elite).Sum(), 9);
            }
        }

        [Fact]
        public void Lines_are_followed_through_every_upgrade()
        {
            var g = VanillaLines.Graph();
            Assert.True(g.IsInLine("khuzait_heavy_horse_archer", "khuzait_nomad"));
            Assert.True(g.IsInLine("khuzait_nomad", "khuzait_nomad"));
            Assert.False(g.IsInLine("khuzait_qanqli", "khuzait_nomad"));
            Assert.False(g.IsInLine("khuzait_nomad", "khuzait_horse_archer"));
            Assert.Equal(4, g.TierOf("khuzait_horse_archer"));
        }

        [Theory]
        [InlineData("khuzait_horse_archer", "vlandian_recruit", "vlandian_cavalry")]
        [InlineData("vlandian_crossbowman", "khuzait_nomad", "khuzait_hunter")]
        [InlineData("sturgian_spearman", "khuzait_nomad", "khuzait_spear_infantry")]
        [InlineData("battanian_falxman", "imperial_recruit", "imperial_menavliaton")]
        [InlineData("khuzait_qanqli", "vlandian_squire", "vlandian_gallant")]
        [InlineData("imperial_recruit", "vlandian_squire", "vlandian_squire")]
        [InlineData("khuzait_nomad", "battanian_volunteer", "battanian_volunteer")]
        public void Equivalent_troops_keep_tier_and_role_as_far_as_the_new_line_allows(string troop, string newRoot, string expected)
        {
            Assert.Equal(expected, VanillaLines.Graph().Equivalent(troop, newRoot));
        }

        [Fact]
        public void Cycles_do_not_hang()
        {
            var g = new TroopGraph();
            g.AddTroop("x", 1, TroopRole.Infantry);
            g.AddTroop("y", 2, TroopRole.Cavalry);
            g.AddUpgrade("x", "y");
            g.AddUpgrade("y", "x");
            Assert.Equal(1.0, g.RoleVector("x").Sum(), 9);
            Assert.Equal(1.0, g.RoleVector("y").Sum(), 9);
            Assert.Equal("y", g.Equivalent("y", "x"));
        }

        [Fact]
        public void Similarity_gives_partial_credit_to_related_roles()
        {
            double[] Pure(TroopRole r)
            {
                var v = new double[ArmyTemplates.RoleCount];
                v[(int)r] = 1;
                return v;
            }

            Assert.Equal(1, TroopGraph.Similarity(Pure(TroopRole.Archer), Pure(TroopRole.Archer)), 9);
            Assert.True(TroopGraph.Similarity(Pure(TroopRole.Archer), Pure(TroopRole.Crossbow)) > 0.5);
            Assert.True(TroopGraph.Similarity(Pure(TroopRole.HorseArcher), Pure(TroopRole.Cavalry)) > 0);
            Assert.Equal(0, TroopGraph.Similarity(Pure(TroopRole.Infantry), Pure(TroopRole.Archer)), 9);
            Assert.Equal(TroopGraph.Similarity(Pure(TroopRole.Cavalry), Pure(TroopRole.HorseArcher)),
                TroopGraph.Similarity(Pure(TroopRole.HorseArcher), Pure(TroopRole.Cavalry)), 9);
        }
    }
}
