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
        public bool Help { get; private set; }

        // For testing and for setup's own administrator step; not in the help text.
        public string SteamRoot { get; private set; }
        public string DataDir { get; private set; }
        public string GameArgs { get; private set; }
        public bool NoElevate { get; private set; }
        public bool ElevatedChild { get; private set; }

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
                    case "--no-elevate": o.NoElevate = true; break;
                    case "--elevated-child": o.ElevatedChild = true; break;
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
            "\n" +
            "  (no options)       Check, offer to fix what's wrong, then start Bannerlord for co-op.\n" +
            "  --check            Only check; change nothing. Exit code 0 means ready.\n" +
            "  --yes              Fix without asking.\n" +
            "  --no-launch        Don't start the game.\n" +
            "  --role host|join   Host or join without being asked.\n" +
            "  --game <folder>    The Bannerlord folder, if setup doesn't find it in Steam.\n" +
            "  --coop-zip <file>  Use this " + Pins.CoopZipName + " instead of downloading it.\n" +
            "  --ignore-game-version  Go on even though the game isn't " + Pins.GameVersion + ".";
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
            Ui.OpenLog(paths.DataDir, options.ElevatedChild ? "setup-admin.log" : "setup.log");
            Ui.Log("Setup " + Version + " " + string.Join(" ", args));
            try
            {
                return options.ElevatedChild ? RunAdministratorStep(options, paths) : Run(options, paths);
            }
            catch (Exception ex)
            {
                Ui.Error("Setup stopped: " + ex.Message);
                Ui.Log(ex.ToString());
                if (Ui.LogPath != null) Ui.Line("Details are in " + Ui.LogPath);
                Ui.WaitForEnter("Press Enter to close.");
                return 3;
            }
            finally
            {
                Ui.CloseLog();
            }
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
                if (options.CheckOnly) return findings.All(f => f.Level == Level.Ok) ? 0 : 1;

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
                    var links = todos.Where(f => f.Link != null).Select(f => f.Link).Distinct().ToList();
                    if (links.Count > 0 && Ui.Confirm("Open the Workshop page" + (links.Count == 1 ? "" : "s") + " in Steam?", true))
                    {
                        links.ForEach(Platform.OpenLink);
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
            if (options.NoLaunch) return 0;

            string role = options.Role ?? AskRole();
            if (role == null) return 0;

            if (Platform.IsElevated())
            {
                Ui.Line();
                Ui.Line("Setup is running as administrator, so it won't start the game: the game has to run as you, like " +
                        "Steam does. Close this window and start setup again without \"Run as administrator\".");
                Ui.WaitForEnter("Press Enter to close.");
                return 0;
            }

            Launch(state.GameDir, options.GameArgs);
            ShowInstructions(role);
            Ui.WaitForEnter("Press Enter to close this window; the game keeps running.");
            return 0;
        }

        /// <summary>
        /// The part that needs administrator rights, when the game folder isn't writable: install the modules and
        /// unblock files. Runs in its own window, started by Run through Windows' administrator prompt.
        /// </summary>
        private static int RunAdministratorStep(Options options, SetupPaths paths)
        {
            Ui.Line(Pins.ModName + " co-op setup " + Version + ": the administrator step.");
            var state = Checks.Gather(options, options.GameDir);
            var fixes = Checks.Evaluate(state, options)
                .Where(f => f.Level == Level.Fix && f.Fix != FixKind.StartSteam).ToList();
            bool ok = ApplyFiles(state, fixes, options, paths);
            if (ok)
            {
                Ui.Line("Done. This window closes in a few seconds.");
                Thread.Sleep(3000);
                return 0;
            }
            Ui.WaitForEnter("Press Enter to close.");
            return 1;
        }

        private static bool ApplyFixes(SetupState state, List<Finding> fixes, Options options, SetupPaths paths)
        {
            if (fixes.Any(f => f.Fix == FixKind.StartSteam))
            {
                Ui.Status("FIX", ConsoleColor.Cyan, "Starting Steam...");
                if (!Platform.StartSteam(state.SteamExe, TimeSpan.FromSeconds(90)))
                {
                    Ui.Error("Steam didn't start. Start it yourself, sign in, and run setup again.");
                    return false;
                }
                Ui.Detail("Steam started. Sign in if it asks you to.");
            }

            var fileFixes = fixes.Where(f => f.Fix != FixKind.StartSteam).ToList();
            if (fileFixes.Count == 0) return true;

            string modules = Path.Combine(state.GameDir, "Modules");
            if (Platform.CanWrite(modules)) return ApplyFiles(state, fileFixes, options, paths);

            if (Platform.IsElevated() || options.NoElevate)
            {
                Ui.Error("Setup can't change files in " + modules + ".");
                return false;
            }

            // Download as this user first, then let an administrator copy of setup change the game folder.
            string zip = fileFixes.Any(f => f.Fix == FixKind.InstallCoop) ? DownloadCoop(options, paths) : null;
            Ui.Line("Windows needs administrator rights to change files in " + modules + ". It asks you now.");
            var args = new List<string> { "--elevated-child", "--yes", "--no-launch", "--game", state.GameDir, "--data-dir", paths.DataDir };
            if (zip != null) args.AddRange(new[] { "--coop-zip", zip });
            if (options.SteamRoot != null) args.AddRange(new[] { "--steam-root", options.SteamRoot });
            if (options.IgnoreGameVersion) args.Add("--ignore-game-version");
            int? code = Platform.RunElevated(args);
            if (code == null)
            {
                Ui.Error("Administrator rights weren't given, so nothing changed. Run setup again and answer Yes, " +
                         "or right-click it and choose Run as administrator.");
                return false;
            }
            if (code != 0)
            {
                Ui.Error("The administrator step failed; its log is " + Path.Combine(paths.DataDir, "setup-admin.log"));
                return false;
            }
            return true;
        }

        private static bool ApplyFiles(SetupState state, List<Finding> fixes, Options options, SetupPaths paths)
        {
            try
            {
                if (fixes.Any(f => f.Fix == FixKind.InstallCoop))
                {
                    string zip = DownloadCoop(options, paths);
                    Ui.Status("FIX", ConsoleColor.Cyan, "Installing " + Pins.CoopName + " " + Pins.CoopVersion + "...");
                    ModuleInstaller.InstallCoop(state.GameDir, zip, paths);
                    Ui.Detail("Installed in " + ModuleInstaller.ModuleFolder(state.GameDir, Pins.CoopId));
                }
                if (fixes.Any(f => f.Fix == FixKind.InstallMod))
                {
                    Ui.Status("FIX", ConsoleColor.Cyan, "Installing " + Pins.ModName + " " + ModPayload.Info().Version + "...");
                    ModuleInstaller.InstallMod(state.GameDir, paths);
                    Ui.Detail("Installed in " + ModuleInstaller.ModuleFolder(state.GameDir, Pins.ModId));
                }
                int unblocked = ModuleInstaller.UnblockModules(state.GameDir);
                if (unblocked > 0) Ui.Status("FIX", ConsoleColor.Cyan, "Unblocked " + unblocked + " file(s).");
                return true;
            }
            catch (Exception ex)
            {
                Ui.Error("Fixing failed: " + ex.Message);
                Ui.Log(ex.ToString());
                return false;
            }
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
                string answer = Ui.Ask("Are you hosting (H) or joining your friend's game (J)? Press Enter to close without starting the game:");
                if (answer == null || answer.Trim().Length == 0) return null;
                char c = char.ToLowerInvariant(answer.Trim()[0]);
                if (c == 'h') return "host";
                if (c == 'j') return "join";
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
