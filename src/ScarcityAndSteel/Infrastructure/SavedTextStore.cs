using System.Collections.Generic;
using ScarcityAndSteel.Core.Saves;
using TaleWorlds.CampaignSystem;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Saves and loads a feature's campaign text through the behaviour's data store in pieces the save format can hold
    /// (<see cref="SavedText"/>, DECISIONS S12). Every behaviour that keeps its state as text uses this instead of a
    /// single SyncData call. Reads saves made before 1.5.0, which hold the whole text under the key.
    /// </summary>
    internal static class SavedTextStore
    {
        public static void Sync(IDataStore dataStore, string key, ref string text)
        {
            if (dataStore.IsSaving)
            {
                var pieces = SavedText.Split(text);
                var first = pieces[0];
                dataStore.SyncData(key, ref first);
                if (pieces.Count <= 1) return;
                int count = pieces.Count;
                dataStore.SyncData(SavedText.CountKey(key), ref count);
                for (int i = 1; i < pieces.Count; i++)
                {
                    var piece = pieces[i];
                    dataStore.SyncData(SavedText.PartKey(key, i), ref piece);
                }

                return;
            }

            string head = null;
            dataStore.SyncData(key, ref head);
            int parts = 1;
            dataStore.SyncData(SavedText.CountKey(key), ref parts);
            if (parts <= 1)
            {
                text = head;
                return;
            }

            var loaded = new List<string>(parts) { head };
            for (int i = 1; i < parts; i++)
            {
                string piece = null;
                if (!dataStore.SyncData(SavedText.PartKey(key, i), ref piece) || piece == null)
                {
                    Log.Warn("[save] " + key + ": piece " + i + " of " + parts + " is missing from the save; that state starts empty.");
                    text = null;
                    return;
                }

                loaded.Add(piece);
            }

            text = SavedText.Join(loaded);
        }
    }
}
