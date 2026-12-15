using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    internal sealed class Options
    {
        public bool CheckOnly { get; private set; }
        public bool Yes { get; private set; }
        public bool NoLaunch { get; private set; }
        public string Role { get; set; }
        public string GameDir { get; set; }
        public string CoopZip { get; private set; }
        public bool IgnoreGameVersion { get; set; }
        public string PackSave { get; private set; }
        public string CampaignZip { get; private set; }
        public bool Help { get; private set; }

        // For testing; not in the help text.
        public string SteamRoot { get; private set; }
        public string DataDir { get; private set; }
        public string GameArgs { get; private set; }
        public string SystemDir { get; private set; }
        public string Documents { get; private set; }
        public double? MemoryGigabytes { get; private set; }

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException(a + " needs a value.");
                switch (a.ToLowerInvariant())
                {
                    case "--check": o.CheckOnly = true; break;
                    case "--yes": o.Yes = true; break;
                    case "--no-launch": o.NoLaunch = true; break;
                    case "--role":
                        o.Role = Next().ToLowerInvariant();
                        if (o.Role != "host" && o.Role != "join") throw new ArgumentException("--role is host or join.");
                        break;
                    case "--game": o.GameDir = Next(); break;
                    case "--coop-zip": o.CoopZip = Next(); break;
                    case "--ignore-game-version": o.IgnoreGameVersion = true; break;
                    case "--steam-root": o.SteamRoot = Next(); break;
                    case "--data-dir": o.DataDir = Next(); break;
                    case "--game-args": o.GameArgs = Next(); break;
                    case "--system-dir": o.SystemDir = Next(); break;
                    case "--documents": o.Documents = Path.GetFullPath(Next()); break;
                    case "--memory-gb": o.MemoryGigabytes = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--pack": o.PackSave = Next(); break;
                    case "--campaign": o.CampaignZip = Next(); break;
                    case "--help":
                    case "-h":
                    case "/?": o.Help = true; break;
                    default: throw new ArgumentException("Unknown option: " + a);
                }
            }
            return o;
        }

        public const string Usage =
            "ScarcityAndSteel-Setup [--check] [--yes] [--no-launch] [--role host|join] [--game <folder>] [--coop-zip <file>]\n" +
            "                       [--pack <save>] [--campaign <file>]\n" +
            "\n" +
            "  (no options)       Check, offer to fix what's wrong, then start Bannerlord for co-op.\n" +
            "  --check            Only check; change nothing. Exit code 0 means ready.\n" +
            "  --yes              Fix without asking.\n" +
            "  --no-launch        Don't start the game.\n" +
            "  --role host|join   Host or join without being asked.\n" +
            "  --game <folder>    The Bannerlord folder, if setup doesn't find it in Steam.\n" +
            "  --coop-zip <file>  Use this " + Pins.CoopZipName + " instead of downloading it.\n" +
            "  --ignore-game-version  Go on even though the game isn't " + Pins.GameVersion + ".\n" +
            "  --pack <save>      Only pack this co-op campaign for another PC (" + CampaignPack.FileName + ").\n" +
            "  --campaign <file>  Put this packed campaign on this PC. Without this, setup offers one that lies beside it.";
    }

    internal static class Program
    {
        public static string Version =>
            typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0]
            ?? typeof(Program).Assembly.GetName().Version.ToString(3);

        [STAThread]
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
                Console.Error.WriteLine();
                Console.Error.WriteLine(Options.Usage);
                return 2;
            }
            if (options.Help)
            {
                Console.WriteLine(Options.Usage);
                return 0;
            }

            var paths = new SetupPaths(options.DataDir ?? SetupPaths.Default());
            Ui.Interactive = !options.CheckOnly && !Console.IsInputRedirected && Environment.UserInteractive;
            Ui.OpenLog(paths.DataDir, "setup.log");
            Ui.Log("Setup " + Version + " " + string.Join(" ", args));
            try
            {
                if (!TakeSingleInstance())
                {
                    Ui.Error("Setup is already running in another window. Finish there or close it, then start setup again.");
                    Ui.WaitForEnter("Press Enter to close.");
                    return 1;
                }
                return options.PackSave != null ? PackOnly(options, paths) : Run(options, paths);
            }
            catch (Exception ex)
            {
                Ui.Error("Setup stopped: " + Describe(ex));
                Ui.Log(ex.ToString());
                if (Ui.LogPath != null) Ui.Line("Details are in " + Ui.LogPath);
                Ui.WaitForEnter("Press Enter to close.");
                return 3;
            }
            finally
            {
                ReleaseSingleInstance();
                Ui.CloseLog();
            }
        }

        /// <summary>How many backups of replaced modules stay in setup's data folder.</summary>
        private const int BackupsKept = 3;

        private static Mutex _singleInstance;

        /// <summary>
        /// Two setups at once would share downloads and backups and could replace the same folder together, so a second
        /// one stops.
        /// </summary>
        private static bool TakeSingleInstance()
        {
            var mutex = new Mutex(false, @"Local\ScarcityAndSteelSetup");
            bool taken;
            try
            {
                taken = mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                taken = true; // an earlier setup ended without letting go; it's ours now
            }
            if (taken) _singleInstance = mutex;
            else mutex.Dispose();
            return taken;
        }

        private static void ReleaseSingleInstance()
        {
            if (_singleInstance == null) return;
            try
            {
                _singleInstance.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // not held by this thread
            }
            _singleInstance.Dispose();
            _singleInstance = null;
        }

        /// <summary>The message, plus the underlying cause when there is one (a network error inside an HTTP error, say).</summary>
        public static string Describe(Exception ex)
        {
            var root = ex.GetBaseException();
            return root == ex || string.IsNullOrEmpty(root.Message) ? ex.Message : ex.Message + " (" + root.Message + ")";
        }

        private static int Run(Options options, SetupPaths paths)
        {
            Ui.Line(Pins.ModName + " co-op setup " + Version + ", mod build " + ModPayload.BuildId());
            Ui.Line("Checks what you need to play " + Pins.ModName + " in co-op, fixes what it can, then starts Bannerlord.");
            Ui.Line("You and your friend should both run a setup with the same mod build.");

            SetupState state;
            int fixRounds = 0;
            while (true)
            {
                Ui.Line();
                Ui.Line("Checking...");
                state = Checks.Gather(options, options.GameDir);
                if (!Checks.IsGameFolder(state.GameDir) && Ui.Interactive && state.SteamRoot != null)
                {
                    string folder = AskForGameFolder(state.GameDir);
                    if (folder != null)
                    {
                        options.GameDir = folder;
                        continue;
                    }
                }

                var findings = Checks.Evaluate(state, options);
                Show(findings);
                if (options.CheckOnly) return findings.All(f => f.Level == Level.Ok || f.Level == Level.Note) ? 0 : 1;

                var stops = findings.Where(f => f.Level == Level.Stop).ToList();
                if (stops.Count > 0)
                {
                    if (stops.All(f => f.CanOverride) && Ui.Confirm("Go on anyway? Co-op may fail with another game version.", false))
                    {
                        options.IgnoreGameVersion = true;
                        continue;
                    }
                    Ui.WaitForEnter("Press Enter to close.");
                    return 1;
                }

                var todos = findings.Where(f => f.Level == Level.Todo).ToList();
                if (todos.Count > 0)
                {
                    if (!Ui.Interactive) return 1;
                    foreach (var todo in todos.Where(f => f.Link != null))
                    {
                        if (Ui.Confirm(todo.LinkQuestion, true)) Platform.OpenLink(todo.Link);
                    }
                    Ui.WaitForEnter("Do what's listed above, then press Enter to check again.");
                    continue;
                }

                var fixes = findings.Where(f => f.Level == Level.Fix).ToList();
                if (fixes.Count == 0) break;
                // Only fixing rounds count: waiting for the player (TODO) can take any number of rounds.
                if (fixRounds == 3)
                {
                    Ui.Error("Setup couldn't fix everything (see above).");
                    Ui.WaitForEnter("Press Enter to close.");
                    return 1;
                }
                if (!options.Yes && !Ui.Confirm("Fix " + (fixes.Count == 1 ? "this" : "these") + " now?", true))
                {
                    Ui.WaitForEnter("Nothing changed. Press Enter to close.");
                    return 1;
                }
                fixRounds++;
                Ui.Line();
                if (!ApplyFixes(state, fixes, options, paths))
                {
                    Ui.WaitForEnter("Press Enter to close.");
                    return 1;
                }
            }

            Ui.Line("Everything is ready.");
            if (Platform.IsElevated())
            {
                // As administrator, Documents can be another user's, and the game has to run as the player.
                if (options.NoLaunch && options.CampaignZip == null) return 0;
                Ui.Line();
                Ui.Line("Setup is running as administrator, so it stops here: the game has to run as you, like Steam does. " +
                        "Close this window and start setup again without \"Run as administrator\".");
                Ui.WaitForEnter("Press Enter to close.");
                return options.CampaignZip == null ? 0 : 1;
            }

            if (!Campaigns.TakeIn(options, paths))
            {
                Ui.WaitForEnter("Press Enter to close.");
                return 1;
            }
            if (options.NoLaunch) return 0;

            string role = options.Role ?? AskRole();
            if (role == null) return 0;
            if (role == "move")
            {
                bool packed = Campaigns.AskAndPack(options, paths);
                Ui.WaitForEnter("Press Enter to close.");
                return packed ? 0 : 1;
            }

            Launch(state.GameDir, options.GameArgs);
            ShowInstructions(role);
            ReleaseSingleInstance();
            StayUntilTheGameCloses();
            return 0;
        }

        /// <summary>--pack: no checks of the game, but it must be closed, so the save isn't written meanwhile.</summary>
        private static int PackOnly(Options options, SetupPaths paths)
        {
            if (Platform.RunningGameProcesses().Count > 0)
            {
                Ui.Error("Close every Bannerlord window first, so the save isn't changing while setup packs it.");
                return 1;
            }
            return Campaigns.Pack(options.PackSave, options, paths) ? 0 : 1;
        }

        private static bool ApplyFixes(SetupState state, List<Finding> fixes, Options options, SetupPaths paths)
        {
            if (fixes.Any(f => f.Fix == FixKind.StartSteam))
            {
                if (Platform.IsElevated())
                {
                    Ui.Error("Setup is running as administrator, so it won't start Steam: the games Steam starts would run " +
                             "as administrator too. Start Steam yourself, then run setup again without \"Run as administrator\".");
                    return false;
                }
                Ui.Status("FIX", ConsoleColor.Cyan, "Starting Steam...");
                if (!Platform.StartSteam(state.SteamExe, TimeSpan.FromSeconds(90)))
                {
                    Ui.Error("Steam didn't start. Start it yourself, sign in, and run setup again.");
                    return false;
                }
                Ui.Detail("Steam started. Sign in if it asks you to.");
                Platform.WaitForSteamSignIn(TimeSpan.FromSeconds(60));
            }

            var fileFixes = fixes.Where(f => f.Fix != FixKind.StartSteam).ToList();
            if (fileFixes.Count == 0) return true;

            // Download and back up before anything in the game folder changes.
            string zip;
            try
            {
                zip = fileFixes.Any(f => f.Fix == FixKind.InstallCoop) ? DownloadCoop(options, paths) : null;
                ModuleInstaller.BackUp(state.GameDir, ModulesToReplace(fileFixes), paths);
            }
            catch (Exception ex)
            {
                Ui.Error("Nothing changed: " + Describe(ex));
                Ui.Log(ex.ToString());
                return false;
            }
            if (!ApplyFiles(state, fileFixes, zip)) return false;
            ModuleInstaller.PruneBackups(paths, BackupsKept);
            return true;
        }

        /// <summary>The file work: install the modules and unblock their files. The backups are already made.</summary>
        private static bool ApplyFiles(SetupState state, List<Finding> fixes, string coopZip)
        {
            try
            {
                ModuleInstaller.CleanWorkFolder(state.GameDir);
                if (fixes.Any(f => f.Fix == FixKind.InstallCoop))
                {
                    if (coopZip == null) throw new InvalidOperationException("Setup has no Coop download to install; run setup again.");
                    Ui.Status("FIX", ConsoleColor.Cyan, "Installing " + Pins.CoopName + " " + Pins.CoopVersion + "...");
                    ModuleInstaller.InstallCoop(state.GameDir, coopZip);
                    Ui.Detail("Installed in " + ModuleInstaller.ModuleFolder(state.GameDir, Pins.CoopId));
                }
                if (fixes.Any(f => f.Fix == FixKind.InstallMod))
                {
                    Ui.Status("FIX", ConsoleColor.Cyan, "Installing " + Pins.ModName + " " + ModPayload.Info().Version + "...");
                    ModuleInstaller.InstallMod(state.GameDir);
                    Ui.Detail("Installed in " + ModuleInstaller.ModuleFolder(state.GameDir, Pins.ModId));
                }
                int unblocked = ModuleInstaller.UnblockModules(state.GameDir);
                if (unblocked > 0) Ui.Status("FIX", ConsoleColor.Cyan, "Unblocked " + unblocked + " file(s).");
                return true;
            }
            catch (Exception ex)
            {
                Ui.Error("Fixing failed: " + Describe(ex));
                Ui.Log(ex.ToString());
                return false;
            }
            finally
            {
                FolderOps.TryDeleteEmpty(ModuleInstaller.WorkFolder(state.GameDir));
            }
        }

        private static IEnumerable<string> ModulesToReplace(List<Finding> fixes)
        {
            if (fixes.Any(f => f.Fix == FixKind.InstallCoop)) yield return Pins.CoopId;
            if (fixes.Any(f => f.Fix == FixKind.InstallMod)) yield return Pins.ModId;
        }

        private static string DownloadCoop(Options options, SetupPaths paths)
        {
            Ui.Status("FIX", ConsoleColor.Cyan, "Getting " + Pins.CoopName + " " + Pins.CoopVersion + "...");
            return CoopRelease.EnsureZip(paths, options.CoopZip);
        }

        private static void Show(List<Finding> findings)
        {
            foreach (var f in findings)
            {
                switch (f.Level)
                {
                    case Level.Ok: Ui.Status("OK", ConsoleColor.Green, f.Text); break;
                    case Level.Note: Ui.Status("NOTE", ConsoleColor.Yellow, f.Text); break;
                    case Level.Fix: Ui.Status("FIX", ConsoleColor.Cyan, f.Text); break;
                    case Level.Todo: Ui.Status("TODO", ConsoleColor.Yellow, f.Text); break;
                    default: Ui.Status("STOP", ConsoleColor.Red, f.Text); break;
                }
                foreach (var detail in f.Details) Ui.Detail(detail);
            }
        }

        private static string AskForGameFolder(string tried)
        {
            Ui.Line();
            Ui.Line(tried == null
                ? "Bannerlord wasn't found in your Steam libraries."
                : "No Bannerlord at " + tried + ".");
            string answer = Ui.Ask("Paste the game folder (the one with bin and Modules in it), or press Enter to stop:");
            if (string.IsNullOrWhiteSpace(answer)) return null;
            return answer.Trim().Trim('"');
        }

        private static string AskRole()
        {
            Ui.Line();
            while (true)
            {
                string answer = Ui.Ask("Are you hosting (H) or joining your friend's game (J)? M moves a campaign you host to another PC. " +
                                       "Press Enter to close without starting the game:");
                if (answer == null || answer.Trim().Length == 0) return null;
                char c = char.ToLowerInvariant(answer.Trim()[0]);
                if (c == 'h') return "host";
                if (c == 'j') return "join";
                if (c == 'm') return "move";
            }
        }

        private static void Launch(string gameDir, string extraArguments)
        {
            string bin = Path.Combine(gameDir, "bin", "Win64_Shipping_Client");
            string arguments = LaunchPlan.Arguments(Pins.LoadOrder, extraArguments);
            Ui.Line();
            Ui.Line("Starting Bannerlord with " + string.Join(", ", Pins.LoadOrder) + ".");
            Ui.Log("Bannerlord.exe " + arguments);
            // Through the shell, so the game inherits no handles from setup: with setup's output piped somewhere, the
            // pipe would otherwise stay open until the game closes.
            Process.Start(new ProcessStartInfo(Path.Combine(bin, "Bannerlord.exe"), arguments)
            {
                WorkingDirectory = bin,
                UseShellExecute = true,
            })?.Dispose();
            Ui.Line("The game takes a minute to show its menu.");
        }

        /// <summary>
        /// Keeps the steps on screen while the game runs and closes the window after it, so nothing of setup stays behind.
        /// Coop's server counts too: it can still be saving when the player's own game has closed.
        /// </summary>
        private static void StayUntilTheGameCloses()
        {
            if (!Ui.Interactive) return;
            Ui.Line("This window closes by itself once every Bannerlord window is closed. Press Enter to close it now; the game keeps running.");
            var started = DateTime.UtcNow;
            DateTime? closed = null;
            bool seen = false;
            while (!Ui.EnterPressed(TimeSpan.FromSeconds(5)))
            {
                var now = DateTime.UtcNow;
                if (Platform.RunningGameProcesses().Count > 0)
                {
                    seen = true;
                    closed = null;
                }
                else if (seen)
                {
                    closed = closed ?? now;
                    if (now - closed > TimeSpan.FromSeconds(8)) return;
                }
                else if (now - started > TimeSpan.FromMinutes(2))
                {
                    Ui.Error("Bannerlord didn't start. Try starting it from Steam once, then run setup again.");
                    Ui.WaitForEnter("Press Enter to close.");
                    return;
                }
            }
        }

        private static void ShowInstructions(string role)
        {
            Ui.Line();
            if (role == "host")
            {
                Ui.Line("You host. In the game:");
                Ui.Steps(LaunchPlan.HostSteps);
            }
            else
            {
                Ui.Line("You join. In the game:");
                Ui.Steps(LaunchPlan.JoinSteps);
            }
            Ui.Line();
            Ui.Line("Good to know:");
            Ui.Notes(LaunchPlan.CommonNotes);
            Ui.Line();
        }
    }
}
