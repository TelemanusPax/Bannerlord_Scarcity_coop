using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    /// <summary>The settings of the second perks and the party screen's "Control groups" button.</summary>
    public class SkillsUiSettingsTests
    {
        [Fact]
        public void Second_perks_are_on_by_default_at_ten_percent()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.SkillsTreeBothPerks));
            Assert.Equal(10, defaults.GetInt(K.SkillsTreeSecondPerkPercent));

            var percent = SettingsCatalog.Find(K.SkillsTreeSecondPerkPercent);
            Assert.Equal(SettingKind.Int, percent.Kind);
            Assert.Equal(0, percent.Min);
            Assert.Equal(100, percent.Max);
            Assert.True(SettingsCatalog.Find(K.SkillsTreeBothPerks).IsToggle);
            Assert.Equal(SettingsCatalog.Find(K.SkillsPool).Area, percent.Area);
        }

        [Fact]
        public void The_party_screen_button_is_on_by_default_with_the_control_groups()
        {
            var button = SettingsCatalog.Find(K.ControlGroupsPartyButton);
            Assert.NotNull(button);
            Assert.True(button.IsToggle);
            Assert.True(SettingsValues.Defaults().GetBool(K.ControlGroupsPartyButton));
            Assert.Equal(SettingsCatalog.Find(K.ControlGroups).Area, button.Area);
        }

        [Fact]
        public void A_settings_file_from_before_gets_the_new_defaults()
        {
            var parsed = SettingsValues.Parse("skills.tree.milestone_step = 250\ncontrol_groups.enabled = true\n");
            Assert.True(parsed.GetBool(K.SkillsTreeBothPerks));
            Assert.Equal(10, parsed.GetInt(K.SkillsTreeSecondPerkPercent));
            Assert.True(parsed.GetBool(K.ControlGroupsPartyButton));
        }

        [Fact]
        public void The_price_help_quotes_the_real_prices()
        {
            // The settings screen's help names two prices at the default 10%; they must be what the tree charges.
            var help = SettingsCatalog.Find(K.SkillsTreeSecondPerkPercent).Help;
            double Curve(int level) => SkillXpCurve.XpRequired(level, false);
            Assert.Contains(SkillRequests.Xp(SkillTree.SecondPerkCost(25, 10, Curve)), help);
            Assert.Contains(SkillRequests.Xp(SkillTree.SecondPerkCost(275, 10, Curve)), help);
        }
    }
}
