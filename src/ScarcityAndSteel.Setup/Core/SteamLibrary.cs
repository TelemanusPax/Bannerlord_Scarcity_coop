using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>What an appmanifest_*.acf says about an installed game.</summary>
    public sealed class AppManifest
    {
        public string InstallDir { get; set; }
        public string BuildId { get; set; }

        /// <summary>
        /// Steam has finished installing the game. Not while its first download runs, waits or has stopped; an update of an
        /// installed game doesn't change it.
        /// </summary>
        public bool IsInstalled { get; set; }

        public long BytesToDownload { get; set; }
        public long BytesDownloaded { get; set; }

        /// <summary>The Steam branch ("Betas" in the game's properties); empty or "public" is the normal release.</summary>
        public string BetaKey { get; set; }

        /// <summary>Steam has installed War Sails: a player on this PC has bought it (or shares it).</summary>
        public bool HasWarSails { get; set; }

        public bool IsPublicBranch => string.IsNullOrEmpty(BetaKey) ||
                                      string.Equals(BetaKey, "public", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Finds Steam libraries and games from Steam's own files.</summary>
    public static class SteamLibrary
    {
        /// <summary>
        /// The library folders listed in steamapps\libraryfolders.vdf, plus Steam's own folder, without duplicates.
        /// Reads both the current format ("0" { "path" "..." }) and the old one ("1" "D:\\SteamLibrary").
        /// </summary>
        public static List<string> LibraryPaths(string libraryFoldersVdf, string steamRoot)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Add(string path)
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                string normalized = Normalize(path);
                if (seen.Add(normalized)) result.Add(normalized);
            }

            Add(steamRoot);
            if (!string.IsNullOrEmpty(libraryFoldersVdf))
            {
                var root = KeyValues.Parse(libraryFoldersVdf);
                var block = root.Child("libraryfolders") ?? root.Child("LibraryFolders");
                if (block?.Children != null)
                {
                    foreach (var entry in block.Children)
                    {
                        if (!IsNumber(entry.Key)) continue;
                        Add(entry.Children != null ? entry["path"] : entry.Value);
                    }
                }
            }
            return result;
        }

        /// <summary>Reads an appmanifest_*.acf. The branch is in UserConfig, or MountedConfig in some Steam versions.</summary>
        public static AppManifest ParseAppManifest(string acf)
        {
            var state = KeyValues.Parse(acf).Child("AppState");
            if (state == null) return null;
            return new AppManifest
            {
                InstallDir = state["installdir"],
                BuildId = state["buildid"],
                // Bit 4 of the flags. A manifest without flags says nothing against the game.
                IsInstalled = state["StateFlags"] == null || (Number(state["StateFlags"]) & 4) != 0,
                BytesToDownload = Number(state["BytesToDownload"]),
                BytesDownloaded = Number(state["BytesDownloaded"]),
                HasWarSails = state.Child("InstalledDepots")?.Child(Pins.WarSailsDepot) != null,
                BetaKey = state.Child("UserConfig")?["BetaKey"] ?? state.Child("MountedConfig")?["BetaKey"],
            };
        }

        /// <summary>Steam writes paths with forward slashes in the registry; use the Windows form.</summary>
        public static string Normalize(string path)
        {
            string p = path.Trim().Replace('/', '\\');
            while (p.Length > 3 && p.EndsWith("\\", StringComparison.Ordinal)) p = p.Substring(0, p.Length - 1);
            try
            {
                return Path.GetFullPath(p);
            }
            catch (Exception)
            {
                return p;
            }
        }

        private static long Number(string s) =>
            long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out long number) ? number : 0;

        private static bool IsNumber(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
            {
                if (c < '0' || c > '9') return false;
            }
            return true;
        }
    }
}
