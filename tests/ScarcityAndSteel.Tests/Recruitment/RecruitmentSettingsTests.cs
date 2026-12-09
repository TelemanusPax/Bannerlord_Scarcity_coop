using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RecruitmentSettingsTests
    {
        [Fact]
        public void Mercenary_defaults_match_the_playtest_request()
        {
            // Imp #3: vanilla chance and group size, three times the vanilla hiring price.
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.RecruitMercenaries));
            Assert.Equal(1.0, defaults.Get(K.RecruitMercenaryAppearChance), 6);
            Assert.Equal(1.0, defaults.Get(K.RecruitMercenarySizeMult), 6);
            Assert.Equal(3.0, defaults.Get(K.RecruitMercenaryPriceMult), 6);
        }

        [Fact]
        public void Old_mercenary_keys_are_gone_so_old_values_cannot_override_the_new_defaults()
        {
            // Saves and settings.ini store every key; the renamed keys make the new defaults reach existing campaigns.
            Assert.Null(SettingsCatalog.Find("recruit.mercenaries.chance_mult"));
            Assert.Null(SettingsCatalog.Find("recruit.mercenaries.count_mult"));
            var parsed = SettingsValues.Parse("recruit.mercenaries.chance_mult = 0.25\nrecruit.mercenaries.count_mult = 0.5\n");
            Assert.Equal(1.0, parsed.Get(K.RecruitMercenaryAppearChance), 6);
            Assert.Equal(1.0, parsed.Get(K.RecruitMercenarySizeMult), 6);
        }
    }
}
