using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Where settings come from (DECISIONS S2, S3, S14).
    ///
    ///  * This machine's settings: Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini
    ///    (settings-middle-earth.ini with Tales from the Age of Men, see <see cref="GameWorld"/>), edited in the main menu (Scarcity &amp; Steel), in a campaign's settings screen or with the console. They are
    ///    global (S14, 1.7.2): the machine that runs a campaign (single-player, or the co-op server on the host's PC)
    ///    runs every campaign with them, new or loaded. A loaded save's own copy is replaced (the differences are
    ///    logged) and the next save stores them.
    ///  * The copy in the save (SnsCampaignBehavior) is how the host's settings reach co-op clients: the server sends
    ///    its campaign when a player joins, so every player runs with the host's settings; clients cannot change them.
    /// Missing keys always resolve to catalogue defaults, never to a local file, so all machines agree.
    /// </summary>
    public static class SettingsService
    {
        public static SettingsValues LocalDefaults { get; private set; } = SettingsValues.Defaults(GameWorld.Edition);

        public static bool InCampaign { get; private set; }

        public static bool CampaignHasSavedSettings { get; private set; }

        public static string LocalFilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Mount and Blade II Bannerlord", "Configs", "ScarcityAndSteel", GameWorld.Edition.SettingsFile);

        /// <summary>The settings file's name, for messages.</summary>
        public static string LocalFileName => GameWorld.Edition.SettingsFile;

        public static string Source
        {
            get
            {
                if (InCampaign && NetworkRole.IsCoopClient)
                    return CampaignHasSavedSettings ? "the host's campaign" : "your main-menu settings (the host's save had none)";
                return "your main-menu settings";
            }
        }

        public static void LoadLocalDefaults()
        {
            var path = LocalFilePath;
            var values = SettingsValues.Defaults(GameWorld.Edition);
            try
            {
                if (File.Exists(path))
                {
                    var warnings = new List<string>();
                    values = SettingsValues.Parse(File.ReadAllText(path, Encoding.UTF8), GameWorld.Edition, warnings);
                    foreach (var w in warnings) Log.Warn(LocalFileName + ": " + w);
                }

                // Rewrite so the file always lists every setting with its description (keeps the user's values).
                var text = values.Serialize(true);
                if (!File.Exists(path) || File.ReadAllText(path, Encoding.UTF8) != text)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, text, new UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                Log.Error("settings", ex, "loading " + path);
            }

            if (DevFlags.Autotest) values = WithTestValues(values);
            LocalDefaults = values;
            if (!InCampaign) Settings.Replace(values, "local defaults (" + path + ")");
            else if (NetworkRole.IsAuthority) Settings.Replace(values, "the main-menu settings, read again (" + path + ")");
        }

        /// <summary>A test run's own values (/sns_autotest_set:key=value;key=value), in memory only: the file keeps the user's.</summary>
        private static SettingsValues WithTestValues(SettingsValues values)
        {
            foreach (var part in (DevFlags.Value("/sns_autotest_set:") ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split('=');
                var def = pair.Length == 2 ? SettingsCatalog.Find(pair[0].Trim()) : null;
                if (def == null || !def.TryParse(pair[1].Trim(), out var value)) throw new ArgumentException("/sns_autotest_set: " + part);
                values = values.With(def.Key, value);
                Log.Info("[autotest] for this run " + def.Key + " = " + def.Format(values.Get(def.Key)) + ".");
            }

            return values;
        }

        /// <summary>
        /// Raised (on the caller's thread) when this machine's local defaults change: the personal settings (Interface,
        /// RTS camera, RTS commands) are read from them even inside a campaign and on co-op clients, where
        /// <see cref="Settings.Changed"/> does not fire for them.
        /// </summary>
        public static event Action LocalDefaultsChanged;

        private static void RaiseLocalDefaultsChanged()
        {
            try
            {
                LocalDefaultsChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error("settings", ex, "LocalDefaultsChanged handler");
            }
        }

        public static bool SaveLocalDefaults(SettingsValues values, out string error)
        {
            error = null;
            try
            {
                var path = LocalFilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, values.Serialize(true), new UTF8Encoding(false));
                LocalDefaults = values;
                RaiseLocalDefaultsChanged();
                if (!InCampaign) Settings.Replace(values, "local defaults (edited)");
                else if (NetworkRole.IsAuthority) Settings.Replace(values, "the main-menu settings (edited in the campaign)");
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Log.Error("settings", ex, "saving local defaults");
                return false;
            }
        }

        /// <summary>Game start of any campaign (new or loaded): start from local defaults until the save says otherwise.</summary>
        internal static void BeginCampaign()
        {
            InCampaign = true;
            CampaignHasSavedSettings = false;
            Settings.Replace(LocalDefaults, "local defaults at campaign start");
        }

        /// <summary>Called while a save loads, with the text stored by <see cref="SerializeForSave"/> (null if none).</summary>
        internal static void ApplyFromSave(string text)
        {
            var runsCampaign = NetworkRole.IsAuthority;
            if (string.IsNullOrWhiteSpace(text))
            {
                Log.Info("This save has no Scarcity & Steel settings yet; using " +
                         (runsCampaign ? "the main-menu settings" : "this machine's settings") + " (they are stored on the next save).");
                return;
            }

            CampaignHasSavedSettings = true;
            if (!runsCampaign)
            {
                // A co-op client runs with the host's settings, from the campaign the server sent (S3).
                var warnings = new List<string>();
                var saved = SettingsValues.Parse(text, GameWorld.Edition, warnings);
                foreach (var w in warnings) Log.Warn("Saved settings: " + w);
                Settings.Replace(saved, "the campaign save");
                return;
            }

            // Global settings (S14): this machine's settings replace the save's copy; the next save stores them.
            var savedCopy = SettingsValues.Parse(text, GameWorld.Edition);
            var changes = GlobalSettings.DescribeChanges(savedCopy, LocalDefaults, 40, out var total);
            Settings.Replace(GlobalSettings.ForLoadedCampaign(savedCopy, LocalDefaults, true), "the main-menu settings (they apply to every campaign)");
            Log.Info(total == 0
                ? "Settings: this save's copy matched the main-menu settings."
                : "Settings: " + total + " value(s) in this save's copy differed from the main-menu settings, which apply to every campaign " +
                  "(S14): " + string.Join("; ", changes) + (total > changes.Count ? "; and " + (total - changes.Count) + " more" : string.Empty) + ".");
        }

        internal static string SerializeForSave() => Settings.Current.Serialize(false);

        internal static void EndCampaign()
        {
            if (!InCampaign) return;
            InCampaign = false;
            CampaignHasSavedSettings = false;
            Settings.Replace(LocalDefaults, "local defaults (left campaign)");
        }

        public static bool CanEditCampaign(out string reason)
        {
            if (!InCampaign)
            {
                reason = "No campaign is running.";
                return false;
            }

            if (NetworkRole.IsCoopClient)
            {
                reason = "In co-op the host's settings apply to everyone. The host changes them in the main menu (Scarcity & Steel): " +
                         "they apply to every campaign the host plays or hosts, from the next time it is hosted.";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary>
        /// Changes the running campaign's settings (authority only). They are this machine's settings (S14), so they are
        /// written to settings.ini and apply to every campaign; the save stores them on the next save.
        /// </summary>
        public static bool TrySetCampaign(SettingsValues values, out string reason)
        {
            if (!CanEditCampaign(out reason)) return false;
            // The personal (Interface) settings stay this machine's own.
            foreach (var def in SettingsCatalog.All)
            {
                if (SettingsCatalog.IsPersonal(def)) values = values.With(def.Key, LocalDefaults.Get(def.Key));
            }

            if (!SaveLocalDefaults(values, out var error))
            {
                reason = LocalFileName + " could not be written: " + error;
                return false;
            }

            CampaignHasSavedSettings = true;
            return true;
        }
    }
}
