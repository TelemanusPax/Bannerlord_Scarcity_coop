using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Saves;
using TaleWorlds.SaveSystem;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Loads saves that a mod text over the save format's limit broke (DECISIONS S13). Up to 1.4.0 the mod saved each
    /// feature's state as one string; the game describes each saved string's size in 16 bits, so a string over 32,767
    /// bytes (the volunteer refill schedule of a long campaign) made the whole save unreadable ("Array dimensions
    /// exceeded supported range.", then "Could not load the game!"). The data itself is all in the file.
    ///
    /// This prefix on the game's ArchiveDeserializer.LoadFrom leaves every archive the game can read to the game
    /// (<see cref="SaveArchive.ReadsAsWritten"/>). For one it can't, it reads the archive with each over-long string
    /// taken whole (<see cref="SaveArchive.Recover"/>, accepted only if the whole archive then reads to its last byte)
    /// and builds the same folders and entries the game would. Otherwise the game's own reader runs and fails as before.
    /// Saves made from 1.5.0 split long text (<see cref="SavedTextStore"/>), so a save needs this once. No setting: it
    /// only acts on a save the game would refuse. ArchiveDeserializer is internal to the game's save library, so the
    /// target and its root folder are found by name.
    /// </summary>
    [HarmonyPatch]
    internal static class SaveRepairPatch
    {
        private const string ArchiveType = "TaleWorlds.SaveSystem.ArchiveDeserializer";
        private static int _repairedStrings;
        private static MethodInfo _rootFolder;

        private static MethodBase TargetMethod()
        {
            var type = typeof(SaveEntryFolder).Assembly.GetType(ArchiveType, false);
            _rootFolder = type == null ? null : AccessTools.PropertyGetter(type, "RootFolder");
            return type == null ? null : AccessTools.Method(type, "LoadFrom", new[] { typeof(byte[]) });
        }

        /// <summary>Strings read whole since the game started (for the log and the autotest).</summary>
        internal static int RepairedStrings => _repairedStrings;

        private static bool Prefix(object __instance, byte[] binaryArchive)
        {
            try
            {
                if (__instance == null || binaryArchive == null || SaveArchive.ReadsAsWritten(binaryArchive)) return true;
                var layout = SaveArchive.Recover(binaryArchive);
                if (layout == null) return true;
                if (!(_rootFolder?.Invoke(__instance, null) is SaveEntryFolder root))
                {
                    Log.Error("save", "The save holds text longer than the game's save format allows, and the game's save reader has changed, so it can't be read whole.");
                    return true;
                }

                Build(root, binaryArchive, layout);
                _repairedStrings += layout.Repaired;
                Log.Warn("[save] The save holds " + layout.Repaired + " text(s) longer than the game's save format allows (the longest " +
                         layout.LongestRepaired.ToString("N0", CultureInfo.InvariantCulture) + " bytes; the limit is " +
                         SaveArchive.MaxEntryBytes.ToString("N0", CultureInfo.InvariantCulture) +
                         "), which the game could not load. Read whole; saves from this version store long text in pieces.");
                return false;
            }
            catch (Exception ex)
            {
                Log.Error("save", ex, "ArchiveDeserializer.LoadFrom repair");
                return true;
            }
        }

        /// <summary>The game's LoadFrom, from a layout: folders first, then entries, attached as the game attaches them.</summary>
        private static void Build(SaveEntryFolder root, byte[] data, SaveArchive.Layout layout)
        {
            var folders = new Dictionary<int, SaveEntryFolder>();
            foreach (var record in layout.Folders)
            {
                var folder = new SaveEntryFolder(record.ParentGlobalId, record.GlobalId,
                    new FolderId(record.LocalId, (SaveFolderExtension)record.Extension), 3);
                folders.Add(folder.GlobalId, folder);
            }

            var entries = new List<SaveEntry>(layout.Entries.Length);
            foreach (var record in layout.Entries)
            {
                var bytes = new byte[record.Length];
                Array.Copy(data, record.Offset, bytes, 0, record.Length);
                entries.Add(SaveEntry.CreateFrom(record.FolderId, new EntryId(record.Id, (SaveEntryExtension)record.Extension), bytes));
            }

            foreach (var folder in folders.Values)
            {
                if (folder.ParentGlobalId != -1) folders[folder.ParentGlobalId].AddChildFolderEntry(folder);
                else root.AddChildFolderEntry(folder);
            }

            foreach (var entry in entries)
            {
                if (entry.FolderId != -1) folders[entry.FolderId].AddEntry(entry);
                else root.AddEntry(entry);
            }
        }
    }
}
