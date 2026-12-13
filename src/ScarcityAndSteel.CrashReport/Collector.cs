using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ScarcityAndSteel.CrashReport.Core;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.CrashReport
{
    /// <summary>A file to put in the zip.</summary>
    internal sealed class ReportFile
    {
        public string SourcePath { get; set; }
        public string ZipPath { get; set; }
        public long Size { get; set; }
        public DateTime LastWrite { get; set; }
    }

    /// <summary>A file that was found but not put in the zip; about.txt lists it.</summary>
    internal sealed class LeftOutFile
    {
        public string ZipPath { get; set; }
        public long Size { get; set; }
        public DateTime LastWrite { get; set; }
        public string Why { get; set; }
    }

    /// <summary>One place searched, for the window and for about.txt.</summary>
    internal sealed class Place
    {
        public string Label { get; set; }
        public string Where { get; set; }
        public bool Found { get; set; }
        public string Summary { get; set; }
    }

    internal sealed class Collection
    {
        public int Days { get; set; }
        public List<ReportFile> Files { get; } = new List<ReportFile>();
        public List<LeftOutFile> LeftOut { get; } = new List<LeftOutFile>();
        public List<Place> Places { get; } = new List<Place>();
        public string SteamRoot { get; set; }
        public List<string> Libraries { get; set; } = new List<string>();
        public string GameDir { get; set; }
        public AppManifest Manifest { get; set; }
        public string GameVersion { get; set; }
        public List<string> Modules { get; } = new List<string>();
        public List<string> WorkshopModules { get; } = new List<string>();

        /// <summary>The Application event log's entries about the game stopping, as text, or null when there were none.</summary>
        public string WindowsEvents { get; set; }
    }

    /// <summary>Finds the files that explain a crash (DECISIONS ST14). Reads only; it changes nothing on the PC.</summary>
    internal static class Collector
    {
        private const int MaxEvents = 40;
        private const int MaxEventsScanned = 100000;

        public static Collection Gather(int days)
        {
            var c = new Collection { Days = days };
            DateTime since = DateTime.Now.AddDays(-days);
            string programData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Mount and Blade II Bannerlord");
            var documents = BannerlordDocuments();

            FindGame(c);
            ReadModules(c);
            GameLogs(c, Path.Combine(programData, "logs"), since);
            GameFolderLogs(c, since);
            CrashFolders(c, "Coop's crash reports", documents.Select(d => Path.Combine(d, "Coop Crash Reports")).ToList(), "coop-crash-reports", since, null);
            CrashFolders(c, "Bannerlord's crash folders", new List<string> { Path.Combine(programData, "crashes") }, "game-crashes", since, null);
            CrashFolders(c, "Windows' error reports for the game", ErrorReportRoots(), "windows-error-reports", since, FileRules.IsGameErrorReportFolder);
            WindowsEvents(c, since);
            SetupLogs(c);
            LauncherData(c, documents);
            return c;
        }

        private static void FindGame(Collection c)
        {
            c.SteamRoot = SystemInfo.SteamRoot();
            if (c.SteamRoot != null)
            {
                string vdf = Path.Combine(c.SteamRoot, "steamapps", "libraryfolders.vdf");
                try
                {
                    c.Libraries = SteamLibrary.LibraryPaths(File.Exists(vdf) ? File.ReadAllText(vdf) : null, c.SteamRoot);
                }
                catch (Exception)
                {
                    c.Libraries = new List<string> { c.SteamRoot };
                }
            }

            foreach (var library in c.Libraries)
            {
                var manifest = ReadManifest(Path.Combine(library, "steamapps", "appmanifest_" + Pins.SteamAppId + ".acf"));
                if (manifest?.InstallDir == null) continue;
                string candidate = Path.Combine(library, "steamapps", "common", manifest.InstallDir);
                if (!IsGameFolder(candidate)) continue;
                c.GameDir = candidate;
                c.Manifest = manifest;
                return;
            }

            string running = SystemInfo.GameFolderFromRunningGame();
            if (IsGameFolder(running))
            {
                c.GameDir = running;
                return;
            }

            string usual = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam", "steamapps", "common",
                "Mount & Blade II Bannerlord");
            if (IsGameFolder(usual)) c.GameDir = usual;
        }

        private static bool IsGameFolder(string folder) =>
            folder != null && File.Exists(Path.Combine(folder, "bin", "Win64_Shipping_Client", "Bannerlord.exe"));

        private static AppManifest ReadManifest(string path)
        {
            try
            {
                return File.Exists(path) ? SteamLibrary.ParseAppManifest(File.ReadAllText(path)) : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>The game's version and the modules in its Modules folder and in Steam Workshop folders.</summary>
        private static void ReadModules(Collection c)
        {
            if (c.GameDir != null)
            {
                try
                {
                    string version = Path.Combine(c.GameDir, "bin", "Win64_Shipping_Client", "Version.xml");
                    if (File.Exists(version)) c.GameVersion = ModuleFiles.ParseGameVersion(File.ReadAllText(version));
                }
                catch (Exception)
                {
                    // the version stays unknown
                }

                c.Modules.AddRange(ModuleLines(Path.Combine(c.GameDir, "Modules"), d => d.Name));
            }

            foreach (var library in c.Libraries)
            {
                c.WorkshopModules.AddRange(ModuleLines(Path.Combine(library, "steamapps", "workshop", "content", Pins.SteamAppId), d => "item " + d.Name));
            }
        }

        private static List<string> ModuleLines(string folder, Func<DirectoryInfo, string> label)
        {
            var lines = new List<string>();
            DirectoryInfo[] modules;
            try
            {
                var root = new DirectoryInfo(folder);
                if (!root.Exists) return lines;
                modules = root.GetDirectories();
            }
            catch (Exception)
            {
                return lines;
            }

            foreach (var module in modules.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            {
                ModuleInfo info = null;
                try
                {
                    string subModule = Path.Combine(module.FullName, "SubModule.xml");
                    if (File.Exists(subModule)) info = ModuleFiles.ParseSubModule(File.ReadAllText(subModule));
                }
                catch (Exception)
                {
                    // listed without its details
                }

                lines.Add(label(module).PadRight(26) + " " + (info?.Id ?? "(no SubModule.xml)") + (info?.Version != null ? " " + info.Version : string.Empty));
            }

            return lines;
        }

        /// <summary>
        /// Bannerlord's logs folder: the engine's logs of recent game processes (rgl_log_*, watchdog_log_* ...) and all of
        /// Scarcity &amp; Steel's logs, which keep one earlier session each (.prev.log).
        /// </summary>
        private static void GameLogs(Collection c, string folder, DateTime since)
        {
            var place = NewPlace(c, "Bannerlord's and Scarcity & Steel's logs", folder);
            var files = FilesIn(folder);
            if (files == null)
            {
                place.Summary = "folder not found";
                return;
            }

            var chosen = new List<FileInfo>();
            foreach (var kind in files.GroupBy(f => FileRules.KindOf(f.Name)))
            {
                if (kind.Key == LogKind.None) continue;
                if (kind.Key == LogKind.Mod) chosen.AddRange(kind);
                else chosen.AddRange(kind.Where(f => f.LastWriteTime >= since).OrderByDescending(f => f.LastWriteTime).Take(FileRules.MaxNumberedLogs));
            }

            foreach (var file in chosen.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)) AddFile(c, file, FileRules.ZipPath("game-logs", file.Name));
            Count(place, chosen.Count, "file");
        }

        /// <summary>Coop keeps its logs in the game's bin\Win64_Shipping_Client folder; other loaded code writes logs there too.</summary>
        private static void GameFolderLogs(Collection c, DateTime since)
        {
            string bin = c.GameDir == null ? null : Path.Combine(c.GameDir, "bin", "Win64_Shipping_Client");
            var place = NewPlace(c, "Coop's logs and others in the game's folder", bin);
            var files = FilesIn(bin);
            if (files == null)
            {
                place.Summary = c.GameDir == null ? "the game's folder was not found" : "folder not found";
                return;
            }

            var chosen = files.Where(f => FileRules.IsCoopLog(f.Name) || (FileRules.IsOtherBinLog(f.Name) && f.LastWriteTime >= since))
                .OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var file in chosen) AddFile(c, file, FileRules.ZipPath("game-folder-logs", file.Name));
            Count(place, chosen.Count, "file");
        }

        /// <summary>The newest recent folders under the roots, each with its text files; dumps and pictures are listed instead.</summary>
        private static void CrashFolders(Collection c, string label, List<string> roots, string zipFolder, DateTime since, Func<string, bool> folderFilter)
        {
            var existing = roots.Where(r => r != null && Directory.Exists(r)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var place = NewPlace(c, label, string.Join("; ", existing.Count > 0 ? existing : roots.Where(r => r != null).Distinct(StringComparer.OrdinalIgnoreCase)));
            var folders = new List<DirectoryInfo>();
            foreach (var root in existing)
            {
                try
                {
                    folders.AddRange(new DirectoryInfo(root).GetDirectories()
                        .Where(d => (folderFilter == null || folderFilter(d.Name)) && LastChange(d) >= since));
                }
                catch (Exception)
                {
                    // a folder Windows doesn't let this user list
                }
            }

            var chosen = folders.OrderByDescending(LastChange).Take(FileRules.MaxCrashFolders).ToList();
            foreach (var folder in chosen)
            {
                foreach (var file in AllFilesIn(folder))
                {
                    string zipPath = FileRules.ZipPath(zipFolder, folder.Name, Relative(folder.FullName, file.FullName));
                    var verdict = FileRules.ClassifyCrashFile(file.Name);
                    if (verdict == CrashFileVerdict.Include)
                    {
                        AddFile(c, file, zipPath);
                    }
                    else if (verdict != CrashFileVerdict.Duplicate)
                    {
                        c.LeftOut.Add(new LeftOutFile { ZipPath = zipPath, Size = file.Length, LastWrite = file.LastWriteTime, Why = FileRules.Why(verdict) });
                    }
                }
            }

            place.Found = chosen.Count > 0;
            if (chosen.Count > 0)
            {
                place.Summary = chosen.Count + (chosen.Count == 1 ? " folder" : " folders") + ", the newest from " +
                                LastChange(chosen[0]).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
            else
            {
                place.Summary = existing.Count == 0 ? "none" : "none in the last " + c.Days + " days";
            }
        }

        private static List<string> ErrorReportRoots()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return new List<string>
            {
                Path.Combine(local, "Microsoft", "Windows", "WER", "ReportArchive"),
                Path.Combine(local, "Microsoft", "Windows", "WER", "ReportQueue"),
                Path.Combine(common, "Microsoft", "Windows", "WER", "ReportArchive"),
                Path.Combine(common, "Microsoft", "Windows", "WER", "ReportQueue"),
            };
        }

        /// <summary>
        /// Windows' Application event log: "Application Error" names the module a program crashed in, ".NET Runtime" gives
        /// the stack of an exception nothing caught, "Windows Error Reporting" the report it made. Only entries about the game.
        /// </summary>
        private static void WindowsEvents(Collection c, DateTime since)
        {
            var place = NewPlace(c, "Windows' event log entries for the game", "Event Viewer, Windows Logs, Application");
            var text = new StringBuilder();
            int found = 0;
            try
            {
                using (var log = new EventLog("Application"))
                {
                    var entries = log.Entries;
                    int scanned = 0;
                    for (int i = entries.Count - 1; i >= 0 && scanned < MaxEventsScanned && found < MaxEvents; i--, scanned++)
                    {
                        EventLogEntry entry;
                        string message;
                        try
                        {
                            entry = entries[i];
                            if (entry.TimeGenerated < since) break;
                            if (!FileRules.IsCrashEventSource(entry.Source)) continue;
                            message = entry.Message;
                        }
                        catch (Exception)
                        {
                            continue; // an entry Windows removed meanwhile, or one whose text can't be formatted
                        }

                        if (!FileRules.MentionsGame(message)) continue;
                        found++;
                        text.Append("==== ").Append(entry.TimeGenerated.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("  ")
                            .Append(entry.Source).Append(", event ").Append((entry.InstanceId & 0xFFFF).ToString(CultureInfo.InvariantCulture))
                            .AppendLine(" ====");
                        text.AppendLine(message.Trim());
                        text.AppendLine();
                    }
                }
            }
            catch (Exception ex)
            {
                place.Summary = "could not be read (" + ex.Message + ")";
                return;
            }

            if (found > 0) c.WindowsEvents = text.ToString();
            place.Found = found > 0;
            place.Summary = found == 0 ? "none in the last " + c.Days + " days" : found + (found == 1 ? " entry" : " entries");
        }

        private static void SetupLogs(Collection c)
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScarcityAndSteelSetup");
            var place = NewPlace(c, "The co-op setup's log", folder);
            var files = FilesIn(folder);
            if (files == null)
            {
                place.Summary = "not found (the setup has not run on this PC)";
                return;
            }

            var chosen = files.Where(f => f.Name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var file in chosen) AddFile(c, file, FileRules.ZipPath("setup", file.Name));
            Count(place, chosen.Count, "file");
        }

        private static void LauncherData(Collection c, List<string> documents)
        {
            var place = NewPlace(c, "The launcher's module list", documents.Count == 0 ? null : string.Join("; ", documents.Select(d => Path.Combine(d, "Configs"))));
            int count = 0;
            foreach (var folder in documents)
            {
                var file = new FileInfo(Path.Combine(folder, "Configs", "LauncherData.xml"));
                if (!file.Exists) continue;
                count++;
                AddFile(c, file, FileRules.ZipPath("configs", count == 1 ? "LauncherData.xml" : "LauncherData (" + count + ").xml"));
            }

            Count(place, count, "file");
            if (count == 0) place.Summary = "not found";
        }

        /// <summary>Documents\Mount and Blade II Bannerlord, wherever Documents is (it is often in OneDrive).</summary>
        private static List<string> BannerlordDocuments()
        {
            var candidates = new List<string>();

            void Add(string documents)
            {
                if (!string.IsNullOrEmpty(documents)) candidates.Add(Path.Combine(documents, "Mount and Blade II Bannerlord"));
            }

            Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(profile))
            {
                Add(Path.Combine(profile, "Documents"));
                try
                {
                    foreach (var oneDrive in Directory.GetDirectories(profile, "OneDrive*")) Add(Path.Combine(oneDrive, "Documents"));
                }
                catch (Exception)
                {
                    // no OneDrive folders to add
                }
            }

            return candidates.Where(Directory.Exists).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static Place NewPlace(Collection c, string label, string where)
        {
            var place = new Place { Label = label, Where = string.IsNullOrEmpty(where) ? null : where };
            c.Places.Add(place);
            return place;
        }

        private static void Count(Place place, int count, string unit)
        {
            place.Found = count > 0;
            place.Summary = count == 0 ? "none" : count + " " + unit + (count == 1 ? string.Empty : "s");
        }

        private static void AddFile(Collection c, FileInfo file, string zipPath)
        {
            string unique = zipPath;
            string extension = Path.GetExtension(zipPath);
            for (int i = 2; c.Files.Any(f => string.Equals(f.ZipPath, unique, StringComparison.OrdinalIgnoreCase)); i++)
            {
                unique = zipPath.Substring(0, zipPath.Length - extension.Length) + " (" + i + ")" + extension;
            }

            c.Files.Add(new ReportFile { SourcePath = file.FullName, ZipPath = unique, Size = file.Length, LastWrite = file.LastWriteTime });
        }

        private static FileInfo[] FilesIn(string folder)
        {
            try
            {
                if (folder == null || !Directory.Exists(folder)) return null;
                return new DirectoryInfo(folder).GetFiles();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static FileInfo[] AllFilesIn(DirectoryInfo folder)
        {
            try
            {
                return folder.GetFiles("*", SearchOption.AllDirectories);
            }
            catch (Exception)
            {
                return new FileInfo[0];
            }
        }

        private static DateTime LastChange(DirectoryInfo folder) =>
            folder.LastWriteTime > folder.CreationTime ? folder.LastWriteTime : folder.CreationTime;

        private static string Relative(string root, string path) =>
            path.Length > root.Length ? path.Substring(root.Length).TrimStart('\\', '/') : Path.GetFileName(path);
    }
}
