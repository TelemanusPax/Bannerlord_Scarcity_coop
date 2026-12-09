using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Culture
{
    public class CultureSettingsTests
    {
        [Fact]
        public void Culture_is_off_the_map_names_by_default()
        {
            // Imp #2: the culture mixture belongs in the town windows, not on the map's names.
            Assert.False(SettingsValues.Defaults().GetBool(K.CultureNameplate));
        }

        [Fact]
        public void The_old_nameplate_key_is_gone_so_a_1_0_settings_file_cannot_turn_it_back_on()
        {
            // 1.0 wrote culture.nameplate.enabled = true into every settings.ini and save; the renamed key lets the new
            // default reach them.
            Assert.Null(SettingsCatalog.Find("culture.nameplate.enabled"));
            var parsed = SettingsValues.Parse("culture.nameplate.enabled = true\n");
            Assert.False(parsed.GetBool(K.CultureNameplate));
        }
    }
}
