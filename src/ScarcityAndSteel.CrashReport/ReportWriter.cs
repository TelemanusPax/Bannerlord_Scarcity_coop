using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using ScarcityAndSteel.CrashReport.Core;

namespace ScarcityAndSteel.CrashReport
{
    internal sealed class ReportResult
    {
        public string Path { get; set; }
        public long Bytes { get; set; }
        public int FilesWritten { get; set; }
        public List<string> Problems { get; } = new List<string>();
    }

    /// <summary>Writes the zip: every file found, with identifying values replaced, then about.txt and README.txt.</summary>
    internal static class ReportWriter
    {
        public static ReportResult Write(Collection c, Redactor redactor, string folder, DateTime now, string version, List<string> running)
        {
            Directory.CreateDirectory(folder);
            var result = new ReportResult();
            string final = UniquePath(Path.Combine(folder, FileRules.ReportFileName(now)));
            // Written under another name first, so a half-written zip never looks finished.
            string partial = final + ".partial";
            TryDelete(partial);
            var written = new List<string>();
            try
            {
                using (var stream = new FileStream(partial, FileMode.CreateNew, FileAccess.Write))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                {
                    foreach (var file in c.Files)
                    {
                        string text;
                        bool cut;
                        try
                        {
                            text = ReadText(file.SourcePath, FileRules.MaxTextBytes, out cut);
                        }
                        catch (Exception ex)
                        {
                            result.Problems.Add(file.ZipPath + " could not be read (" + ex.Message + ")");
                            continue;
                        }

                        WriteEntry(zip, file.ZipPath, redactor.Apply(text), file.LastWrite);
                        result.FilesWritten++;
                        written.Add(FileLine(file.ZipPath, file.Size, file.LastWrite) +
                                    (cut ? "  (only its last " + FileRules.MaxTextBytes / (1024 * 1024) + " MB)" : string.Empty));
                    }

                    if (c.WindowsEvents != null)
                    {
                        WriteEntry(zip, "windows-events.txt", redactor.Apply(c.WindowsEvents), now);
                        written.Add(FileLine("windows-events.txt", Encoding.UTF8.GetByteCount(c.WindowsEvents), now));
                    }

                    WriteEntry(zip, "about.txt", redactor.Apply(About(c, now, version, running, written, result.Problems)), now);
                    WriteEntry(zip, "README.txt", Readme(now, version, redactor), now);
                }

                File.Move(partial, final);
            }
            catch (Exception)
            {
                TryDelete(partial);
                throw;
            }

            result.Path = final;
            result.Bytes = new FileInfo(final).Length;
            return result;
        }

        /// <summary>A text file, shared with a game that may still be writing it; a long one keeps only its end.</summary>
        private static string ReadText(string path, long maxBytes, out bool cut)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                cut = stream.Length > maxBytes;
                if (cut)
                {
                    stream.Seek(stream.Length - maxBytes, SeekOrigin.Begin);
                    int b;
                    while ((b = stream.ReadByte()) != -1 && b != '\n')
                    {
                        // start at the next whole line
                    }
                }

