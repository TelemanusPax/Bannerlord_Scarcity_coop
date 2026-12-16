using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Settings;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Developer console (Alt+~) commands: sns.status, sns.settings, sns.set, sns.reset, sns.save_defaults,
    /// sns.reload_defaults. sns.set and sns.reset change this machine's settings (settings.ini), which are global
    /// (DECISIONS S14): a campaign this machine runs (single-player or Coop server) takes them at once; a Coop client
    /// keeps the host's settings for the campaign.
    /// </summary>
    public static class ConsoleCommands
    {
        [CommandLineFunctionality.CommandLineArgumentFunction("status", "sns")]
        public static string Status(List<string> args)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Scarcity & Steel " + typeof(ConsoleCommands).Assembly.GetName().Version);
            sb.AppendLine("World: " + GameWorld.Edition.Name);
            sb.AppendLine("Role: " + NetworkRole.Name + " (" + NetworkRole.CoopState + ")" +
                          "; authority: " + NetworkRole.IsAuthority);
            sb.AppendLine("Settings: " + SettingsService.Source + ", fingerprint " + Settings.Current.Fingerprint() +
                          "; local defaults " + SettingsService.LocalDefaults.Fingerprint());
            sb.AppendLine("Harmony patch classes: " + FeatureHost.PatchClassesApplied + " applied, " +
                          FeatureHost.PatchClassesFailed + " failed");
            foreach (var failure in FeatureHost.PatchFailures) sb.AppendLine("  failed: " + failure);
            foreach (var f in FeatureHost.Features)
            {
                string extra = null;
                try
                {
                    extra = f.Describe();
                }
                catch (Exception ex)
                {
                    extra = "Describe failed: " + ex.Message;
                }

                sb.AppendLine("  " + (f.Enabled ? "[on]  " : "[off] ") + f.Id + (extra != null ? " - " + extra : string.Empty));
            }

            sb.AppendLine("Log: " + Log.FilePath);
            sb.Append("Local defaults file: " + SettingsService.LocalFilePath);
            return sb.ToString();
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("settings", "sns")]
        public static string List(List<string> args)
        {
            var filter = args != null && args.Count > 0 ? args[0] : null;
            var sb = new StringBuilder();
            sb.AppendLine("Settings in force, from " + SettingsService.Source + " (* = not default). Filter: " + (filter ?? "none"));
            foreach (var def in SettingsCatalog.All)
            {
                if (filter != null && def.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0 &&
                    def.Area.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!GameWorld.Edition.Uses(def.Key)) continue;
                var value = Settings.Current.Get(def.Key);
                sb.AppendLine((Settings.Current.IsDefault(def.Key) ? "  " : "* ") + def.Key + " = " + def.Format(value) +
                              "   (" + def.DescribeRange() + "; default " + def.Format(GameWorld.Edition.DefaultOf(def)) + ")");
            }

            return sb.ToString();
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("set", "sns")]
        public static string Set(List<string> args)
        {
            if (args == null || args.Count < 2) return "Usage: sns.set <key> <value>   (see sns.settings)";
            var def = SettingsCatalog.Find(args[0]);
            if (def == null) return "Unknown setting '" + args[0] + "'.";
            if (!GameWorld.Edition.Uses(def.Key)) return NotUsedHere(def);
            var raw = string.Join(" ", args.Skip(1));
            if (!def.TryParse(raw, out var value)) return "'" + raw + "' is not valid for " + def.Key + " (" + def.DescribeRange() + ").";
            return Apply(Settings.Current.With(def.Key, value), def.Key + " = " + def.Format(value));
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("reset", "sns")]
        public static string Reset(List<string> args)
        {
            if (args == null || args.Count == 0) return "Usage: sns.reset <key> | sns.reset all";
            if (string.Equals(args[0], "all", StringComparison.OrdinalIgnoreCase))
                return Apply(SettingsValues.Defaults(GameWorld.Edition), "all settings reset to defaults");
            var def = SettingsCatalog.Find(args[0]);
            if (def == null) return "Unknown setting '" + args[0] + "'.";
            if (!GameWorld.Edition.Uses(def.Key)) return NotUsedHere(def);
            var value = GameWorld.Edition.DefaultOf(def);
            return Apply(Settings.Current.With(def.Key, value), def.Key + " reset to " + def.Format(value));
        }

        private static string NotUsedHere(SettingDef def) =>
            def.Key + " does nothing in " + GameWorld.Edition.Name + ": " + GameWorld.Edition.ReplacedBy(def.Key) + " takes its place.";

        [CommandLineFunctionality.CommandLineArgumentFunction("save_defaults", "sns")]
        public static string SaveDefaults(List<string> args)
        {
            return SettingsService.SaveLocalDefaults(Settings.Current, out var error)
                ? "Settings in force saved to " + SettingsService.LocalFilePath + ": they apply to every campaign this PC plays or hosts."
                : "Could not save: " + error;
        }

        [CommandLineFunctionality.CommandLineArgumentFunction("reload_defaults", "sns")]
        public static string ReloadDefaults(List<string> args)
        {
            SettingsService.LoadLocalDefaults();
            if (SettingsService.InCampaign && NetworkRole.IsCoopClient)
            {
                return SettingsService.LocalFileName + " read again (fingerprint " + SettingsService.LocalDefaults.Fingerprint() +
                       "). This co-op campaign keeps the host's settings.";
            }

            return SettingsService.LocalFileName + " read again and applied (fingerprint " + SettingsService.LocalDefaults.Fingerprint() + ").";
        }

        private static string Apply(SettingsValues values, string what)
        {
            if (SettingsService.InCampaign)
            {
                return SettingsService.TrySetCampaign(values, out var reason)
                    ? what + ": in force now and saved in " + SettingsService.LocalFileName + " for every campaign this PC plays or hosts."
                    : "Not changed: " + reason;
            }

            return SettingsService.SaveLocalDefaults(values, out var error)
                ? what + " in " + SettingsService.LocalFileName + ", for every campaign this PC plays or hosts."
                : "Not changed: " + error;
        }
    }
}
