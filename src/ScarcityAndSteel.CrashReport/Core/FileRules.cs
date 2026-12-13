using System;
using System.Globalization;
using System.Linq;

namespace ScarcityAndSteel.CrashReport.Core
{
    /// <summary>The kinds of file in Bannerlord's logs folder (C:\ProgramData\Mount and Blade II Bannerlord\logs).</summary>
    public enum LogKind
    {
        /// <summary>Not taken: screenshots, other mods' logs and the like.</summary>
        None,

        /// <summary>Scarcity &amp; Steel's own logs (ScarcityAndSteel_client.log, its .prev.log, _server, _local): always taken.</summary>
        Mod,

        /// <summary>rgl_log_&lt;process id&gt;.txt, the engine's log of one game process.</summary>
        Engine,

        /// <summary>rgl_log_errors_&lt;process id&gt;.txt.</summary>
        EngineErrors,

        /// <summary>watchdog_log_&lt;process id&gt;.txt, written by the game's watchdog when the process stops.</summary>
        Watchdog,

        /// <summary>launcher_log_&lt;process id&gt;.txt.</summary>
        Launcher,

        /// <summary>CrashUploader.*.txt and crashlist.txt, the game's crash uploader.</summary>
        CrashUploader,
    }

    /// <summary>What a file in a crash folder is to the report.</summary>
    public enum CrashFileVerdict
    {
        Include,

        /// <summary>A memory dump: large and a copy of the game's memory, so left out and listed instead.</summary>
        Dump,

        /// <summary>A picture, which can show anything that was on the screen: left out and listed.</summary>
        Picture,

        /// <summary>Coop's shareable.zip, a zip of the files beside it (and of a dump, when Coop caught one).</summary>
        Duplicate,

        /// <summary>Anything else that isn't text: left out and listed.</summary>
        NotText,
    }

    /// <summary>Which files a crash report takes and how much of them (DECISIONS ST14).</summary>
    public static class FileRules
    {
        /// <summary>A text file over this size keeps only its end, where a crash shows.</summary>
        public const long MaxTextBytes = 8L * 1024 * 1024;

        /// <summary>The newest crash folders taken from each place.</summary>
        public const int MaxCrashFolders = 5;

        /// <summary>The newest numbered logs (rgl_log_*, watchdog_log_* ...) taken of each kind.</summary>
        public const int MaxNumberedLogs = 12;

        /// <summary>How far back crash folders and the game's numbered logs are taken.</summary>
        public const int DefaultDays = 14;

        private static readonly string[] TextExtensions = { ".txt", ".log", ".json", ".xml", ".csv", ".ini", ".cfg", ".wer" };
        private static readonly string[] DumpExtensions = { ".dmp", ".mdmp", ".hdmp" };
        private static readonly string[] PictureExtensions = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tga", ".dds" };
        private static readonly string[] CrashEventSources = { "Application Error", "Application Hang", "Windows Error Reporting", ".NET Runtime" };
        private static readonly string[] GameWords = { "Bannerlord", "TaleWorlds", "Coop.CrashReporter" };

        public static LogKind KindOf(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return LogKind.None;
            if (Is(fileName, "ScarcityAndSteel_", ".log")) return LogKind.Mod;
            if (Is(fileName, "rgl_log_errors_", ".txt")) return LogKind.EngineErrors;
            if (Is(fileName, "rgl_log_", ".txt")) return LogKind.Engine;
            if (Is(fileName, "watchdog_log_", ".txt")) return LogKind.Watchdog;
            if (Is(fileName, "launcher_log_", ".txt")) return LogKind.Launcher;
            if (Is(fileName, "CrashUploader.", ".txt") || string.Equals(fileName, "crashlist.txt", StringComparison.OrdinalIgnoreCase))
            {
                return LogKind.CrashUploader;
            }

            return LogKind.None;
        }

        /// <summary>Coop's logs, which Coop keeps in the game's bin\Win64_Shipping_Client folder: always taken.</summary>
        public static bool IsCoopLog(string fileName) => Is(fileName, "Coop_", ".log");

        /// <summary>Other logs in that folder (BootPatches.log, NoHarmony.txt and the like): taken when recent.</summary>
        public static bool IsOtherBinLog(string fileName) =>
            !string.IsNullOrEmpty(fileName) && !IsCoopLog(fileName) &&
            !string.Equals(fileName, "steam_appid.txt", StringComparison.OrdinalIgnoreCase) &&
            (HasExtension(fileName, ".log") || HasExtension(fileName, ".txt"));

        public static CrashFileVerdict ClassifyCrashFile(string fileName)
        {
            if (string.Equals(fileName, "shareable.zip", StringComparison.OrdinalIgnoreCase)) return CrashFileVerdict.Duplicate;
            if (DumpExtensions.Any(e => HasExtension(fileName, e))) return CrashFileVerdict.Dump;
            if (PictureExtensions.Any(e => HasExtension(fileName, e))) return CrashFileVerdict.Picture;
            return IsText(fileName) ? CrashFileVerdict.Include : CrashFileVerdict.NotText;
        }

        /// <summary>Why a file was left out, for about.txt.</summary>
        public static string Why(CrashFileVerdict verdict)
        {
            switch (verdict)
            {
                case CrashFileVerdict.Dump:
                    return "a memory dump (a copy of the game's memory); send it only if asked";
                case CrashFileVerdict.Picture:
                    return "a picture, which can show anything that was on the screen";
                case CrashFileVerdict.Duplicate:
                    return "a zip of the files beside it";
                default:
                    return "not a text file";
            }
        }

        public static bool IsText(string fileName) => TextExtensions.Any(e => HasExtension(fileName, e));

        /// <summary>Windows error report folders (WER\ReportArchive, WER\ReportQueue) of the game or of Coop's crash reporter.</summary>
        public static bool IsGameErrorReportFolder(string folderName) =>
            !string.IsNullOrEmpty(folderName) &&
            (folderName.IndexOf("Bannerlord", StringComparison.OrdinalIgnoreCase) >= 0 ||
             folderName.IndexOf("Coop.CrashReporter", StringComparison.OrdinalIgnoreCase) >= 0);

        /// <summary>The Application event log sources that record a program stopping.</summary>
        public static bool IsCrashEventSource(string source) =>
            CrashEventSources.Any(s => string.Equals(s, source, StringComparison.OrdinalIgnoreCase));

        public static bool MentionsGame(string message) =>
            !string.IsNullOrEmpty(message) && GameWords.Any(w => message.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);

        public static string ReportFileName(DateTime now) =>
            "ScarcityAndSteel-CrashReport-" + now.ToString("yyyy-MM-dd_HH-mm", CultureInfo.InvariantCulture) + ".zip";

        /// <summary>A path inside the zip: the parts joined with forward slashes.</summary>
        public static string ZipPath(params string[] parts) =>
            string.Join("/", parts.Where(p => !string.IsNullOrEmpty(p)).Select(p => p.Replace('\\', '/').Trim('/')));

        private static bool Is(string name, string prefix, string extension) =>
            name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && HasExtension(name, extension);

        private static bool HasExtension(string name, string extension) =>
            name != null && name.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
    }
}
