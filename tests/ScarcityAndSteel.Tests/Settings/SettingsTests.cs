using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Settings
{
    public class SettingsTests
    {
        [Fact]
        public void Catalogue_has_unique_keys_and_valid_defaults()
        {
            var keys = SettingsCatalog.All.Select(d => d.Key).ToList();
            Assert.Equal(keys.Count, keys.Distinct().Count());
            foreach (var def in SettingsCatalog.All)
            {
                Assert.InRange(def.Default, def.Min, def.Max);
                Assert.False(string.IsNullOrWhiteSpace(def.Label));
            }
        }

        [Theory]
        [InlineData(K.SkillsXpMult, 4)]
        [InlineData(K.CaptivityRansomMult, 5)]
        [InlineData(K.CaptivityEscapePartyMult, 3)]
        [InlineData(K.CaptivityEscapeDungeonMult, 10)]
        [InlineData(K.EconomyWorkshopMult, 10)]
        [InlineData(K.EconomyWageMult, 0.2)]
        [InlineData(K.EconomyUpgradeMult, 7)]
        [InlineData(K.CavHorseDamagePolearmMult, 6)]
        [InlineData(K.CavHorseDamageMissileMult, 3.5)]
        [InlineData(K.SkillsLevelCap, 350)]
        [InlineData(K.SkillsClanXpPercent, 90)]
        [InlineData(K.SkillsLordsXpPercent, 75)]
        [InlineData(K.PartySizeTopTier, 3250)]
        [InlineData(K.CavImpactSpeedFactor, 1.08)]
        [InlineData(K.CavGallopDistance, 70)]
        [InlineData(K.CavLanceSpeed, 6)]
        [InlineData(K.CavCycleReformDistance, 80)]
        [InlineData(K.AiSmallPartyThreshold, 50)]
        public void Spec_defaults_are_the_catalogue_defaults(string key, double expected)
        {
            Assert.Equal(expected, SettingsValues.Defaults().Get(key), 6);
        }

        [Fact]
        public void Every_area_has_a_toggle()
        {
            foreach (var area in SettingsCatalog.Areas)
            {
                Assert.Contains(SettingsCatalog.All, d => d.Area == area && d.Kind == SettingKind.Bool);
            }
        }

        [Fact]
        public void Charge_fear_is_off_by_default_and_everything_else_on()
        {
            var defaults = SettingsValues.Defaults();
            Assert.False(defaults.GetBool(K.CavFear));
            Assert.False(defaults.GetBool(K.ArmourHorse));
            Assert.True(defaults.GetBool(K.RecruitRights));
            Assert.True(defaults.GetBool(K.CultureMixture));
        }

        [Fact]
        public void Serialize_then_parse_round_trips_and_keeps_fingerprint()
        {
            var values = SettingsValues.Defaults()
                .With(K.EconomyWageMult, 0.35)
                .With(K.CavFear, 1)
                .With(K.RecruitRightsPartnerPolicy, 2);
            foreach (var withComments in new[] { true, false })
            {
                var warnings = new List<string>();
                var parsed = SettingsValues.Parse(values.Serialize(withComments), warnings);
                Assert.Empty(warnings);
                Assert.Equal(values.Fingerprint(), parsed.Fingerprint());
                Assert.Empty(values.Differences(parsed));
            }
        }

        [Fact]
        public void Parse_clamps_out_of_range_and_reports_bad_lines()
        {
            var warnings = new List<string>();
            var parsed = SettingsValues.Parse(
                K.EconomyWageMult + " = 99\nnot a line\nunknown.key = 3\n" + K.CavFear + " = maybe\n" +
                K.RecruitRightsPartnerPolicy + " = alwaysgrant\r\n", warnings);
            Assert.Equal(5, parsed.Get(K.EconomyWageMult));
            Assert.False(parsed.GetBool(K.CavFear));
            Assert.Equal(1, parsed.GetInt(K.RecruitRightsPartnerPolicy));
            Assert.Equal(3, warnings.Count);
        }

        [Fact]
        public void Missing_keys_fall_back_to_catalogue_defaults()
        {
            var parsed = SettingsValues.Parse(K.EconomyWageMult + " = 1\n");
            Assert.Equal(1, parsed.Get(K.EconomyWageMult));
            Assert.Equal(SettingsCatalog.Get(K.EconomyUpgradeMult).Default, parsed.Get(K.EconomyUpgradeMult));
        }

        [Fact]
        public void Fingerprint_changes_when_a_value_changes()
        {
            var a = SettingsValues.Defaults();
            var b = a.With(K.SkillsXpMult, 5);
            Assert.NotEqual(a.Fingerprint(), b.Fingerprint());
            Assert.Equal(a.Fingerprint(), SettingsValues.Defaults().Fingerprint());
        }

        [Fact]
        public void Choice_labels_read_back_ignoring_case_and_spaces_including_older_labels()
        {
            var policy = SettingsCatalog.Get(K.RecruitRightsPartnerPolicy);
            Assert.Equal("Relation based", policy.Format(0));
            foreach (var (text, index) in new[] { ("Relation based", 0), ("RelationBased", 0), ("always grant", 1), ("NeverGrant", 2), ("2", 2) })
            {
                Assert.True(policy.TryParse(text, out var value), text);
                Assert.Equal(index, value);
            }

            Assert.False(policy.TryParse("Sometimes", out _));
            var parsed = SettingsValues.Parse(K.RecruitRightsPartnerPolicy + " = NeverGrant" + System.Environment.NewLine);
            Assert.Equal(2, parsed.Get(K.RecruitRightsPartnerPolicy));
        }

        [Fact]
        public void No_two_labels_of_a_choice_setting_differ_only_by_case_or_spaces()
        {
            foreach (var def in SettingsCatalog.All.Where(d => d.Kind == SettingKind.Choice))
            {
                var compact = def.Choices.Select(c => c.Replace(" ", string.Empty).ToLowerInvariant()).ToList();
                Assert.Equal(compact.Count, compact.Distinct().Count());
            }
        }

        [Fact]
        public void Interface_and_rts_settings_are_personal_and_the_rest_are_not()
        {
            Assert.True(SettingsCatalog.IsPersonal(K.UiHotkeySettings));
            Assert.True(SettingsCatalog.IsPersonal(K.UiSettingsScreen));
            Assert.True(SettingsCatalog.IsPersonal(K.RtsKeyFreeCamera));
            Assert.True(SettingsCatalog.IsPersonal(K.RtsDefensiveHold));
            Assert.False(SettingsCatalog.IsPersonal(K.EconomyWageMult));
            Assert.False(SettingsCatalog.IsPersonal("no.such.key"));
            foreach (var def in SettingsCatalog.All)
                Assert.Equal(def.Key.StartsWith("ui.", System.StringComparison.Ordinal) || def.Key.StartsWith("rts.", System.StringComparison.Ordinal),
                    SettingsCatalog.IsPersonal(def));
        }

        [Fact]
        public void Personal_settings_are_left_out_of_the_differences_a_client_is_told_about()
        {
            var host = SettingsValues.Defaults().With(K.EconomyWageMult, 0.5);
            var mine = SettingsValues.Defaults().With(K.UiHotkeySettings, 2);
            var shown = host.Differences(mine).Where(key => !SettingsCatalog.IsPersonal(key)).ToList();
            Assert.Equal(new[] { K.EconomyWageMult }, shown);
        }
    }
}
