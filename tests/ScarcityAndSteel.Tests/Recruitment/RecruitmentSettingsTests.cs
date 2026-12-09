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

        [Fact]
        public void Slot_and_refill_defaults_match_the_playtest_request()
        {
            // Imp #4: an empty slot refills in one in-game year on average; five times vanilla's 6 slots per notable.
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.RecruitSlowRefill));
            Assert.Equal(84.0, defaults.Get(K.RecruitDaysPerSlot), 6);
            Assert.True(defaults.GetBool(K.RecruitSlots));
            Assert.Equal(5, defaults.GetInt(K.RecruitSlotsMult));
        }

        [Fact]
        public void Old_refill_key_is_gone_so_an_old_63_cannot_override_the_new_default()
        {
            Assert.Null(SettingsCatalog.Find("recruit.slow_refill.days_per_recruit"));
            var parsed = SettingsValues.Parse("recruit.slow_refill.days_per_recruit = 63\n");
            Assert.Equal(84.0, parsed.Get(K.RecruitDaysPerSlot), 6);
        }
    }
}
