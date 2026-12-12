using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Saves;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Definition;
using TaleWorlds.SaveSystem.Save;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Saves the running campaign to memory and checks that the game could load the result (DECISIONS S12, S13). It
    /// follows what a save does: the campaign's OnBeforeSave event (every behaviour, the mod's included, hands over its
    /// data), then the game's SaveContext. No save driver is involved, so nothing is written anywhere, and Game.Save
    /// (blocked in test runs, and where Coop writes its session file) is not called. Every archive of the result must
    /// read as the game reads it, which also means no saved string is over the format's limit. Logs the pieces each
    /// long mod text was saved in, and how many texts the save repair read whole when this campaign was loaded. A
    /// failure is logged as an error, which fails the run.
    /// </summary>
    internal static class AutotestSaveCheck
    {
        private const string PartsSuffix = "#parts";

        public static void Run(string when)
        {
            if (!NetworkRole.IsAuthority || Game.Current == null || Campaign.Current == null) return;
            try
            {
                if (SaveRepairPatch.RepairedStrings > 0)
                    Log.Info("[autotest] save repair: loading this campaign read " + SaveRepairPatch.RepairedStrings +
                             " text(s) whole that were longer than the save format allows.");

                var definitions = AccessTools.Field(typeof(SaveManager), "_definitionContext")?.GetValue(null) as DefinitionContext;
                if (definitions == null)
                {
                    definitions = new DefinitionContext();
                    definitions.FillWithCurrentTypes();
                }

                var watch = Stopwatch.StartNew();
                CampaignEventDispatcher.Instance.OnBeforeSave();
                var context = new SaveContext(definitions);
                if (!context.Save(Game.Current, new MetaData(), out var error))
                {
                    Log.Error("dev.autotest", "in-memory save (" + when + ") failed: " + error);
                    return;
                }

                var data = context.SaveData;
                var problems = new List<string>();
                var objects = Count(data.ObjectData, problems, "object");
                var containers = Count(data.ContainerData, problems, "container");
                var strings = SaveArchive.Read(data.Strings);
                if (strings == null) problems.Add("the string table");

                var longest = 0;
                var pieces = new List<string>();
                if (strings != null)
                {
                    foreach (var entry in strings.Entries)
                    {
                        longest = Math.Max(longest, entry.Length - 4);
                        var text = entry.Length <= 64 ? SaveArchive.ReadString(data.Strings, entry) : null;
                        if (text != null && text.StartsWith("sns_", StringComparison.Ordinal) && text.EndsWith(PartsSuffix, StringComparison.Ordinal))
                            pieces.Add(text.Substring(0, text.Length - PartsSuffix.Length));
                    }
                }

                var summary = "in-memory save (" + when + ", " + watch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s): " +
                              objects + " object and " + containers + " container archives and the string table (" + (strings?.Entries.Length ?? 0) +
                              " strings, the longest " + longest.ToString("N0", CultureInfo.InvariantCulture) + " bytes; the limit is " +
                              SavedText.MaxStringBytes.ToString("N0", CultureInfo.InvariantCulture) + ")";
                var split = pieces.Count == 0 ? "no mod text needed pieces" : "saved in pieces: " + string.Join(", ", pieces.OrderBy(p => p, StringComparer.Ordinal));
                if (problems.Count == 0) Log.Info("[autotest] " + summary + " all read as the game reads them; " + split + ".");
                else Log.Error("dev.autotest", summary + ": the game could not read " + string.Join(", ", problems) + ".");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "in-memory save check (" + when + ")");
            }
        }

        private static int Count(byte[][] archives, List<string> problems, string kind)
        {
            if (archives == null) return 0;
            var unreadable = archives.Count(a => !SaveArchive.ReadsAsWritten(a));
            if (unreadable > 0) problems.Add(unreadable + " " + kind + " archive(s)");
            return archives.Length;
        }
    }
}
