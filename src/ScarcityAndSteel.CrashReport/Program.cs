using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using ScarcityAndSteel.CrashReport.Core;

namespace ScarcityAndSteel.CrashReport
{
    internal sealed class Options
    {
        public const string HelpText =
            "ScarcityAndSteel-CrashReport.exe [--out <folder>] [--days <n>] [--no-open] [--no-wait]\n" +
            "  Puts the files that explain a Bannerlord crash into one zip, on the Desktop unless --out names a folder.\n" +
            "  --days <n>   how far back to take crash folders and the game's numbered logs (default 14)\n" +
            "  --no-open    don't open the folder with the zip afterwards\n" +
            "  --no-wait    don't wait for Enter before closing";

        public string OutFolder { get; private set; }
        public int Days { get; private set; } = FileRules.DefaultDays;
        public bool NoOpen { get; private set; }
        public bool NoWait { get; private set; }
        public bool Help { get; private set; }

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];

                string Next()
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("Missing value after " + a);
                    return args[++i];
                }

                switch (a.ToLowerInvariant())
                {
                    case "--out":
                        o.OutFolder = Path.GetFullPath(Next());
                        break;
                    case "--days":
                        if (!int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out int days) || days < 1 || days > 3650)
                        {
                            throw new ArgumentException("--days needs a number from 1 to 3650.");
                        }

                        o.Days = days;
                        break;
                    case "--no-open":
                        o.NoOpen = true;
                        break;
                    case "--no-wait":
                        o.NoWait = true;
                        break;
                    case "--help":
                    case "-h":
                    case "/?":
                        o.Help = true;
                        break;
                    default:
                        throw new ArgumentException("Unknown option: " + a);
                }
            }

            return o;
        }
    }

    /// <summary>
    /// ScarcityAndSteel-CrashReport.exe (DECISIONS ST14): a player who crashed runs it, sends the zip it saves on the
    /// Desktop to the host, and the host passes it on. It only reads; the zip is the one file it writes.
    /// </summary>
    internal static class Program
    {
        private const long ChatAppLimit = 10L * 1024 * 1024;

        private static int Main(string[] args)
        {
            Options options;
            try
            {
                options = Options.Parse(args);
            }
            catch (ArgumentException ex)
            {
                Console.Error.WriteLine(ex.Message);
                Console.Error.WriteLine(Options.HelpText);
                return 2;
            }

            if (options.Help)
            {
                Console.WriteLine(Options.HelpText);
                return 0;
            }

            bool waitAtEnd = !options.NoWait && !Console.IsInputRedirected && Environment.UserInteractive;
            int code;
            try
            {
                code = Run(options);
            }
            catch (Exception ex)
            {
                Ui.Line();
                Ui.Error("The crash report could not be made: " + ex.Message);
                Ui.Text("Take a screenshot of this window and send it to the friend who sent you this program.");
                code = 1;
            }

            if (waitAtEnd)
            {
                Ui.Line();
                Console.Write("Press Enter to close.");
                Console.ReadLine();
            }

            return code;
        }

        private static int Run(Options options)
        {
            string version = typeof(Program).Assembly.GetName().Version.ToString(3);
            try
            {
                Console.Title = "Scarcity & Steel crash report";
            }
            catch (Exception)
            {
                // no console window
            }

            Ui.Line("Scarcity & Steel crash report " + version);
            Ui.Text("Puts the files that explain a Bannerlord crash into one zip file. Nothing is uploaded: you send the zip yourself.", 0);
            Ui.Line();

            List<string> running = SystemInfo.RunningGameProcesses();
            if (running.Count > 0)
            {
                Ui.Note("Bannerlord is still running (" + string.Join(", ", running) + "). The zip gets its logs so far. If the game crashed, close " +
                        "every Bannerlord window and run this again.");
                Ui.Line();
            }

            Ui.Line("Looking for crash files...");
            var collection = Collector.Gather(options.Days);
            foreach (var place in collection.Places)
            {
                if (place.Found) Ui.Ok(place.Label + ": " + place.Summary);
                else Ui.None(place.Label + ": " + place.Summary);
            }

            Ui.Line();
            var redactor = new Redactor(
                new[] { Environment.UserName, Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) },
                Environment.MachineName,
                SystemInfo.ThisPcSteamId(collection.SteamRoot));

            Ui.Line("Writing the zip...");
            var result = ReportWriter.Write(collection, redactor, options.OutFolder ?? OutputFolder(), DateTime.Now, version, running);
            Ui.Ok("Saved " + result.Path + " (" + ReportWriter.Size(result.Bytes) + ")");
            foreach (var problem in result.Problems) Ui.Note(problem);
            if (result.FilesWritten == 0) Ui.Note("No Bannerlord files were found on this PC, so the zip only describes the PC. Send it anyway.");
            Ui.Line();
            Ui.Text("Steam ids, network addresses, your Windows user and account names and your PC's name were replaced with placeholders. Player names " +
                    "in the logs were left as they are, and memory dumps were left out.");
            Ui.Line();
            Ui.Text("Send that zip file to the friend who sent you this program (Discord, Steam chat, e-mail...).");
            if (result.Bytes > ChatAppLimit)
            {
                Ui.Text("It is over 10 MB, more than Discord takes without Nitro. If your chat app refuses it, share it through Google Drive, " +
                        "OneDrive or Dropbox.");
            }

            if (!options.NoOpen && ShowInExplorer(result.Path)) Ui.Text("The folder with the zip is open now.");
            return 0;
        }

        /// <summary>The Desktop, or the first folder after it that can be written to.</summary>
        private static string OutputFolder()
        {
            var candidates = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                AppDomain.CurrentDomain.BaseDirectory,
            };
            foreach (var candidate in candidates)
            {
                if (!string.IsNullOrEmpty(candidate) && CanWrite(candidate)) return candidate;
            }

            return Path.GetTempPath();
        }

        private static bool CanWrite(string folder)
        {
            string probe = Path.Combine(folder, ".sns-crash-report-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(probe, "test");
                File.Delete(probe);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool ShowInExplorer(string path)
        {
            try
            {
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                Process.Start(new ProcessStartInfo(explorer, "/select,\"" + path + "\"") { UseShellExecute = true })?.Dispose();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
