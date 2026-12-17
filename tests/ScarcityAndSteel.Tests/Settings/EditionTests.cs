using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Settings
{
    /// <summary>
    /// The worlds (DECISIONS ME1): which settings give way to Tales from the Age of Men, and that a setting that gives way
    /// stays off whatever a file or a campaign says.
    /// </summary>
    public class EditionTests
    {
        private static readonly Edition World = Edition.MiddleEarth;

        private static IEnumerable<SettingDef> Replaced => SettingsCatalog.All.Where(d => !World.Uses(d.Key));

        /// <summary>The settings only Middle-earth has (DECISIONS ME18, ME21).</summary>
        private static bool OnlyInMiddleEarth(string key)
            => key == "recruit.rights.realm_relation" || key.StartsWith("recruit.conquest.", StringComparison.Ordinal);

        [Fact]
        public void Calradia_is_the_catalogue_as_it_is_without_what_only_Middle_earth_has()
        {
            Assert.Empty(Edition.Calradia.Defaults);
            foreach (var def in SettingsCatalog.All)
            {
                Assert.Equal(!OnlyInMiddleEarth(def.Key), Edition.Calradia.Uses(def.Key));
                if (OnlyInMiddleEarth(def.Key)) Assert.True(World.Uses(def.Key), def.Key);
                if (def.Kind != SettingKind.Bool || !OnlyInMiddleEarth(def.Key)) Assert.Equal(def.Default, Edition.Calradia.DefaultOf(def));
            }

            string file = SettingsValues.Defaults().Serialize(true);
            Assert.DoesNotContain("recruit.rights.realm_relation", file);
            Assert.DoesNotContain("recruit.conquest.", file);
        }

        [Fact]
        public void Every_line_of_Middle_earths_list_names_settings_that_exist()
        {
            Assert.NotEmpty(World.Replaced);
            foreach (var line in World.Replaced)
            {
                Assert.Contains(SettingsCatalog.All, d => d.Key == line.Key || d.Key.StartsWith(line.Key + ".", StringComparison.Ordinal));
                Assert.False(string.IsNullOrWhiteSpace(line.Value), line.Key);
            }

            foreach (var entry in World.Defaults)
            {
                var def = SettingsCatalog.Get(entry.Key);
                Assert.Equal(entry.Value, def.Normalize(entry.Value)); // in range, on a step
                Assert.NotEqual(def.Default, entry.Value);             // else the line says nothing
                Assert.True(World.Uses(entry.Key), entry.Key);         // a feature that gives way has no default
            }
        }

        [Fact]
        public void The_shortage_of_recruits_is_the_same_in_Middle_earth()
        {
            // Only the rights' relation bands, fee, premium, clan tier and partner policy give way to the simpler rule (ME18).
            var simpler = new[]
            {
                "recruit.rights.player_min_tier", "recruit.rights.free_relation", "recruit.rights.paid_relation",
                "recruit.rights.fee_percent", "recruit.rights.premium_percent", "recruit.rights.partner_policy"
            };
            foreach (var def in SettingsCatalog.All.Where(d => d.Key.StartsWith("recruit.", StringComparison.Ordinal)))
                Assert.Equal(!simpler.Contains(def.Key), World.Uses(def.Key));
            var defaults = SettingsValues.Defaults(World);
            Assert.True(defaults.GetBool("recruit.slow_refill.enabled"));
            Assert.True(defaults.GetBool("recruit.no_spawn.enabled"));
            Assert.True(defaults.GetBool("recruit.rights.enabled"));
            Assert.True(defaults.GetBool("recruit.lord_access.enabled"));
            Assert.True(defaults.GetBool("recruit.forced.enabled"));
            Assert.Equal(20, defaults.GetInt("recruit.rights.realm_relation"));
        }

        [Fact]
        public void Taverns_have_mercenaries_a_little_more_often_and_there_is_no_government_in_Middle_earth()
        {
            Assert.Equal(5, SettingsValues.Defaults().Get("recruit.mercenaries.rarity"));
            Assert.Equal(4, SettingsValues.Defaults(World).Get("recruit.mercenaries.rarity"));
            Assert.True(SettingsValues.Defaults(World).Get("recruit.mercenaries.rarity") > 1); // still rarer than the game's every day
            var gov = SettingsCatalog.All.Where(d => d.Key.StartsWith("gov.", StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(gov);
            foreach (var def in gov)
            {
                Assert.False(World.Uses(def.Key), def.Key);
                Assert.True(Edition.Calradia.Uses(def.Key), def.Key);
            }

            Assert.False(SettingsValues.Defaults(World).GetBool("gov.window.enabled"));
            Assert.True(SettingsValues.Defaults().GetBool("gov.window.enabled"));
        }

        [Fact]
        public void The_skill_tree_stays_beside_the_careers()
        {
            // TAOM adds careers but no skill tree of its own, so this mod's stays, with the extra XP.
            foreach (var def in SettingsCatalog.All.Where(d => d.Key.StartsWith("skills.", StringComparison.Ordinal) &&
                                                              !d.Key.StartsWith("skills.cleave.", StringComparison.Ordinal)))
                Assert.True(World.Uses(def.Key), def.Key);
            Assert.True(SettingsValues.Defaults(World).GetBool("skills.pool.enabled"));
            Assert.True(SettingsValues.Defaults(World).GetBool("skills.xp_boost.enabled"));
        }

        [Fact]
        public void A_feature_that_gives_way_is_off_whatever_anybody_sets()
        {
            string asInCalradia = SettingsValues.Defaults().Serialize(true);
            var read = SettingsValues.Parse(asInCalradia, World);
            foreach (var def in Replaced.Where(d => d.Kind == SettingKind.Bool))
            {
                Assert.False(SettingsValues.Defaults(World).GetBool(def.Key), def.Key);
                Assert.False(SettingsValues.Defaults(World).With(def.Key, 1).GetBool(def.Key), def.Key);
                Assert.False(read.GetBool(def.Key), def.Key);
            }
        }

        [Fact]
        public void A_prefix_takes_its_own_settings_only()
        {
            Assert.False(World.Uses("culture.mixture.enabled"));
            Assert.True(World.Uses("cultures"));
            Assert.True(World.Uses("skills.xp_mult"));
            Assert.Null(World.ReplacedBy(null));
            Assert.Null(World.ReplacedBy("skills"));
        }

        [Fact]
        public void The_settings_file_leaves_out_what_does_nothing()
        {
            string file = SettingsValues.Defaults(World).Serialize(true);
            foreach (var def in Replaced) Assert.DoesNotContain("\n" + def.Key + " ", file);
            Assert.Contains("recruit.slow_refill.enabled", file);
            Assert.Contains(World.Name, file);
        }

        [Fact]
        public void Settings_survive_a_round_trip_in_their_world()
        {
            var changed = SettingsValues.Defaults(World).With("recruit.slots.mult", 3);
            var read = SettingsValues.Parse(changed.Serialize(true), World);
            Assert.Same(World, read.Edition);
            Assert.Equal(3, read.Get("recruit.slots.mult"));
            Assert.Equal(changed.Fingerprint(), read.Fingerprint());
        }
    }
}
