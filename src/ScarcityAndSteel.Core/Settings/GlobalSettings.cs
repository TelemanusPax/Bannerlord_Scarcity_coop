using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Settings
{
    /// <summary>
    /// The main-menu settings are global (DECISIONS S14, 1.7.2). The machine that runs a campaign (single-player, or the
    /// co-op server, which runs on the host's PC and reads the host's settings.ini) runs every campaign it starts or
    /// loads with this machine's settings, whatever the save carried; the next save stores them. A co-op client runs with
    /// the host's settings, from the save the server sends when the player joins (S3).
    /// </summary>
    public static class GlobalSettings
    {
        /// <summary>The settings a campaign runs with once its save has loaded.</summary>
        /// <param name="saved">The settings stored in the save, or null when it has none.</param>
        /// <param name="local">This machine's settings (settings.ini, edited in the main menu).</param>
        /// <param name="runsCampaign">True in single-player and on the co-op server; false on a co-op client.</param>
        public static SettingsValues ForLoadedCampaign(SettingsValues saved, SettingsValues local, bool runsCampaign) =>
            runsCampaign || saved == null ? local : saved;

        /// <summary>
        /// "key: old -> new" for every campaign setting that differs between <paramref name="from"/> and
        /// <paramref name="to"/>, in catalogue order and at most <paramref name="max"/> of them. The personal Interface
        /// settings are left out: they always come from this machine.
        /// </summary>
        /// <param name="total">How many campaign settings differ in all.</param>
        public static List<string> DescribeChanges(SettingsValues from, SettingsValues to, int max, out int total)
        {
            var lines = new List<string>();
            total = 0;
            if (from == null || to == null) return lines;
            foreach (var key in to.Differences(from))
            {
                var def = SettingsCatalog.Find(key);
                if (def == null || SettingsCatalog.IsPersonal(def)) continue;
                total++;
                if (lines.Count < max) lines.Add(key + ": " + def.Format(from.Get(key)) + " -> " + def.Format(to.Get(key)));
            }

            return lines;
        }
    }
}