                using (var reader = new StreamReader(stream, new UTF8Encoding(false), !cut))
                {
                    string text = reader.ReadToEnd();
                    return cut ? "[The crash report kept only the end of this file.]" + Environment.NewLine + text : text;
                }
            }
        }

        private static void WriteEntry(ZipArchive zip, string path, string text, DateTime lastWrite)
        {
            var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
            if (lastWrite.Year >= 1980 && lastWrite.Year <= 2107) entry.LastWriteTime = lastWrite;
            using (var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                writer.Write(text);
            }
        }

        private static string About(Collection c, DateTime now, string version, List<string> running, List<string> written, List<string> problems)
        {
            var s = new StringBuilder();
            s.AppendLine("Scarcity & Steel crash report " + version + ", made " + now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                         " (UTC" + Offset(now) + ")");
            s.AppendLine();
            s.AppendLine("PC");
            s.AppendLine("  Windows: " + SystemInfo.Windows());
            s.AppendLine("  Memory: " + SystemInfo.Memory());
            s.AppendLine("  Game programs running when the report was made: " + (running.Count == 0 ? "none" : string.Join(", ", running)));
            s.AppendLine();
            s.AppendLine("Game");
            s.AppendLine("  Folder: " + (c.GameDir ?? "not found"));
            if (c.GameDir != null)
            {
                string steam = c.Manifest == null
                    ? string.Empty
                    : " (Steam build " + (c.Manifest.BuildId ?? "unknown") + ", branch " + (c.Manifest.IsPublicBranch ? "public" : c.Manifest.BetaKey) + ")";
                s.AppendLine("  Version: " + (c.GameVersion ?? "unknown") + steam);
                s.AppendLine("  Modules folder:");
                foreach (var line in c.Modules) s.AppendLine("    " + line);
            }

            if (c.WorkshopModules.Count > 0)
            {
                s.AppendLine("  Steam Workshop modules:");
                foreach (var line in c.WorkshopModules) s.AppendLine("    " + line);
            }

            s.AppendLine();
            s.AppendLine("Places searched (the last " + c.Days + " days for crash folders and the game's numbered logs)");
            foreach (var place in c.Places)
            {
                s.AppendLine("  " + place.Label + ": " + place.Summary + (place.Where != null ? "  [" + place.Where + "]" : string.Empty));
            }

            s.AppendLine();
            s.AppendLine("Files in this zip");
            foreach (var line in written) s.AppendLine("  " + line);
            if (c.LeftOut.Count > 0)
            {
                s.AppendLine();
                s.AppendLine("Found but left out");
                foreach (var file in c.LeftOut) s.AppendLine("  " + FileLine(file.ZipPath, file.Size, file.LastWrite) + "  (" + file.Why + ")");
            }

            if (problems.Count > 0)
            {
                s.AppendLine();
                s.AppendLine("Could not be read");
                foreach (var problem in problems) s.AppendLine("  " + problem);
            }

            return s.ToString();
        }

        private static string Readme(DateTime now, string version, Redactor redactor)
        {
            var replaced = new List<string>
            {
                Plural(redactor.SteamIds, "Steam id"),
                Plural(redactor.Addresses, "network address", "network addresses"),
            };
            if (redactor.UserNameReplacements > 0) replaced.Add("the Windows user name");
            if (redactor.PcNameReplacements > 0) replaced.Add("the PC's name");
            if (redactor.MachineIdReplacements > 0) replaced.Add("the game's machine id");

            var s = new StringBuilder();
            s.AppendLine("Scarcity & Steel crash report");
            s.AppendLine();
            s.AppendLine("Made " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " by ScarcityAndSteel-CrashReport.exe " + version +
                         ". It was only saved on the PC it was made on; nothing was uploaded.");
            s.AppendLine();
            s.AppendLine("What is inside (only the folders that had files):");
            s.AppendLine("- about.txt: Windows, memory, the game's version and modules, the places searched and every file taken or left out.");
            s.AppendLine("- game-logs: Bannerlord's logs (rgl_log_*, watchdog_log_*) and Scarcity & Steel's logs (ScarcityAndSteel_*.log),");
            s.AppendLine("  from C:\\ProgramData\\Mount and Blade II Bannerlord\\logs.");
            s.AppendLine("- game-folder-logs: Coop's logs (Coop_*.log) and other logs in the game's bin\\Win64_Shipping_Client folder.");
            s.AppendLine("  Coop's logs start over each time the game starts.");
            s.AppendLine("- coop-crash-reports: the folders Coop's crash reporter made (Documents\\Mount and Blade II Bannerlord\\Coop Crash Reports).");
            s.AppendLine("- game-crashes: Bannerlord's own crash folders (C:\\ProgramData\\Mount and Blade II Bannerlord\\crashes).");
            s.AppendLine("- windows-error-reports and windows-events.txt: what Windows recorded when the game stopped.");
            s.AppendLine("- setup: the log of ScarcityAndSteel-Setup.exe.");
            s.AppendLine("- configs: the launcher's module list.");
            s.AppendLine();
            s.AppendLine("Privacy: Steam ids, network addresses, the Windows user and account names, the PC's name and the game's machine id");
            s.AppendLine("were replaced by placeholders such as <steam-id-1>, <steam-lobby-1>, <steam-server-1>, <ip-1>, <user>, <pc-name> and");
            s.AppendLine("<machine-id>. The same value always has the same placeholder, and " + Redactor.ThisPcSteamId + " is the Steam");
            s.AppendLine("account signed in on this PC. Replaced in this report: " +
                         string.Join(", ", replaced) + ".");
            s.AppendLine("Player names in the logs were left as they are. Memory dumps and pictures were left out; about.txt lists them.");
            return s.ToString();
        }

        private static string FileLine(string zipPath, long size, DateTime lastWrite) =>
            zipPath.PadRight(72) + " " + Size(size).PadLeft(9) + "  " + lastWrite.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        public static string Size(long bytes) =>
            bytes >= 1024 * 1024
                ? (bytes / (1024.0 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB"
                : Math.Max(1, (bytes + 512) / 1024).ToString(CultureInfo.InvariantCulture) + " KB";

        private static string Plural(int count, string one, string many = null) =>
            count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many ?? one + "s");

        private static string Offset(DateTime now)
        {
            var offset = TimeZoneInfo.Local.GetUtcOffset(now);
            return (offset < TimeSpan.Zero ? "-" : "+") + offset.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
        }

        private static string UniquePath(string path)
        {
            if (!File.Exists(path)) return path;
            string folder = Path.GetDirectoryName(path) ?? string.Empty;
            string name = Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetExtension(path);
            for (int i = 2; ; i++)
            {
                string candidate = Path.Combine(folder, name + " (" + i + ")" + extension);
                if (!File.Exists(candidate)) return candidate;
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
                // left behind; the next run picks another name
            }
        }
    }
}
