using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Culture
{
    /// <summary>
    /// Text form of <see cref="MixtureState"/> for the save (one string, so a save stays loadable without the mod).
    /// <code>
    /// sns_culture 1
    /// day 1234
    /// s town_V1 vlandia vlandia 87 312 vlandia=650000,battania=350000
    /// </code>
    /// Per settlement: id, builder culture, realm culture ("-" for none), tenure days, moved today (ppm), parts.
    /// Unreadable lines are skipped and reported; an unknown header means the whole text is ignored.
    /// </summary>
    public static class MixtureSerializer
    {
        public const string Header = "sns_culture 1";

        public static string Write(MixtureState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            sb.Append("day ").Append(state.LastStepDay.ToString(CultureInfo.InvariantCulture)).Append('\n');
            var ids = new List<string>(state.Entries.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var e = state.Entries[id];
                sb.Append("s ").Append(id).Append(' ').Append(Token(e.BuilderCulture)).Append(' ').Append(Token(e.RealmCulture)).Append(' ')
                    .Append(e.TenureDays.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(e.MovedToday.ToString(CultureInfo.InvariantCulture)).Append(' ');
                var first = true;
                foreach (var kv in e.Parts)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(kv.Key).Append('=').Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                }

                sb.Append('\n');
            }

            return sb.ToString();
        }

        /// <summary>Parses the save text. Returns null (and a reason) if it is missing or not ours; skips bad lines.</summary>
        public static MixtureState Read(string text, out string problem)
        {
            problem = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                problem = "no culture data";
                return null;
            }

            var lines = text.Replace("\r", string.Empty).Split('\n');
            if (lines.Length == 0 || !string.Equals(lines[0].Trim(), Header, StringComparison.Ordinal))
            {
                problem = "unknown culture data header";
                return null;
            }

            var state = new MixtureState();
            var bad = 0;
            for (var li = 1; li < lines.Length; li++)
            {
                var line = lines[li].Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(' ');
                if (parts[0] == "day" && parts.Length == 2 &&
                    long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var day))
                {
                    state.LastStepDay = day;
                    continue;
                }

                if (parts[0] == "s" && parts.Length == 7 && TryParseEntry(parts, out var id, out var entry))
                {
                    state.Entries[id] = entry;
                    continue;
                }

                bad++;
            }

            if (bad > 0) problem = bad + " unreadable culture line(s) skipped";
            return state;
        }

        private static bool TryParseEntry(string[] parts, out string id, out MixtureEntry entry)
        {
            id = parts[1];
            entry = null;
            if (id.Length == 0) return false;
            if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tenure) || tenure < 0) return false;
            if (!int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out var moved) || moved < 0) return false;
            var e = new MixtureEntry(Untoken(parts[2]))
            {
                RealmCulture = Untoken(parts[3]),
                TenureDays = tenure,
                MovedToday = moved
            };
            foreach (var pair in parts[6].Split(','))
            {
                var eq = pair.IndexOf('=');
                if (eq <= 0) return false;
                var culture = pair.Substring(0, eq);
                if (!int.TryParse(pair.Substring(eq + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) return false;
                if (value <= 0) continue;
                if (e.Parts.ContainsKey(culture)) return false;
                e.Parts[culture] = value;
            }

            if (!e.IsValid() || e.BuilderCulture == null) return false;
            entry = e;
            return true;
        }

        private static string Token(string value) => string.IsNullOrEmpty(value) ? "-" : value;

        private static string Untoken(string value) => value == "-" ? null : value;
    }
}
