using System;
using System.Linq;
using ScarcityAndSteel.Core.Settings;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Stores the settings in force in the save (one string, so the save stays loadable without the mod) and tells the
    /// player which settings are in force. On loading, the machine that runs the campaign replaces that copy with its own
    /// settings, which are global (DECISIONS S14); a co-op client keeps it: the server sends its campaign when a player
    /// joins, which is how the host's settings reach every player.
    /// </summary>
    internal sealed class SnsCampaignBehavior : CampaignBehaviorBase
    {
        private const string SettingsKey = "sns_settings_v1";

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                var text = dataStore.IsSaving ? SettingsService.SerializeForSave() : null;
                SavedTextStore.Sync(dataStore, SettingsKey, ref text);
                if (dataStore.IsLoading) SettingsService.ApplyFromSave(text);
            }
            catch (Exception ex)
            {
                Log.Error("settings", ex, "SyncData");
            }
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            var current = Settings.Current;
            // Personal settings (hotkeys, settings screen) always come from this machine; they never differ from the host's.
            var differences = current.Differences(SettingsService.LocalDefaults).Count(key => !SettingsCatalog.IsPersonal(key));
            var text = "Scarcity & Steel " + typeof(SnsCampaignBehavior).Assembly.GetName().Version.ToString(3) +
                       ": settings: " + SettingsService.Source + " (fingerprint " + current.Fingerprint() + ")";
            if (NetworkRole.IsCoopClient && differences > 0)
            {
                text += "; " + differences + " value(s) differ from your local defaults and the host's apply";
            }

            Log.Info(text + ". Role " + NetworkRole.Name + ".");
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                var color = NetworkRole.IsCoopClient && differences > 0 ? Colors.Yellow : Colors.Green;
                InformationManager.DisplayMessage(new InformationMessage(text + ".", color));
                if (current.GetBool(K.GeneralDebugLog))
                {
                    InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel log: " + Log.FilePath));
                }
            }
            catch (Exception ex)
            {
                Log.Error("settings", ex, "session message");
            }
        }
    }
}
