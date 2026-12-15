using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using Xunit;

namespace ScarcityAndSteel.Tests.Siege
{
    /// <summary>Who gets a castle or town that a mercenary player takes (DECISIONS SG10).</summary>
    public class MercenaryCaptureTests
    {
        [Fact]
        public void A_mercenary_player_keeps_what_players_took_alone()
        {
            Assert.True(MercenaryCapture.CaptorKeepsIt(true, true, new[] { true }));
            Assert.True(MercenaryCapture.CaptorKeepsIt(true, true, new[] { true, true })); // both co-op players
        }

        [Fact]
        public void A_lord_among_the_attackers_leaves_it_to_the_kingdom()
        {
            Assert.False(MercenaryCapture.CaptorKeepsIt(true, true, new[] { true, false }));
            Assert.False(MercenaryCapture.CaptorKeepsIt(true, true, new[] { false, true, true }));
        }

        [Theory]
        [InlineData(true, false)] // a vassal, or a player without a kingdom: the game's own rule
        [InlineData(false, true)] // a lord's mercenary clan
        [InlineData(false, false)]
        public void Everyone_else_follows_the_games_rule(bool captorIsPlayers, bool captorIsMercenary)
        {
            Assert.False(MercenaryCapture.CaptorKeepsIt(captorIsPlayers, captorIsMercenary, new[] { true }));
        }

        [Fact]
        public void With_no_list_of_attackers_the_leading_party_counts()
        {
            Assert.True(MercenaryCapture.CaptorKeepsIt(true, true, null));
            Assert.True(MercenaryCapture.CaptorKeepsIt(true, true, new bool[0]));
        }

        [Fact]
        public void The_rule_is_on_by_default()
        {
            Assert.Equal(1.0, SettingsCatalog.Find(K.SiegeMercenaryCapture).Default);
        }
    }
}
