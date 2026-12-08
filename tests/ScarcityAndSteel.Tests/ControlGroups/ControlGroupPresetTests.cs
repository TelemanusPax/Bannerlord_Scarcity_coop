using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.ControlGroups;
using Xunit;

namespace ScarcityAndSteel.Tests.ControlGroups
{
    public class ControlGroupPresetTests
    {
        [Fact]
        public void Tiers_of_one_line_can_sit_in_different_groups()
        {
            var preset = new ControlGroupPreset();
            preset.Set("imperial_palatine_guard", 2); // tier-5 archers
            preset.Set("imperial_archer", 3); // tier-4 archers
            Assert.True(preset.TryGetGroup("imperial_palatine_guard", out var veterans));
            Assert.True(preset.TryGetGroup("imperial_archer", out var regulars));
            Assert.Equal(2, veterans);
            Assert.Equal(3, regulars);
            Assert.Equal(1, preset.FormationIndexOf("imperial_palatine_guard"));
            Assert.Equal(2, preset.FormationIndexOf("imperial_archer"));
            Assert.Equal(-1, preset.FormationIndexOf("imperial_recruit"));
        }

        [Fact]
        public void Out_of_range_groups_remove_the_assignment()
        {
            var preset = new ControlGroupPreset();
            preset.Set("a", 4);
            preset.Set("a", 0);
            Assert.False(preset.TryGetGroup("a", out _));
            preset.Set("b", 9);
            Assert.Equal(0, preset.Count);
            preset.Set("bad id", 1);
            preset.Set(null, 1);
            Assert.Equal(0, preset.Count);
        }

        [Fact]
        public void Serialize_then_parse_round_trips()
        {
            var preset = new ControlGroupPreset();
            for (var tier = 1; tier <= 5; tier++) preset.Set("vlandian_line_t" + tier, tier);
            preset.Set("khuzait_horse_archer", 8);
            var warnings = new List<string>();
            var parsed = ControlGroupPreset.Parse(preset.Serialize(), warnings);
            Assert.Empty(warnings);
            Assert.Equal(preset.Entries.ToList(), parsed.Entries.ToList());
        }

        [Fact]
        public void Parse_skips_bad_lines_and_reports_them()
        {
            var warnings = new List<string>();
            var parsed = ControlGroupPreset.Parse(
                ControlGroupPreset.Header + "\r\n# comment\r\n\r\nimperial_archer = 3\r\nno equals sign\r\nsturgian_warrior = 12\r\n" +
                "battanian_fian = x\r\nbad id = 2\r\n", warnings);
            Assert.Equal(1, parsed.Count);
            Assert.True(parsed.TryGetGroup("imperial_archer", out var g) && g == 3);
            Assert.Equal(4, warnings.Count);
        }

        [Fact]
        public void Empty_or_missing_text_gives_an_empty_preset()
        {
            Assert.Equal(0, ControlGroupPreset.Parse(null).Count);
            Assert.Equal(0, ControlGroupPreset.Parse(string.Empty).Count);
        }

        [Theory]
        [InlineData(0, 1, 1)]
        [InlineData(8, 1, 0)]
        [InlineData(0, -1, 8)]
        [InlineData(1, -1, 0)]
        [InlineData(42, 1, 1)]
        public void Group_cycling_wraps_through_default(int group, int direction, int expected)
        {
            Assert.Equal(expected, ControlGroupPreset.NextGroup(group, direction));
        }

        [Theory]
        [InlineData("1a2b-3c", "main_hero", "1a2b-3c__main_hero.txt")]
        [InlineData("a/b\\c:d", "hero 1", "a_b_c_d__hero_1.txt")]
        [InlineData(null, "", "unknown__unknown.txt")]
        [InlineData("..", "x", "unknown__x.txt")]
        public void File_names_are_safe(string campaign, string hero, string expected)
        {
            Assert.Equal(expected, ControlGroupPreset.FileName(campaign, hero));
        }

        [Fact]
        public void Group_to_formation_index()
        {
            Assert.Equal(0, ControlGroupPreset.FormationIndex(1));
            Assert.Equal(7, ControlGroupPreset.FormationIndex(8));
            Assert.Equal(-1, ControlGroupPreset.FormationIndex(0));
            Assert.Equal(-1, ControlGroupPreset.FormationIndex(9));
        }
    }
}
