using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.ControlGroups
{
    /// <summary>
    /// A control-group preset: which battle control group (1..8) each specific troop goes into. A troop is a troop
    /// type at one tier (e.g. "imperial_archer" vs "imperial_palatine_guard"), identified by its StringId, so recruits
    /// and veterans of the same line can sit in different groups. Troops without an entry keep the game's default
    /// (their class formation). Groups 1..8 are the player's eight formations (Infantry .. Heavy Cavalry slots).
    /// </summary>
    public sealed class ControlGroupPreset
    {
        public const int GroupCount = 8;
        public const string Header = "# Scarcity & Steel control-group presets v1";

        private readonly SortedDictionary<string, int> _groups = new SortedDictionary<string, int>(StringComparer.Ordinal);

        public int Count => _groups.Count;

        public IEnumerable<KeyValuePair<string, int>> Entries => _groups;

        /// <summary>The control group (1..8) assigned to the troop, if any.</summary>
        public bool TryGetGroup(string troopId, out int group)
        {
            group = 0;
            if (string.IsNullOrEmpty(troopId)) return false;
            return _groups.TryGetValue(troopId, out group);
        }

        /// <summary>Formation index (0..7) for the troop, or -1 when the troop has no preset.</summary>
        public int FormationIndexOf(string troopId) => TryGetGroup(troopId, out var group) ? FormationIndex(group) : -1;

        /// <summary>Assigns a group (1..8). 0 or anything out of range removes the assignment.</summary>
        public void Set(string troopId, int group)
        {
            if (!IsValidTroopId(troopId)) return;
            if (group < 1 || group > GroupCount) _groups.Remove(troopId);
            else _groups[troopId] = group;
        }

        public void Clear(string troopId)
        {
            if (troopId != null) _groups.Remove(troopId);
        }

        public void ClearAll() => _groups.Clear();

        /// <summary>Next value when cycling a troop's group in the UI: default -> 1 -> ... -> 8 -> default.</summary>
        public static int NextGroup(int group, int direction)
        {
            var value = group < 0 || group > GroupCount ? 0 : group;
            value += direction >= 0 ? 1 : -1;
            if (value > GroupCount) value = 0;
            if (value < 0) value = GroupCount;
            return value;
        }

        /// <summary>Control group 1..8 to the game's formation index 0..7.</summary>
        public static int FormationIndex(int group) => group >= 1 && group <= GroupCount ? group - 1 : -1;

        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            sb.Append("# One line per troop: troop_id = control group (1-8). Delete a line to use the game's default.").Append('\n');
            foreach (var entry in _groups)
            {
                sb.Append(entry.Key).Append(" = ").Append(entry.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            return sb.ToString();
        }

        /// <summary>Parses <see cref="Serialize"/> output. Bad lines are skipped (and reported), never fatal.</summary>
        public static ControlGroupPreset Parse(string text, ICollection<string> warnings = null)
        {
            var preset = new ControlGroupPreset();
            if (string.IsNullOrEmpty(text)) return preset;
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                var eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    warnings?.Add("Line " + (i + 1) + ": expected 'troop_id = group'.");
                    continue;
                }

                var id = line.Substring(0, eq).Trim();
                var raw = line.Substring(eq + 1).Trim();
                if (!IsValidTroopId(id))
                {
                    warnings?.Add("Line " + (i + 1) + ": '" + id + "' is not a troop id.");
                    continue;
                }

                if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var group) || group < 1 || group > GroupCount)
                {
                    warnings?.Add("Line " + (i + 1) + ": group '" + raw + "' must be 1 to " + GroupCount + ".");
                    continue;
                }

                preset._groups[id] = group;
            }

            return preset;
        }

        /// <summary>Troop ids are game StringIds: no whitespace, no '=' or '#', not empty.</summary>
        public static bool IsValidTroopId(string troopId)
        {
            if (string.IsNullOrEmpty(troopId) || troopId.Length > 200) return false;
            foreach (var ch in troopId)
            {
                if (char.IsWhiteSpace(ch) || ch == '=' || ch == '#' || ch == ';' || char.IsControl(ch)) return false;
            }

            return true;
        }

        /// <summary>
        /// File name for the preset of one hero in one campaign, e.g. "a1b2c3__main_hero.txt". Both parts are reduced to
        /// letters, digits, '-', '_' and '.', so any campaign id or hero id gives a safe Windows file name.
        /// </summary>
        public static string FileName(string campaignId, string heroId)
        {
            return Sanitize(campaignId) + "__" + Sanitize(heroId) + ".txt";
        }

        public static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value)) return "unknown";
            var sb = new StringBuilder(value.Length);
            foreach (var ch in value)
            {
                var ok = ch < 128 && (char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.');
                sb.Append(ok ? ch : '_');
                if (sb.Length >= 80) break;
            }

            var result = sb.ToString().Trim('.');
            return result.Length == 0 ? "unknown" : result;
        }
    }
}
