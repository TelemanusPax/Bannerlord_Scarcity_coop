using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Where settings come from.
    ///
    ///  * Local defaults: Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini on this
    ///    machine. Used outside campaigns and copied into every NEW campaign.
    ///  * Campaign settings: stored in the save (SnsCampaignBehavior). A loaded campaign always uses its own copy.
    ///    In co-op the server creates or loads the campaign and clients receive the server's save when they join,
    ///    so every player runs with the host's settings; clients cannot change them.
    /// Missing keys always resolve to catalogue defaults, never to a local file, so all machines agree.
    /// </summary>
    public static class SettingsService
    {
        public static SettingsValues LocalDefaults { get; private set; } = SettingsValues.Defaults();

        public static bool InCampaign { get; private set; }

        public static bool CampaignHasSavedSettings { get; private set; }

        public static string LocalFilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Mount and Blade II Bannerlord", "Configs", "ScarcityAndSteel", "settings.ini");

        public static string Source
        {
            get
            {
                if (!InCampaign) return "local defaults";
                if (CampaignHasSavedSettings) return NetworkRole.IsCoopClient ? "the host's campaign" : "this campaign's save";
                return "local defaults (new campaign)";
            }
        }

        public static void LoadLocalDefaults()
        {
            var path = LocalFilePath;
            var values = SettingsValues.Defaults();
            try
            {
                if (File.Exists(path))
                {
                    var warnings = new List<string>();
                    values = SettingsValues.Parse(File.ReadAllText(path, Encoding.UTF8), warnings);
                    foreach (var w in warnings) Log.Warn("settings.ini: " + w);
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

            LocalDefaults = values;
            if (!InCampaign) Settings.Replace(values, "local defaults (" + path + ")");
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
                if (!InCampaign) Settings.Replace(values, "local defaults (edited)");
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
        /// <summary>
        /// The settings text of the save this campaign was loaded from (null for a new campaign or a save without one):
        /// lets a feature read a removed key's old value once, e.g. an old save's ammo.troops_per_supply (AT28).
        /// </summary>
        internal static string SavedText { get; private set; }

        internal static void ApplyFromSave(string text)
        {
            SavedText = text;
            if (string.IsNullOrWhiteSpace(text))
            {
                Log.Info("This save has no Scarcity & Steel settings yet; using local defaults (they are stored on the next save).");
                return;
            }

            var warnings = new List<string>();
            var values = SettingsValues.Parse(text, warnings);
            foreach (var w in warnings) Log.Warn("Saved settings: " + w);
            CampaignHasSavedSettings = true;
            Settings.Replace(values, "the campaign save");
        }

        internal static string SerializeForSave() => Settings.Current.Serialize(false);

        internal static void EndCampaign()
        {
            if (!InCampaign) return;
            InCampaign = false;
            CampaignHasSavedSettings = false;
            SavedText = null;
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
                reason = "In co-op the host's settings apply to everyone. The host changes them by loading this campaign in single-player "
                         + "(without hosting) and saving it there; new campaigns start from the main-menu settings (Scarcity & Steel) or settings.ini.";
                return false;
            }

            reason = null;
            return true;
        }

        /// <summary>Changes the running campaign's settings (authority only). Stored in the save on the next save.</summary>
        public static bool TrySetCampaign(SettingsValues values, out string reason)
        {
            if (!CanEditCampaign(out reason)) return false;
            CampaignHasSavedSettings = true;
            Settings.Replace(values, "an in-campaign change");
            return true;
        }
    }
}
