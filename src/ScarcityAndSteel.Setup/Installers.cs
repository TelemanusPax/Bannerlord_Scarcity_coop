using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    /// <summary>Where the setup keeps its log, downloads, backups and staging folders.</summary>
    internal sealed class SetupPaths
    {
        public SetupPaths(string dataDir)
        {
            DataDir = Path.GetFullPath(dataDir);
            Stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        }

        public string DataDir { get; }
        public string Stamp { get; }
        public string Downloads => Path.Combine(DataDir, "downloads");
        public string Backups => Path.Combine(DataDir, "backup", Stamp);
        public string Staging => Path.Combine(DataDir, "staging");

        public static string Default() => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScarcityAndSteelSetup");
    }

    /// <summary>The copy of Scarcity &amp; Steel built into this setup (an embedded zip of the module folder).</summary>
    internal static class ModPayload
    {
        private const string Resource = "ScarcityAndSteel.zip";
        private static Dictionary<string, string> _manifest;
        private static ModuleInfo _info;

        private static ZipArchive Open()
        {
            var stream = typeof(ModPayload).Assembly.GetManifestResourceStream(Resource)
                         ?? throw new InvalidOperationException("This setup has no copy of the mod built in.");
            return new ZipArchive(stream, ZipArchiveMode.Read);
        }

        public static Dictionary<string, string> Manifest()
        {
            if (_manifest != null) return _manifest;
            var map = FileManifest.NewMap();
            using (var zip = Open())
            {
                foreach (var entry in Files(zip))
                {
                    using (var stream = entry.Open())
                    {
                        map[FileManifest.NormalizePath(entry.FullName)] = FileManifest.Sha256(stream);
                    }
                }
            }
            return _manifest = map;
        }

        /// <summary>
        /// A short id of the built-in mod files, shown so both players can see they run the same mod: the version
        /// number stays the same between builds, the files don't.
        /// </summary>
        public static string BuildId() => FileManifest.Sha256(Encoding.UTF8.GetBytes(FileManifest.Format(Manifest()))).Substring(0, 8);

        public static ModuleInfo Info()
        {
            if (_info != null) return _info;
            using (var zip = Open())
            {
                var entry = Files(zip).First(e => string.Equals(FileManifest.NormalizePath(e.FullName), "SubModule.xml",
                    StringComparison.OrdinalIgnoreCase));
                using (var reader = new StreamReader(entry.Open()))
                {
                    return _info = ModuleFiles.ParseSubModule(reader.ReadToEnd());
                }
            }
        }

        public static void ExtractTo(string folder)
        {
            using (var zip = Open())
            {
                Archive.Extract(zip, null, folder);
            }
        }

        private static IEnumerable<ZipArchiveEntry> Files(ZipArchive zip) =>
            zip.Entries.Where(e => !e.FullName.EndsWith("/", StringComparison.Ordinal) &&
                                   !e.FullName.EndsWith("\\", StringComparison.Ordinal));
    }

    /// <summary>The pinned Coop release: its checksum list (embedded), the download and the extraction.</summary>
    internal static class CoopRelease
    {
        private static Dictionary<string, string> _manifest;

        public static Dictionary<string, string> Manifest()
        {
            if (_manifest != null) return _manifest;
            using (var stream = typeof(CoopRelease).Assembly.GetManifestResourceStream("coop.sha256")
                                ?? throw new InvalidOperationException("This setup has no Coop checksum list built in."))
            using (var reader = new StreamReader(stream))
            {
                return _manifest = FileManifest.Parse(reader.ReadToEnd());
            }
        }

        /// <summary>
        /// A verified copy of the release zip: the one given, the one downloaded earlier, or a new download from GitHub.
        /// Anything that doesn't match the pinned SHA-256 is refused.
        /// </summary>
        public static string EnsureZip(SetupPaths paths, string givenZip)
        {
            if (givenZip != null)
            {
                string given = Path.GetFullPath(givenZip);
                if (!File.Exists(given)) throw new FileNotFoundException("No file at " + given);
                if (!IsPinnedZip(given)) throw new InvalidDataException(given + " is not " + Pins.CoopZipName + " (its checksum differs).");
                Ui.Detail("Using " + given + ".");
                return given;
            }

            string target = Path.Combine(paths.Downloads, Pins.CoopZipName);
            if (File.Exists(target) && IsPinnedZip(target))
            {
                Ui.Detail("Using the copy downloaded earlier: " + target);
                return target;
            }

            Directory.CreateDirectory(paths.Downloads);
            string part = target + ".part";
            Ui.Detail("Downloading " + Pins.CoopZipUrl);
            try
            {
                Download(Pins.CoopZipUrl, part);
                if (!IsPinnedZip(part))
                {
                    throw new InvalidDataException("The downloaded file doesn't match Coop " + Pins.CoopVersion +
                                                   "'s checksum, so setup won't use it. Try again later, or download it from " +
                                                   Pins.CoopReleasePage + " and pass it with --coop-zip.");
                }
                if (File.Exists(target)) File.Delete(target);
                File.Move(part, target);
            }
            finally
            {
                if (File.Exists(part)) File.Delete(part);
            }
            Ui.Detail("Downloaded and checked: " + target);
            return target;
        }

        public static void ExtractTo(string zipPath, string folder)
        {
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                Archive.Extract(zip, Pins.CoopZipFolder, folder);
            }
        }

        private static bool IsPinnedZip(string path)
        {
            if (new FileInfo(path).Length != Pins.CoopZipSize) return false;
            using (var stream = File.OpenRead(path))
            {
                return string.Equals(FileManifest.Sha256(stream), Pins.CoopZipSha256, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static void Download(string url, string path)
        {
            // .NET 4.7+ uses Windows' TLS defaults; only an old explicit setting could leave TLS 1.2 out.
            if (ServicePointManager.SecurityProtocol != SecurityProtocolType.SystemDefault &&
                (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12) == 0)
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }

            using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(15) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ScarcityAndSteel-Setup/" + Program.Version);
                using (var response = client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new IOException("GitHub answered " + (int)response.StatusCode + " " + response.ReasonPhrase +
                                              " for " + url + ".");
                    }
                    long total = response.Content.Headers.ContentLength ?? Pins.CoopZipSize;
                    using (var input = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
                    using (var output = File.Create(path))
                    {
                        var buffer = new byte[81920];
                        long done = 0;
                        int shown = -1;
                        int read;
                        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            output.Write(buffer, 0, read);
                            done += read;
                            if (done > Pins.CoopZipSize * 2) throw new InvalidDataException("The download is much larger than expected.");
                            int percent = (int)Math.Min(100, done * 100 / Math.Max(1, total));
                            if (percent / 10 != shown)
                            {
                                shown = percent / 10;
                                Console.Write("\r        " + percent + "% of " + Checks.Megabytes(total) + " MB   ");
                            }
                        }
                        Console.WriteLine();
                    }
                }
            }
        }
    }

    /// <summary>Installs module folders into the game: stage, check, back up the old folder, copy in.</summary>
    internal static class ModuleInstaller
    {
        public static void InstallCoop(string gameDir, string zipPath, SetupPaths paths)
        {
            string staged = NewStaging(paths, Pins.CoopId);
            try
            {
                CoopRelease.ExtractTo(zipPath, staged);
                var diff = FileManifest.Compare(CoopRelease.Manifest(), FileManifest.Compute(staged));
                if (diff.NeedsReinstall || diff.Extra.Count > 0)
                {
                    throw new InvalidDataException("The Coop zip doesn't hold the expected files (" + diff.Summary() + ").");
                }
                Replace(gameDir, Pins.CoopId, staged, paths, null);
            }
            finally
            {
                FolderOps.DeleteDirectory(staged);
            }
        }

        public static void InstallMod(string gameDir, SetupPaths paths)
        {
            string staged = NewStaging(paths, Pins.ModId);
            try
            {
                ModPayload.ExtractTo(staged);
                var diff = FileManifest.Compare(ModPayload.Manifest(), FileManifest.Compute(staged));
                if (diff.NeedsReinstall || diff.Extra.Count > 0)
                {
                    throw new InvalidDataException("The mod built into this setup didn't unpack correctly (" + diff.Summary() + ").");
                }
                string marker = "Installed by ScarcityAndSteel-Setup " + Program.Version + " on " +
                                DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ".";
                Replace(gameDir, Pins.ModId, staged, paths, marker);
            }
            finally
            {
                FolderOps.DeleteDirectory(staged);
            }
        }

        /// <summary>Removes the download block from every file of the two modules; returns how many were blocked.</summary>
        public static int UnblockModules(string gameDir)
        {
            int count = 0;
            foreach (var id in new[] { Pins.CoopId, Pins.ModId })
            {
                string folder = ModuleFolder(gameDir, id);
                if (!Directory.Exists(folder) || FolderOps.IsLink(folder)) continue;
                foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (!Platform.IsBlocked(file)) continue;
                    Platform.Unblock(file);
                    count++;
                }
            }
            return count;
        }

        public static string ModuleFolder(string gameDir, string id) => Path.Combine(gameDir, "Modules", id);

        /// <summary>
        /// Where an old module folder waits while the new one is copied in: inside Modules (the same drive and rights),
        /// but one level down, where the game doesn't look for modules.
        /// </summary>
        public const string AsideFolderName = ".sns-setup-old";

        /// <summary>
        /// Replaces Modules\{id} with the staged folder. The old folder is copied to the backup folder, then moved aside
        /// in one step, which fails and changes nothing while any file in it is open. If copying the new folder in
        /// fails, the old one is moved back.
        /// </summary>
        private static void Replace(string gameDir, string id, string staged, SetupPaths paths, string markerText)
        {
            string target = ModuleFolder(gameDir, id);
            string asideRoot = Path.Combine(gameDir, "Modules", AsideFolderName);
            string aside = null;
            if (Directory.Exists(target))
            {
                if (FolderOps.IsLink(target))
                {
                    throw new InvalidOperationException(target + " is a link to another folder, so setup leaves it alone. " +
                                                        "Remove the link yourself, then run setup again.");
                }
                string backup = FolderOps.UnusedPath(Path.Combine(paths.Backups, id));
                FolderOps.CopyDirectory(target, backup);
                Ui.Detail("Your old copy is backed up in " + backup);

                aside = FolderOps.UnusedPath(Path.Combine(asideRoot, id));
                Directory.CreateDirectory(asideRoot);
                if (!FolderOps.TryMove(target, aside))
                {
                    FolderOps.TryDeleteEmpty(asideRoot);
                    throw new IOException("A file in " + target + " is in use, so setup left the folder as it was. Close the " +
                                          "game, the Coop Server window and anything else that may have it open, then run setup again.");
                }
            }

            try
            {
                FolderOps.CopyDirectory(staged, target);
                if (markerText != null) File.WriteAllText(Path.Combine(target, Pins.MarkerFiles[0]), markerText);
            }
            catch (Exception ex)
            {
                FolderOps.TryDelete(target);
                if (aside != null)
                {
                    if (!FolderOps.TryMove(aside, target))
                    {
                        throw new IOException("Copying the new " + id + " folder failed (" + ex.Message + "), and setup couldn't " +
                                              "put the old one back. It is in " + aside + " and in the backup folder above.", ex);
                    }
                    FolderOps.TryDeleteEmpty(asideRoot);
                }
                throw;
            }

            if (aside != null)
            {
                if (!FolderOps.TryDelete(aside)) Ui.Log("Couldn't remove " + aside + "; the game ignores it there.");
                FolderOps.TryDeleteEmpty(asideRoot);
            }
        }

        private static string NewStaging(SetupPaths paths, string id)
        {
            string folder = Path.Combine(paths.Staging, id + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(folder);
            return folder;
        }
    }

    internal static class Archive
    {
        /// <summary>
        /// Extracts the files under the zip folder (or the whole zip) into the destination. Refuses entries whose path
        /// would leave the destination.
        /// </summary>
        public static void Extract(ZipArchive zip, string zipFolder, string destination)
        {
            string root = Path.GetFullPath(destination).TrimEnd('\\') + "\\";
            string prefix = zipFolder == null ? null : zipFolder.TrimEnd('/') + "/";
            foreach (var entry in zip.Entries)
            {
                string name = entry.FullName.Replace('\\', '/');
                if (prefix != null)
                {
                    if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    name = name.Substring(prefix.Length);
                }
                if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal)) continue;

                string target = Path.GetFullPath(Path.Combine(root, name.Replace('/', '\\')));
                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("The zip has an unsafe path: " + entry.FullName);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var input = entry.Open())
                using (var output = File.Create(target))
                {
                    input.CopyTo(output);
                }
            }
        }
    }

    internal static class FolderOps
    {
        public static bool IsLink(string path) =>
            Directory.Exists(path) && (new DirectoryInfo(path).Attributes & FileAttributes.ReparsePoint) != 0;

        /// <summary>The path itself if nothing is there yet, otherwise the path with -2, -3, ... appended.</summary>
        public static string UnusedPath(string path)
        {
            if (!Directory.Exists(path) && !File.Exists(path)) return path;
            for (int i = 2; ; i++)
            {
                string candidate = path + "-" + i;
                if (!Directory.Exists(candidate) && !File.Exists(candidate)) return candidate;
            }
        }

        /// <summary>
        /// Renames a folder in one step. Windows refuses while any file inside is open; a virus scanner may hold one for a
        /// moment, so this tries for a few seconds before giving up.
        /// </summary>
        public static bool TryMove(string source, string destination)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Directory.Move(source, destination);
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (attempt == 5)
                    {
                        Ui.Log("Moving " + source + " to " + destination + " failed: " + ex.Message);
                        return false;
                    }
                    Thread.Sleep(1000);
                }
            }
        }

        public static bool TryDelete(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    DeleteDirectory(path);
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (attempt == 3)
                    {
                        Ui.Log("Deleting " + path + " failed: " + ex.Message);
                        return false;
                    }
                    Thread.Sleep(1000);
                }
            }
        }

        public static void TryDeleteEmpty(string path)
        {
            try
            {
                if (Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Deleting " + path + " failed: " + ex.Message);
            }
        }

        public static void CopyDirectory(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            }
            foreach (var dir in Directory.GetDirectories(source))
            {
                if (IsLink(dir)) continue;
                CopyDirectory(dir, Path.Combine(destination, Path.GetFileName(dir)));
            }
        }

        /// <summary>Deletes a folder and its contents, clearing read-only flags; a link inside is removed, not followed.</summary>
        public static void DeleteDirectory(string path)
        {
            var info = new DirectoryInfo(path);
            if (!info.Exists) return;
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                info.Delete(false);
                return;
            }
            foreach (var file in info.GetFiles())
            {
                file.Attributes = FileAttributes.Normal;
                file.Delete();
            }
            foreach (var dir in info.GetDirectories()) DeleteDirectory(dir.FullName);
            info.Attributes = FileAttributes.Directory;
            info.Delete(false);
        }
    }
}
