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
    /// <summary>
    /// Where the setup keeps its log and, until everything is installed and checked, its download and the copies of what it
    /// replaces (modules are unpacked next to the game's modules). Cleanup.cs empties it after that.
    /// </summary>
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
        public string BackupRoot => Path.Combine(DataDir, "backup");
        public string Backups => Path.Combine(BackupRoot, Stamp);

        /// <summary>Saves and settings a campaign from another PC replaced. Never deleted by setup.</summary>
        public string CampaignBackup => Path.Combine(DataDir, "campaign-backup", Stamp);

        /// <summary>The checksums of the campaign packages already put on this PC, or made on it, one per line.</summary>
        public string KnownPackages => Path.Combine(DataDir, "campaign-packages.txt");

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

    /// <summary>Downloads the files setup pins (Core\Pins.cs, Core\TaomPins.cs) and refuses anything else.</summary>
    internal static class Downloads
    {
        /// <summary>
        /// A verified copy of the file: the one given, the one downloaded earlier, or a new download. Anything that doesn't
        /// match the pinned SHA-256 is refused.
        /// </summary>
        public static string Ensure(PinnedFile file, SetupPaths paths, string given = null)
        {
            if (given != null)
            {
                string full = Path.GetFullPath(given);
                if (!File.Exists(full)) throw new FileNotFoundException("No file at " + full);
                if (!IsPinned(file, full)) throw new InvalidDataException(full + " is not " + file.Name + " (its checksum differs).");
                Ui.Detail("Using " + full + ".");
                return full;
            }

            string target = Path.Combine(paths.Downloads, file.Name);
            if (File.Exists(target) && IsPinned(file, target))
            {
                Ui.Detail("Using the copy downloaded earlier: " + target);
                return target;
            }

            Directory.CreateDirectory(paths.Downloads);
            string part = target + ".part";
            Ui.Detail("Downloading " + file.Url);
            bool complete = false;
            try
            {
                Download(file, part);
                if (!IsPinned(file, part))
                {
                    throw new InvalidDataException("The downloaded file doesn't match the checksum of " + file.What + ", so setup won't use it.");
                }
                if (File.Exists(target)) File.Delete(target);
                File.Move(part, target);
                complete = true;
            }
            finally
            {
                if (File.Exists(part)) File.Delete(part);
                if (!complete)
                {
                    Ui.Detail("Without this download: get " + file.Name + " from " + file.Page + " with a browser, " +
                              "on another PC if need be, put it into " + paths.Downloads + " and run setup again. Setup checks it " +
                              "either way.");
                }
            }
            Ui.Detail("Downloaded and checked: " + target);
            return target;
        }

        /// <summary>
        /// Reads the file into memory and checks it there, so the bytes unpacked are the bytes checked, whatever changes the
        /// file meanwhile.
        /// </summary>
        public static byte[] ReadVerified(PinnedFile file, string path)
        {
            string full = Path.GetFullPath(path);
            var info = new FileInfo(full);
            if (!info.Exists) throw new FileNotFoundException("No file at " + full);
            if (info.Length != file.Size) throw new InvalidDataException(full + " is not " + file.Name + " (its size differs).");
            byte[] bytes = File.ReadAllBytes(full);
            if (bytes.Length != file.Size ||
                !string.Equals(FileManifest.Sha256(bytes), file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(full + " is not " + file.Name + " (its checksum differs).");
            }
            return bytes;
        }

        private static bool IsPinned(PinnedFile file, string path)
        {
            if (new FileInfo(path).Length != file.Size) return false;
            using (var stream = File.OpenRead(path))
            {
                return string.Equals(FileManifest.Sha256(stream), file.Sha256, StringComparison.OrdinalIgnoreCase);
            }
        }

        private static void Download(PinnedFile file, string path)
        {
            // .NET 4.7+ uses Windows' TLS defaults; only an old explicit setting could leave TLS 1.2 out.
            if (ServicePointManager.SecurityProtocol != SecurityProtocolType.SystemDefault &&
                (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12) == 0)
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }

            using (var client = new HttpClient { Timeout = TimeSpan.FromMinutes(60) })
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ScarcityAndSteel-Setup/" + Program.Version);
                using (var response = client.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult())
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new IOException(new Uri(file.Url).Host + " answered " + (int)response.StatusCode + " " + response.ReasonPhrase +
                                              " for " + file.Url + ".");
                    }
                    long total = response.Content.Headers.ContentLength ?? file.Size;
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
                            if (done > file.Size) throw new InvalidDataException("The download is larger than " + file.What + " should be.");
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

    /// <summary>The modules that come out of a pinned zip: their embedded checksum lists and the unpacking.</summary>
    internal static class ModuleRelease
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Manifests = new Dictionary<string, Dictionary<string, string>>();

        public static Dictionary<string, string> Manifest(PinnedModule module)
        {
            if (Manifests.TryGetValue(module.Id, out var known)) return known;
            using (var stream = typeof(ModuleRelease).Assembly.GetManifestResourceStream(module.ManifestResource)
                                ?? throw new InvalidOperationException("This setup has no checksum list for " + module.Name + " built in."))
            using (var reader = new StreamReader(stream))
            {
                return Manifests[module.Id] = FileManifest.Parse(reader.ReadToEnd());
            }
        }

        public static void ExtractTo(PinnedModule module, byte[] zip, string folder)
        {
            using (var archive = new ZipArchive(new MemoryStream(zip, false), ZipArchiveMode.Read))
            {
                Archive.Extract(archive, module.ZipFolder, folder);
            }
        }
    }

    /// <summary>
    /// Installs module folders into the game. A module is unpacked and checked in setup's work folder next to the modules,
    /// then swapped in by renaming, so the game never sees a half-copied module.
    /// </summary>
    internal static class ModuleInstaller
    {
        /// <summary>
        /// Setup's work folder: inside Modules, so it is on the same drive with the same rights and folders move in one
        /// step, but with no SubModule.xml, so the game doesn't take it for a module. It holds only setup's own folders.
        /// </summary>
        public const string WorkFolderName = ".sns-setup-temp";

        public static string ModuleFolder(string gameDir, string id) => Path.Combine(gameDir, "Modules", id);

        public static string WorkFolder(string gameDir) => Path.Combine(gameDir, "Modules", WorkFolderName);

        /// <summary>
        /// Copies the module folders about to be replaced to the backup folder, before anything in the game folder changes.
        /// Cleanup.cs deletes the copies once the new folders are in place and checked. Copies of a run that didn't get that
        /// far go now, if every folder is in its place, so a PC where installing keeps failing holds one set at most.
        /// </summary>
        public static void BackUp(string gameDir, List<string> ids, SetupPaths paths)
        {
            if (ids.All(id => Directory.Exists(ModuleFolder(gameDir, id))))
            {
                foreach (var earlier in Cleanup.Backups(paths)) FolderOps.TryDelete(earlier);
            }
            foreach (var id in ids)
            {
                string folder = ModuleFolder(gameDir, id);
                if (!Directory.Exists(folder) || FolderOps.IsLink(folder)) continue;
                string backup = FolderOps.UnusedPath(Path.Combine(paths.Backups, id));
                FolderOps.CopyDirectory(folder, backup);
                Ui.Detail("Copied the old one to " + backup + ", in case the new one can't take its place.");
            }
        }

        /// <summary>Removes what an earlier run left in the work folder. Old modules there were backed up before they moved.</summary>
        public static void CleanWorkFolder(string gameDir)
        {
            string work = WorkFolder(gameDir);
            if (Directory.Exists(work) && !FolderOps.TryDelete(work)) Ui.Log("Couldn't remove " + work + "; the game ignores it.");
        }

        public static void InstallRelease(string gameDir, PinnedModule module, string zipPath)
        {
            byte[] zip = Downloads.ReadVerified(module.Zip, zipPath);
            Install(gameDir, module.Id, ModuleRelease.Manifest(module), folder => ModuleRelease.ExtractTo(module, zip, folder), null,
                module.Zip.Name + " doesn't hold the expected files of " + module.Name);
        }

        public static void InstallMod(string gameDir)
        {
            string marker = "Installed by " + Path.GetFileNameWithoutExtension(Program.Edition.ExeName) + " " + Program.Version + " on " +
                            DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ".";
            Install(gameDir, Pins.ModId, ModPayload.Manifest(), ModPayload.ExtractTo, marker,
                "The mod built into this setup didn't unpack correctly");
        }

        /// <summary>
        /// The files Windows may have marked as downloaded: everything in the modules setup installs, skipping links inside
        /// them, and TAOM's programs. (The rest of TAOM is 21 GB of pictures and sounds, which the game loads either way.)
        /// </summary>
        public static IEnumerable<string> BlockableFiles(string gameDir)
        {
            foreach (var module in Program.Edition.Installs)
            {
                foreach (var file in FileManifest.FilesOf(ModuleFolder(gameDir, module))) yield return file;
            }
            if (!Program.Edition.NeedsTaom) yield break;
            foreach (var module in TaomPins.Modules)
            {
                string bin = Path.Combine(ModuleFolder(gameDir, module), "bin", "Win64_Shipping_Client");
                if (!Directory.Exists(bin)) continue;
                foreach (var file in Directory.GetFiles(bin, "*.dll")) yield return file;
            }
        }

        /// <summary>Removes the download block from those files and returns how many had one.</summary>
        public static int UnblockModules(string gameDir)
        {
            int count = 0;
            foreach (var file in BlockableFiles(gameDir))
            {
                if (!Platform.IsBlocked(file)) continue;
                Platform.Unblock(file);
                count++;
            }
            return count;
        }

        private static void Install(string gameDir, string id, Dictionary<string, string> expected, Action<string> unpack,
                                    string markerText, string mismatch)
        {
            string staged = FolderOps.UnusedPath(Path.Combine(WorkFolder(gameDir), id + "-new"));
            Directory.CreateDirectory(staged);
            try
            {
                unpack(staged);
                var diff = FileManifest.Compare(expected, FileManifest.Compute(staged));
                if (diff.NeedsReinstall || diff.Extra.Count > 0)
                {
                    throw new InvalidDataException(mismatch + " (" + diff.Summary() + ").");
                }
                if (markerText != null) File.WriteAllText(Path.Combine(staged, Pins.MarkerFiles[0]), markerText);
                Swap(gameDir, id, staged);
            }
            finally
            {
                // Gone after a good swap. A file a virus scanner still holds mustn't turn a good install into a failure.
                if (Directory.Exists(staged) && !FolderOps.TryDelete(staged))
                {
                    Ui.Log("Couldn't remove " + staged + "; setup removes it next time.");
                }
            }
        }

        /// <summary>
        /// Puts the staged folder in place of Modules\{id} by renaming. The old folder moves into the work folder (Windows
        /// refuses while a file inside is open, which stops the swap before anything changes), the new one takes its
        /// name, and the old one is deleted. If the new one can't take its place, the old one moves back.
        /// </summary>
        private static void Swap(string gameDir, string id, string staged)
        {
            string target = ModuleFolder(gameDir, id);
            string old = null;
            if (Directory.Exists(target))
            {
                if (FolderOps.IsLink(target))
                {
                    throw new InvalidOperationException(target + " is a link to another folder, so setup leaves it alone. " +
                                                        "Remove the link yourself, then run setup again.");
                }
                old = FolderOps.UnusedPath(Path.Combine(WorkFolder(gameDir), id + "-old"));
                if (!FolderOps.TryMove(target, old))
                {
                    throw new IOException("A file in " + target + " is in use, so setup left the folder as it was. Close " +
                                          "every Bannerlord window (when you host, Coop's server is a second one) and " +
                                          "anything else that may have it open, then run setup again.");
                }
            }

            if (!FolderOps.TryMove(staged, target))
            {
                if (old != null && !FolderOps.TryMove(old, target))
                {
                    throw new IOException("Setup couldn't put the new " + id + " folder in place or move the old one back. " +
                                          "The old one is in " + old + ", and a copy is in setup's backup folder.");
                }
                throw new IOException("Setup couldn't put the new " + id + " folder in place; the old one is unchanged.");
            }

            // A program still running from the old folder lets it be renamed, not deleted: the next run removes it.
            if (old != null && !FolderOps.TryDelete(old)) Ui.Log("Couldn't remove " + old + "; setup removes it next time.");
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

        /// <summary>
        /// Deletes a folder with its contents, or a file. A virus scanner may hold one for a moment, so this tries three
        /// times before giving up.
        /// </summary>
        public static bool TryDelete(string path)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (File.Exists(path)) DeleteFile(new FileInfo(path));
                    else DeleteDirectory(path);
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
            foreach (var file in info.GetFiles()) DeleteFile(file);
            foreach (var dir in info.GetDirectories()) DeleteDirectory(dir.FullName);
            info.Attributes = FileAttributes.Directory;
            info.Delete(false);
        }

        private static void DeleteFile(FileInfo file)
        {
            file.Attributes = FileAttributes.Normal;
            file.Delete();
        }

        /// <summary>The bytes in a file, or in all files of a folder without those behind links; 0 when Windows won't say.</summary>
        public static long SizeOf(string path)
        {
            try
            {
                return File.Exists(path) ? new FileInfo(path).Length : FileManifest.FilesOf(path).Sum(f => new FileInfo(f).Length);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return 0;
            }
        }
    }
}
