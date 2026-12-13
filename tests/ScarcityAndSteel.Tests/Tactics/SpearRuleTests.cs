using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using Xunit;

namespace ScarcityAndSteel.Tests.Tactics
{
    public class SpearRuleTests
    {
        [Theory]
        [InlineData(0, 0, false)] // nobody near: the polearm
        [InlineData(1, 0, true)] // one footman within reach and no horsemen: the sidearm may come out
        [InlineData(1, 1, false)] // a horseman near outweighs one footman
        [InlineData(2, 1, true)]
        [InlineData(3, 5, false)]
        [InlineData(0, 4, false)]
        public void Sidearm_needs_more_footmen_close_than_horsemen_near(int foot, int mounted, bool allowed)
        {
            // The user's rule: "Troops can switch to their sidearms if the number of dismounted enemies who are closer
            // than 2m is greater than the number of mounted enemies who are closer than 50m."
            Assert.Equal(allowed, SpearRule.SidearmAllowed(foot, mounted));
        }

        [Fact]
        public void Sidearm_stays_allowed_for_the_hold_after_the_rule_last_allowed_it()
        {
            Assert.True(SpearRule.AllowedWithHold(true, -1, 5, 3));
            Assert.True(SpearRule.AllowedWithHold(false, 10, 12.9, 3));
            Assert.False(SpearRule.AllowedWithHold(false, 10, 13, 3));
            Assert.False(SpearRule.AllowedWithHold(false, -1, 5, 3)); // never allowed yet
            Assert.False(SpearRule.AllowedWithHold(false, 10, 10.5, 0)); // no hold
            Assert.False(SpearRule.AllowedWithHold(false, 10, 10.5, double.NaN));
        }

        [Fact]
        public void Weights_favour_the_polearm_except_against_shooting()
        {
            Assert.Equal(0.25f, SpearRule.SidearmFavour(4), 6);
            Assert.Equal(4f, SpearRule.PolearmFavour(4, false), 6);
            Assert.Equal(1f, SpearRule.PolearmFavour(4, true), 6); // bow, crossbow or throwing weapons: the game decides
        }

        [Theory]
        [InlineData(double.NaN, 1)]
        [InlineData(double.PositiveInfinity, 1)]
        [InlineData(0.5, 1)]
        [InlineData(4, 4)]
        [InlineData(25, 10)]
        public void Weight_setting_is_kept_in_range(double weight, double expected)
        {
            Assert.Equal(expected, SpearRule.ClampWeight(weight), 9);
        }

        [Fact]
        public void Defaults_match_the_request()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.TacticsSpears));
            Assert.Equal(2.0, defaults.Get(K.TacticsSpearsCloseRange), 9);
            Assert.Equal(50.0, defaults.Get(K.TacticsSpearsCavalryRange), 9);
            Assert.Equal(4.0, defaults.Get(K.TacticsSpearsWeight), 9);
            Assert.Equal(3.0, defaults.Get(K.TacticsSpearsHoldSeconds), 9);
        }
    }
}
