using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ScarcityAndSteel.Core.ControlGroups;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;

namespace ScarcityAndSteel.Features.ControlGroups
{
    /// <summary>
    /// Control-group presets live in a small text file per campaign and player hero on THIS machine:
    /// Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\ControlGroups\&lt;campaign&gt;__&lt;hero&gt;.txt.
    /// Not in the save: each co-op player edits and applies only their own presets (to their own troops, which their
    /// own machine simulates in battle), and the save stays untouched.
    /// </summary>
    internal static class PresetStore
    {
        private static string _key;
        private static ControlGroupPreset _preset;

        public static string Folder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "Mount and Blade II Bannerlord", "Configs", "ScarcityAndSteel", "ControlGroups");

        /// <summary>File name for the running campaign and local player hero, or null outside a campaign.</summary>
        public static string CurrentFileName()
        {
            var campaign = Campaign.Current;
            var hero = Hero.MainHero;
            if (campaign == null || hero == null) return null;
            return ControlGroupPreset.FileName(campaign.UniqueGameId, hero.StringId);
        }

        /// <summary>The presets of the running campaign's player hero (loaded on first use), or null outside a campaign.</summary>
        public static ControlGroupPreset Current
        {
            get
            {
                string key;
                try
                {
                    key = CurrentFileName();
                }
                catch (Exception ex)
                {
                    Log.Error("control-groups", ex, "preset key");
                    return null;
                }

                if (key == null) return null;
                if (key == _key && _preset != null) return _preset;
                _key = key;
                _preset = Load(Path.Combine(Folder, key));
                return _preset;
            }
        }

        public static string CurrentPath => _key == null ? null : Path.Combine(Folder, _key);

        public static bool Save(out string error)
        {
            error = null;
            var preset = _preset;
            var path = CurrentPath;
            if (preset == null || path == null)
            {
                error = "No campaign is running.";
                return false;
            }

            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(path, preset.Serialize(), new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("control-groups", ex, "saving " + path);
                error = ex.Message;
                return false;
            }
        }

        /// <summary>Forget the loaded presets (game end); the next use reloads them from disk.</summary>
        public static void Reset()
        {
            _key = null;
            _preset = null;
        }

        private static ControlGroupPreset Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return new ControlGroupPreset();
                var warnings = new List<string>();
                var preset = ControlGroupPreset.Parse(File.ReadAllText(path, Encoding.UTF8), warnings);
                foreach (var w in warnings) Log.Warn("Control-group presets (" + Path.GetFileName(path) + "): " + w);
                Log.Info("Control-group presets loaded: " + preset.Count + " troop(s) from " + path + ".");
                return preset;
            }
            catch (Exception ex)
            {
                Log.Error("control-groups", ex, "loading " + path);
                return new ControlGroupPreset();
            }
        }
    }
}
