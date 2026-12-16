using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    /// <summary>
    /// Once everything is installed and checked, removes what is no longer needed, so nothing piles up on the PC. Setup's
    /// own leftovers and Coop's start-up log are deleted. What somebody may still want, Coop's old crash reports and older
    /// copies of this setup, goes to the Recycle Bin. Core\CleanupRules.cs says what counts; saves, settings and the saves
    /// a moved campaign replaced never do. Nothing here can fail the setup: what Windows holds on to waits for the next run.
    /// </summary>
    internal static class Cleanup
    {
        /// <summary>
        /// One thing to remove, and how to count it on the screen ("1 Coop download", "2 Coop downloads"); without the plural
        /// there is only ever one, and it isn't counted.
        /// </summary>
        private sealed class Leftover
        {
            public Leftover(string path, string one, string many)
            {
                Path = path;
                One = one;
                Many = many;
            }

            public string Path { get; }
            public string One { get; }
            public string Many { get; }

            /// <summary>Told apart on the screen, such as the version of an older setup.</summary>
            public string Note { get; set; }
        }

        public static void Run(string gameDir, Options options, SetupPaths paths)
        {
            try
            {
                long bytes = 0;
                var deleted = Remove(Own(gameDir, paths), FolderOps.TryDelete, "Deleted", ref bytes);
                var recycled = Remove(CrashReports(options).Concat(OlderSetups()), Platform.Recycle, "Moved to the Recycle Bin:", ref bytes);
                FolderOps.TryDeleteEmpty(paths.BackupRoot);
                FolderOps.TryDeleteEmpty(paths.Downloads);
                if (deleted.Count + recycled.Count == 0) return;

                long megabytes = Checks.Megabytes(bytes);
                Ui.Status("OK", ConsoleColor.Green, "Cleaned up old files (" + (megabytes == 0 ? "less than 1" : megabytes.ToString()) + " MB).");
                if (deleted.Count > 0) Ui.Detail("Deleted: " + Describe(deleted) + ".");
                if (recycled.Count > 0) Ui.Detail("Moved to the Recycle Bin: " + Describe(recycled) + ".");
            }
            catch (Exception ex)
            {
                Ui.Log("Cleaning up failed: " + ex);
            }
        }

        /// <summary>The copies of replaced modules, of this run and earlier ones.</summary>
        public static IEnumerable<string> Backups(SetupPaths paths) =>
            List(paths.BackupRoot, d => d.GetDirectories()).Where(d => CleanupRules.IsBackup(d.Name)).Select(d => d.FullName);

        private static IEnumerable<Leftover> Own(string gameDir, SetupPaths paths)
        {
            foreach (var folder in Backups(paths))
                yield return new Leftover(folder, "copy of a replaced version", "copies of replaced versions");

            foreach (var file in List(paths.Downloads, d => d.GetFiles()).Where(f => CleanupRules.IsDownload(f.Name)))
                yield return new Leftover(file.FullName, "download", "downloads");

            var former = CleanupRules.FormerDataNames.Select(n => Path.Combine(paths.DataDir, n))
                .Concat(new[] { ModuleInstaller.WorkFolder(gameDir), Path.Combine(gameDir, "Modules", CleanupRules.FormerAsideFolder) });
            // Only the setup that downloads TAOM knows that nothing of it is missing any more.
            if (Program.Edition.NeedsTaom) former = former.Concat(new[] { TaomDownload.PartsFolder(gameDir) });
            foreach (var path in former)
            {
                if (Directory.Exists(path) || File.Exists(path))
                    yield return new Leftover(path, "leftover of an earlier setup", "leftovers of earlier setups");
            }

            var log = new FileInfo(Path.Combine(gameDir, "bin", "Win64_Shipping_Client", CleanupRules.CoopBootLog));
            if (log.Exists && log.Length > CleanupRules.CoopBootLogLimit)
                yield return new Leftover(log.FullName, "Coop's log " + log.Name, null);
        }

        private static IEnumerable<Leftover> CrashReports(Options options)
        {
            string kind = " older than " + CleanupRules.CrashReportDays + " days";
            return List(Path.Combine(Campaigns.Documents(options), "Coop Crash Reports"), d => d.GetDirectories())
                .Where(d => CleanupRules.IsOldCrashReport(d.Name, DateTime.Now))
                .Select(d => new Leftover(d.FullName, "Coop crash report" + kind, "Coop crash reports" + kind));
        }

        /// <summary>
        /// Older setups in the folder this one was started from. Started by mistake, one would put its own old versions of
        /// Coop and the mod back.
        /// </summary>
        private static IEnumerable<Leftover> OlderSetups()
        {
            string self = typeof(Cleanup).Assembly.Location;
            var running = Identify(self);
            foreach (var file in List(Path.GetDirectoryName(self), d => d.GetFiles(Path.GetFileNameWithoutExtension(Program.Edition.ExeName) + "*.exe")))
            {
                if (!file.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                var found = Identify(file.FullName);
                if (found != null && running != null && CleanupRules.IsOlderSetup(found, running))
                    yield return new Leftover(file.FullName, "older setup", "older setups") { Note = found.Version.ToString(found.Version.Revision > 0 ? 4 : 3) };
            }
        }

        private static SetupFile Identify(string file)
        {
            try
            {
                var info = FileVersionInfo.GetVersionInfo(file);
                return new SetupFile
                {
                    Product = info.ProductName,
                    OriginalName = info.OriginalFilename,
                    Version = new Version(info.FileMajorPart, info.FileMinorPart, info.FileBuildPart, info.FilePrivatePart),
                };
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Reading the version of " + file + " failed: " + ex.Message);
                return null;
            }
        }

        /// <summary>What the folder holds; nothing when it isn't there or Windows won't show it.</summary>
        private static T[] List<T>(string folder, Func<DirectoryInfo, T[]> entries)
        {
            try
            {
                var info = new DirectoryInfo(folder);
                return info.Exists ? entries(info) : new T[0];
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Looking for leftovers in " + folder + " failed: " + ex.Message);
                return new T[0];
            }
        }

        /// <summary>Removes each one and returns those that are gone; the others stay for the next run.</summary>
        private static List<Leftover> Remove(IEnumerable<Leftover> leftovers, Func<string, bool> remove, string done, ref long bytes)
        {
            var gone = new List<Leftover>();
            foreach (var leftover in leftovers)
            {
                long size = FolderOps.SizeOf(leftover.Path);
                if (!remove(leftover.Path))
                {
                    Ui.Log("Couldn't remove " + leftover.Path + "; setup tries again next time.");
                    continue;
                }
                Ui.Log(done + " " + leftover.Path + " (" + size + " bytes).");
                bytes += size;
                gone.Add(leftover);
            }
            return gone;
        }

        private static string Describe(IEnumerable<Leftover> leftovers) =>
            string.Join(", ", leftovers.GroupBy(l => l.One).Select(g =>
            {
                int count = g.Count();
                string many = g.First().Many;
                string notes = string.Join(", ", g.Select(l => l.Note).Where(n => n != null));
                return (many == null ? g.Key : count + " " + (count == 1 ? g.Key : many)) + (notes.Length == 0 ? "" : " (" + notes + ")");
            }));
    }
}
