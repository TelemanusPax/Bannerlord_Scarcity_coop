using System.Collections.Generic;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RecruitmentSettingsTests
    {
        [Fact]
        public void Mercenary_defaults_match_the_playtest_request()
        {
            // Imp #3: vanilla group size, three times the vanilla hiring price. 1.6.0 (RE43): "Make Mercenaries 5x as
            // rare in taverns".
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.RecruitMercenaries));
            Assert.Equal(5.0, defaults.Get(K.RecruitMercenaryRarity), 6);
            Assert.Equal(1.0, defaults.Get(K.RecruitMercenarySizeMult), 6);
            Assert.Equal(3.0, defaults.Get(K.RecruitMercenaryPriceMult), 6);
        }

        [Fact]
        public void Old_mercenary_keys_are_gone_so_old_values_cannot_override_the_new_defaults()
        {
            // Saves and settings.ini store every key; the renamed keys make the new defaults reach existing campaigns.
            Assert.Null(SettingsCatalog.Find("recruit.mercenaries.chance_mult"));
            Assert.Null(SettingsCatalog.Find("recruit.mercenaries.count_mult"));
            Assert.Null(SettingsCatalog.Find("recruit.mercenaries.appear_chance"));
            var parsed = SettingsValues.Parse(
                "recruit.mercenaries.chance_mult = 0.25\nrecruit.mercenaries.count_mult = 0.5\nrecruit.mercenaries.appear_chance = 1\n");
            Assert.Equal(5.0, parsed.Get(K.RecruitMercenaryRarity), 6);
            Assert.Equal(1.0, parsed.Get(K.RecruitMercenarySizeMult), 6);
        }

        [Fact]
        public void Slot_and_refill_defaults_match_the_playtest_request()
        {
            // Playtest 1.1 / Imp: an empty slot refills between one in-game year (84 days) and a year and a half
            // (126 days); five times vanilla's 6 slots per notable.
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.RecruitSlowRefill));
            Assert.Equal(84, defaults.GetInt(K.RecruitRefillMinDays));
            Assert.Equal(126, defaults.GetInt(K.RecruitRefillMaxDays));
            Assert.True(defaults.GetBool(K.RecruitSlots));
            Assert.Equal(5, defaults.GetInt(K.RecruitSlotsMult));
        }

        [Fact]
        public void Refill_window_settings_are_whole_days_from_1_to_1000()
        {
            foreach (var key in new[] { K.RecruitRefillMinDays, K.RecruitRefillMaxDays })
            {
                var def = SettingsCatalog.Find(key);
                Assert.NotNull(def);
                Assert.Equal(SettingKind.Int, def.Kind);
                Assert.Equal(1.0, def.Min, 6);
                Assert.Equal(1000.0, def.Max, 6);
            }
        }

        [Fact]
        public void Old_refill_keys_are_gone_so_old_values_cannot_override_the_window()
        {
            // Saves and settings.ini store every key; the old average-days keys must not reach the window.
            Assert.Null(SettingsCatalog.Find("recruit.slow_refill.days_per_recruit"));
            Assert.Null(SettingsCatalog.Find("recruit.slow_refill.days_per_slot"));
            var warnings = new List<string>();
            var parsed = SettingsValues.Parse(
                "recruit.slow_refill.days_per_recruit = 63\nrecruit.slow_refill.days_per_slot = 20\n", warnings);
            Assert.Equal(84, parsed.GetInt(K.RecruitRefillMinDays));
            Assert.Equal(126, parsed.GetInt(K.RecruitRefillMaxDays));
            Assert.Equal(2, warnings.Count);
            Assert.All(warnings, w => Assert.Contains("unknown setting", w));
        }

        [Fact]
        public void Price_defaults_match_the_spec()
        {
            // Spec 1.6: own fief at 25% of the price, free under Serfdom or Noble Retinues; 1.7: a 50% premium elsewhere.
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.RecruitOwnFief));
            Assert.Equal(25.0, defaults.Get(K.RecruitOwnFiefPricePercent), 6);
            Assert.True(defaults.GetBool(K.RecruitOwnFiefFreeByPolicy));
            Assert.Equal(50.0, defaults.Get(K.RecruitRightsPremiumPercent), 6);
            Assert.Equal(0.0, SettingsCatalog.Find(K.RecruitOwnFiefPricePercent).Min, 6);
            Assert.Equal(100.0, SettingsCatalog.Find(K.RecruitOwnFiefPricePercent).Max, 6);
            Assert.Equal(0.0, SettingsCatalog.Find(K.RecruitRightsPremiumPercent).Min, 6);
            Assert.Equal(500.0, SettingsCatalog.Find(K.RecruitRightsPremiumPercent).Max, 6);
        }
    }
}
