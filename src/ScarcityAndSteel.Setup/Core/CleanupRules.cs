using System;
using System.Globalization;
using System.Linq;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>
    /// What setup may remove once everything is installed and checked. Each rule knows one kind of leftover by its exact
    /// name or by what the file says about itself; whatever doesn't fit stays.
    /// </summary>
    public static class CleanupRules
    {
        /// <summary>How long Coop's crash reports stay: long enough to send one to somebody. Coop itself keeps them forever.</summary>
        public const int CrashReportDays = 14;

        /// <summary>
        /// Coop's start-up log in the game's bin folder, to which it adds at every start and which it never empties. A long
        /// session adds about 1 MB. Below the limit it stays, as a crash report takes it along.
        /// </summary>
        public const string CoopBootLog = "BootPatches.log";
        public const long CoopBootLogLimit = 1024 * 1024;

        /// <summary>In setup's data folder: the unpacking folder and the administrator step's logs of setups up to 1.7.5.</summary>
        public static readonly string[] FormerDataNames = { "staging", "setup-admin.log", "setup-admin.prev.log" };

        /// <summary>In the game's Modules folder: where setup 1.0.0 put the module folders it replaced.</summary>
        public const string FormerAsideFolder = ".sns-setup-old";

        /// <summary>A copy of replaced modules: setup names the folder after the time (yyyyMMdd-HHmmss).</summary>
        public static bool IsBackup(string folderName) =>
            DateTime.TryParseExact(folderName, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

        /// <summary>
        /// Something setup downloaded, of any version, whole or half: a Coop release, the archive TAOM.CoopCompat comes in,
        /// or TAOM's launcher.
        /// </summary>
        public static bool IsDownload(string fileName)
        {
            string name = fileName.EndsWith(".part", StringComparison.OrdinalIgnoreCase) ? fileName.Substring(0, fileName.Length - 5) : fileName;
            return IsZipOf(name, "BannerlordCoop-v") || IsZipOf(name, "TAOM-Tools-Source-v") ||
                   name.Equals(TaomPins.Launcher.Name, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsZipOf(string name, string start) =>
            name.StartsWith(start, StringComparison.OrdinalIgnoreCase) && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// A crash report of Coop's older than <see cref="CrashReportDays"/>, by the time in the folder's name
        /// (2026-12-11_22-43-58_server_10564_a3e13242: time, role, process, random).
        /// </summary>
        public static bool IsOldCrashReport(string folderName, DateTime now)
        {
            string[] parts = folderName.Split('_');
            return parts.Length == 5 && parts[3].Length > 0 && parts[3].All(c => c >= '0' && c <= '9') &&
                   DateTime.TryParseExact(parts[0] + "_" + parts[1], "yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture,
                       DateTimeStyles.None, out var written) &&
                   written < now.AddDays(-CrashReportDays);
        }

        /// <summary>
        /// An older version of the running setup, by what the files say about themselves: a browser or a player may have
        /// named the file anything. The same version under another name isn't older.
        /// </summary>
        public static bool IsOlderSetup(SetupFile file, SetupFile running) =>
            !string.IsNullOrEmpty(file.Product) && file.Product == running.Product &&
            !string.IsNullOrEmpty(file.OriginalName) && file.OriginalName == running.OriginalName &&
            file.Version < running.Version;
    }

    /// <summary>What a program file says about itself (its version information).</summary>
    public sealed class SetupFile
    {
        public string Product { get; set; }
        public string OriginalName { get; set; }
        public Version Version { get; set; }
    }
}
