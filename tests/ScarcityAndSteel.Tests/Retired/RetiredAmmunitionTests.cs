using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Retired;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Retired
{
    /// <summary>Arrow logistics was removed in 1.4.0 (DECISIONS AT31).</summary>
    public class RetiredAmmunitionTests
    {
        private static readonly string[] OldKeys =
        {
            "ammo.enabled", "ammo.win_recovery_percent", "ammo.soldiers_per_supply", "ammo.min_percent",
            "ammo.unsupplied_percent", "ammo.thrown", "ammo.battle_use_percent", "ammo.measure_player_battles",
            "ammo.town_supplies", "ammo.town_supplies_per_day", "ammo.ai_target_percent", "ammo.ai_keep_gold",
            "ammo.start_percent", "ammo.player_start_supply", "ammo.supply_price", "ammo.supply_weight", "ammo.notify",
            "ammo.heroes.enabled", "ammo.heroes.thrown", "ammo.restock_menu",
        };

        [Fact]
        public void No_arrow_logistics_setting_is_left()
        {
            foreach (var key in OldKeys) Assert.Null(SettingsCatalog.Find(key));
            Assert.DoesNotContain(SettingsCatalog.All, d => d.Key.StartsWith("ammo.", System.StringComparison.Ordinal));
            Assert.DoesNotContain("Arrow logistics", SettingsCatalog.All.Select(d => d.Area).Distinct());
        }

        [Fact]
        public void An_old_settings_line_is_ignored_with_a_warning_and_the_rest_still_reads()
        {
            var warnings = new List<string>();
            var parsed = SettingsValues.Parse("ammo.enabled = 1\nammo.supply_price = 3\narmour.strength = 0.5\n", warnings);
            Assert.Equal(2, warnings.Count);
            Assert.All(warnings, w => Assert.Contains("unknown setting", w));
            Assert.Equal(0.5, parsed.Get(K.ArmourStrength), 9);
        }

        [Fact]
        public void The_log_line_says_how_many_from_where()
        {
            Assert.Null(RetiredAmmunition.LogLine(0, 0, 0, 0));
            Assert.Equal(
                "Arrow logistics was removed in 1.4.0: took 137 Ammunition Supplies out of 12 parties and 3 settlements " +
                "(20 of them your party's); they no longer do anything, and every battle starts with full quivers.",
                RetiredAmmunition.LogLine(137, 12, 3, 20));
            Assert.StartsWith("Arrow logistics was removed in 1.4.0: took 1 Ammunition Supplies out of 1 party;",
                RetiredAmmunition.LogLine(1, 1, 0, 0));
            Assert.StartsWith("Arrow logistics was removed in 1.4.0: took 125 Ammunition Supplies out of 1 settlement;",
                RetiredAmmunition.LogLine(125, 0, 1, 0));
        }

        [Fact]
        public void The_player_hears_about_it_only_when_their_party_held_supplies()
        {
            Assert.Null(RetiredAmmunition.PlayerMessage(0));
            Assert.Equal(
                "Arrow logistics has been removed: your party's 20 Ammunition Supplies are gone, and your troops start every " +
                "battle with full quivers, as in the base game.",
                RetiredAmmunition.PlayerMessage(20));
        }
    }
}
