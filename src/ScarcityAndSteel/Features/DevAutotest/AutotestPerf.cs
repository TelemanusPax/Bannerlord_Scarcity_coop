using System;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Measured battles (/sns_autotest_perf, DECISIONS PF1, LAG.md): each field battle sets the game's battle size to the
    /// next entry of /sns_autotest_battlesizes:300,600,1000 (the closest size the game offers), the armies grow to fill it,
    /// the battle runs at normal speed until /sns_autotest_perfwindow:N seconds (default 60) into the fighting (from the
    /// first casualty; at most <see cref="ApproachCapSeconds"/> before it) while the battle performance log records it,
    /// and the test then retreats. None of the feature checks run: the battle is fought as in normal
    /// play. With /sns_autotest_vanilla the mod's features and patches are off as well, the game on its own.
    /// </summary>
    internal static class AutotestPerf
    {
        public static readonly bool Enabled = DevFlags.Autotest && DevFlags.Has("/sns_autotest_perf");

        public static readonly int WindowSeconds = DevFlags.Int("/sns_autotest_perfwindow:", 60);

        /// <summary>Real seconds a measured battle may take to come to blows before the test gives up waiting.</summary>
        public const int ApproachCapSeconds = 150;

        private static readonly int[] Sizes = ParseSizes(DevFlags.Value("/sns_autotest_battlesizes:"));

        /// <summary>Share of the test army each side gets so the battle size is filled: 595 men at share 1.</summary>
        public static float ArmyShare(int battleSize) => battleSize <= 0 ? 1f : Math.Max(1f, battleSize / 500f);

        /// <summary>Sets the game's battle size for this battle; returns a line for the log.</summary>
        public static string ApplyBattleSize(int battleNumber, out int size)
        {
            var requested = Sizes.Length == 0 ? 0 : Sizes[(battleNumber - 1) % Sizes.Length];
            var table = AccessTools.Field(typeof(BannerlordConfig), "_battleSizes")?.GetValue(null) as int[];
            if (requested > 0 && table != null && table.Length > 0)
            {
                var best = 0;
                for (var i = 1; i < table.Length; i++)
                {
                    if (Math.Abs(table[i] - requested) < Math.Abs(table[best] - requested)) best = i;
                }

                BannerlordConfig.BattleSize = best;
            }

            size = BannerlordConfig.GetRealBattleSize();
            return "measured battle: battle size " + size + (requested > 0 ? " (requested " + requested + ")" : " (the game's setting)") +
                   ", the game's sizes " + (table == null ? "?" : string.Join("/", table.Select(v => v.ToString(CultureInfo.InvariantCulture)))) +
                   ", reinforcement waves " + BannerlordConfig.GetReinforcementWaveCount() + ", army share " +
                   ArmyShare(size).ToString("0.0#", CultureInfo.InvariantCulture) + (DevFlags.Vanilla ? ", mod features off (baseline)" : ", mod features on") + ".";
        }

        private static int[] ParseSizes(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return new int[0];
            return text.Split(new[] { ',', ';', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0)
                .Where(v => v > 0)
                .ToArray();
        }
    }
}
