using System.Linq;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    /// <summary>Cap 350, the player clan's 90% and the AI lords' 75% (SK47 to SK49).</summary>
    public class ClanAndLordXpTests
    {
        [Fact]
        public void The_player_clan_earns_ten_percent_less_than_configured()
        {
            Assert.Equal(3.6f, SkillXpRules.ClanMultiplier(4f, 90, false), 4);
            Assert.Equal(4f, SkillXpRules.ClanMultiplier(4f, 90, true), 4); // a level grant stays whole
            Assert.Equal(90, SkillXpRules.ClanAward(100, 90));
            Assert.Equal(1, SkillXpRules.ClanAward(1, 10));
            Assert.Equal(0, SkillXpRules.ClanAward(0, 90));
        }

        [Fact]
        public void Lords_earn_three_quarters_of_the_players_configured_rate()
        {
            var player = SkillXpRules.Multiplier(1f, true, true, 4, false);
            Assert.Equal(player * 0.75f, SkillXpRules.LordMultiplier(1f, true, 4, 75, false), 4);
            Assert.Equal(1f, SkillXpRules.LordMultiplier(1f, true, 4, 75, true), 4);
        }

        [Fact]
        public void The_tree_ends_at_the_cap_of_350() => Assert.Equal(new[] { 350 }, SkillTree.Milestones(275, 350, 250).ToArray());
    }
}
