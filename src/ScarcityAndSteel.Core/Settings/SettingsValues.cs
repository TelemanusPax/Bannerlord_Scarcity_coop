using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Settings
{
    /// <summary>
    /// An immutable set of values for every setting in <see cref="SettingsCatalog"/>, in one <see cref="Settings.Edition"/>.
    /// Missing keys always fall back to the edition's default (never to a machine-local file), so two machines that parse
    /// the same text in the same world always end up with the same values. A feature that gives way to the world's own mod
    /// stays off, whatever a text or a caller says.
    /// </summary>
    public sealed class SettingsValues
    {
        private readonly Dictionary<string, double> _values;

        private SettingsValues(Edition edition, Dictionary<string, double> values)
        {
            Edition = edition;
            _values = values;
        }

        /// <summary>The world these settings are for: it decides the defaults and the features that stay off.</summary>
        public Edition Edition { get; }

        /// <summary>The defaults of the mod's own edition, the game's Calradia.</summary>
        public static SettingsValues Defaults() => Defaults(Edition.Calradia);

        public static SettingsValues Defaults(Edition edition)
        {
            if (edition == null) throw new ArgumentNullException(nameof(edition));
            return new SettingsValues(edition, DefaultValues(edition));
        }

        private static Dictionary<string, double> DefaultValues(Edition edition)
        {
            var values = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var def in SettingsCatalog.All) values[def.Key] = edition.DefaultOf(def);
            return values;
        }

        public double Get(string key)
        {
            if (_values.TryGetValue(key, out var value)) return value;
            return Edition.DefaultOf(SettingsCatalog.Get(key));
        }

        public bool GetBool(string key) => Get(key) >= 0.5;

        public int GetInt(string key) => (int)Math.Round(Get(key), MidpointRounding.AwayFromZero);

        public float GetFloat(string key) => (float)Get(key);

        public SettingsValues With(string key, double value)
        {
            var def = SettingsCatalog.Get(key);
            if (!Edition.Uses(key)) return this;
            var copy = new Dictionary<string, double>(_values, StringComparer.Ordinal) { [key] = def.Normalize(value) };
            return new SettingsValues(Edition, copy);
        }

        public bool IsDefault(string key) => Math.Abs(Get(key) - Edition.DefaultOf(SettingsCatalog.Get(key))) < 1e-9;

        /// <summary>Keys whose value differs from <paramref name="other"/>.</summary>
        public List<string> Differences(SettingsValues other)
        {
            var list = new List<string>();
            foreach (var def in SettingsCatalog.All)
            {
                if (Math.Abs(Get(def.Key) - other.Get(def.Key)) > 1e-9) list.Add(def.Key);
            }

            return list;
        }

        /// <summary>
        /// INI-style text: one <c>key = value</c> per line in catalogue order. With comments it is meant for people
        /// to edit; without, it is the compact form stored in the save. Settings the edition doesn't use are left out.
        /// </summary>
        public string Serialize(bool withComments)
        {
            var sb = new StringBuilder();
            if (withComments)
            {
                sb.AppendLine(Edition == Edition.Calradia ? "# Scarcity & Steel settings." : "# Scarcity & Steel settings for " + Edition.Name + ".");
                sb.AppendLine("# These settings apply to every campaign this PC plays or hosts: new campaigns, saved ones (from their");
                sb.AppendLine("# next load) and the co-op campaigns it hosts. In someone else's co-op campaign the host's settings apply.");
                sb.AppendLine("# Lines are 'key = value'. Delete a line to return it to its default.");
            }

            string area = null;
            foreach (var def in SettingsCatalog.All)
            {
                if (!Edition.Uses(def.Key)) continue;
                if (withComments)
                {
                    if (def.Area != area)
                    {
                        area = def.Area;
                        sb.AppendLine();
                        sb.Append("# ===== ").Append(area).AppendLine(" =====");
                    }

                    sb.Append("# ").Append(def.Label);
                    if (!string.IsNullOrEmpty(def.Help)) sb.Append(". ").Append(def.Help);
                    sb.AppendLine();
                    sb.Append("# Range: ").Append(def.DescribeRange()).Append("; default: ").AppendLine(def.Format(Edition.DefaultOf(def)));
                }

                sb.Append(def.Key).Append(" = ").AppendLine(def.Format(Get(def.Key)));
            }

            return sb.ToString();
        }

        /// <summary>Reads the text in the mod's own edition, the game's Calradia.</summary>
        public static SettingsValues Parse(string text, ICollection<string> warnings = null) => Parse(text, Edition.Calradia, warnings);

        public static SettingsValues Parse(string text, Edition edition, ICollection<string> warnings = null)
        {
            if (edition == null) throw new ArgumentNullException(nameof(edition));
            var values = DefaultValues(edition);
            if (string.IsNullOrEmpty(text)) return new SettingsValues(edition, values);

            var lines = text.Split(new[] { '\n' }, StringSplitOptions.None);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                var eq = line.IndexOf('=');
                if (eq <= 0)
                {
                    warnings?.Add("Line " + (i + 1) + ": expected 'key = value'.");
                    continue;
                }

                var key = line.Substring(0, eq).Trim();
                var raw = line.Substring(eq + 1).Trim();
                var def = SettingsCatalog.Find(key);
                if (def == null)
                {
                    warnings?.Add("Line " + (i + 1) + ": unknown setting '" + key + "' ignored.");
                    continue;
                }

                if (!edition.Uses(key)) continue;

                if (!def.TryParse(raw, out var value))
                {
                    warnings?.Add("Line " + (i + 1) + ": '" + raw + "' is not a valid value for " + key + " (" +
                                  def.DescribeRange() + "); using the default.");
                    continue;
                }

                values[key] = value;
            }

            return new SettingsValues(edition, values);
        }

        /// <summary>
        /// Short hash of every value (FNV-1a 64 over the canonical text). Equal fingerprints mean equal settings;
        /// shown in logs and the status command so co-op players can compare at a glance.
        /// </summary>
        public string Fingerprint()
        {
            var canonical = new List<string>();
            foreach (var def in SettingsCatalog.All) canonical.Add(def.Key + "=" + def.Format(Get(def.Key)));
            canonical.Sort(StringComparer.Ordinal);

            const ulong offset = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            var hash = offset;
            foreach (var entry in canonical)
            {
                foreach (var ch in entry + "\n")
                {
                    hash ^= ch;
                    hash *= prime;
                }
            }

            return hash.ToString("x16", CultureInfo.InvariantCulture).Substring(0, 10);
        }
    }
}
