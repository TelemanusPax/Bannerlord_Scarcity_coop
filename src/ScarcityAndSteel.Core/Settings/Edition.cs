using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Settings
{
    /// <summary>
    /// The world this game plays in (DECISIONS ME1). The mod and its settings catalogue are the same in every world; an
    /// edition says which settings have another default there, and which features stay off because the world's own mod
    /// brings its own version of them. The game decides the edition once, at module load, from the modules that run.
    /// </summary>
    public sealed partial class Edition
    {
        private readonly Dictionary<string, double> _defaults = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly List<KeyValuePair<string, string>> _replaced = new List<KeyValuePair<string, string>>();

        private Edition(string id, string name, string settingsFile)
        {
            Id = id;
            Name = name;
            SettingsFile = settingsFile;
        }

        /// <summary>Stable id used in logs and messages between players' games.</summary>
        public string Id { get; }

        public string Name { get; }

        /// <summary>This machine's settings file. Each edition has its own, so one world's choices don't reach the other.</summary>
        public string SettingsFile { get; }

        /// <summary>Settings whose default differs from the catalogue's, by key.</summary>
        public IReadOnlyDictionary<string, double> Defaults => _defaults;

        /// <summary>
        /// The features that give way: a key, or a prefix that stands for every key below it ("skills.pool" for
        /// "skills.pool.enabled" and the rest), and what the world's mod has in its place.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, string>> Replaced => _replaced;

        /// <summary>What a setting is when nobody changed it: off for a feature that gives way, else this world's default.</summary>
        public double DefaultOf(SettingDef def)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (def.Kind == SettingKind.Bool && ReplacedBy(def.Key) != null) return 0;
            return _defaults.TryGetValue(def.Key, out var value) ? def.Normalize(value) : def.Default;
        }

        /// <summary>What the world's mod has in place of this setting's feature, or null when the setting counts here.</summary>
        public string ReplacedBy(string key)
        {
            if (key == null) return null;
            foreach (var entry in _replaced)
            {
                if (key.StartsWith(entry.Key, StringComparison.Ordinal) &&
                    (key.Length == entry.Key.Length || key[entry.Key.Length] == '.')) return entry.Value;
            }

            return null;
        }

        /// <summary>True when the setting does something in this world.</summary>
        public bool Uses(string key) => ReplacedBy(key) == null;

        private Edition Default(string key, double value)
        {
            _defaults.Add(key, value);
            return this;
        }

        private Edition Default(string key, bool value) => Default(key, value ? 1 : 0);

        private Edition GivesWay(string keyOrPrefix, string to)
        {
            _replaced.Add(new KeyValuePair<string, string>(keyOrPrefix, to));
            return this;
        }

        public override string ToString() => Name;
    }
}
