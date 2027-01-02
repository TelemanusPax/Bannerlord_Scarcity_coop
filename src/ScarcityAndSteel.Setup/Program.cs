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
        public string CompatZip { get; private set; }
        public bool IgnoreGameVersion { get; set; }
        public bool UpdateTaom { get; private set; }

        /// <summary>War Sails on or off, this time; null to go by what the player chose last.</summary>
        public bool? WarSails { get; set; }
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
        public double? FreeGigabytes { get; private set; }
        public string TaomServer { get; private set; }
        public string ProgramData { get; private set; }

        /// <summary>Not an option but found out on the way: why setup can't change the game's graphics settings.</summary>
        public string GraphicsLocked { get; set; }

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
                    case "--compat-zip": o.CompatZip = Next(); break;
                    case "--ignore-game-version": o.IgnoreGameVersion = true; break;
                    case "--update-taom": o.UpdateTaom = true; break;
                    case "--war-sails":
                        string sails = Next().ToLowerInvariant();
                        if (sails != "on" && sails != "off") throw new ArgumentException("--war-sails is on or off.");
                        o.WarSails = sails == "on";
                        break;
                    case "--steam-root": o.SteamRoot = Next(); break;
                    case "--data-dir": o.DataDir = Next(); break;
                    case "--game-args": o.GameArgs = Next(); break;
                    case "--system-dir": o.SystemDir = Next(); break;
                    case "--documents": o.Documents = Path.GetFullPath(Next()); break;
                    case "--memory-gb": o.MemoryGigabytes = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--free-gb": o.FreeGigabytes = double.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                    case "--taom-server": o.TaomServer = Next(); break;
                    case "--program-data": o.ProgramData = Path.GetFullPath(Next()); break;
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

        /// <summary>The file given for a release on the command line, or null to download it.</summary>
        public string GivenZip(PinnedModule module) => module.Id == Pins.CoopId ? CoopZip : CompatZip;

        public static string Usage =>
            Path.GetFileNameWithoutExtension(Program.Edition.ExeName) + " [options]\n" +
            "\n" +
            "  (no options)       Check, offer to fix what's wrong, then start Bannerlord for co-op.\n" +
            "  --check            Only check; change nothing. Exit code 0 means ready.\n" +
            "  --yes              Fix without asking.\n" +
            "  --no-launch        Don't start the game.\n" +
            "  --role host|join   Host or join without being asked.\n" +
            "  --game <folder>    The Bannerlord folder, if setup doesn't find it in Steam.\n" +
            "  --coop-zip <file>  Use this " + Pins.Coop.Zip.Name + " instead of downloading it.\n" +
            (Program.Edition.NeedsTaom
                ? "  --compat-zip <file>  Use this " + TaomPins.Compat.Zip.Name + " instead of downloading it.\n" +
                  "  --update-taom      Bring TAOM up to date, without asking, if its makers have a newer one.\n"
                : string.Empty) +
            (Program.Edition.TakesWarSails ? "  --war-sails on|off  Play with War Sails or without it, this time.\n" : string.Empty) +
            "  --ignore-game-version  Go on even though the game isn't " + Pins.GameVersion + ".\n" +
            "  --pack <save>      Only pack this co-op campaign for another PC (" + CampaignPack.FileName(Program.Edition) + ").\n" +
            "  --campaign <file>  Put this packed campaign on this PC. Without this, setup offers one that lies beside it.";
    }

    internal static class Program
    {
        /// <summary>Which of the two setups this exe is (its project file says so).</summary>
        public static SetupEdition Edition { get; } = SetupEdition.Find(typeof(Program).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == SetupEdition.MetadataKey)?.Value);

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
            Ui.Line(Edition.Title + " co-op setup " + Version + ", mod build " + ModPayload.BuildId());
            Ui.Line("Checks what you need to play " + Edition.Title + " in co-op, fixes what it can, then starts Bannerlord.");
            Ui.Line("You and your friend should both run a setup with the same mod build.");

            if (options.TaomServer != null) TaomServer.UseForTests(options.TaomServer);
            SetupState state;
            int fixRounds = 0;
            var asked = new HashSet<string>();
            while (true)
            {
                Ui.Line();
                Ui.Line("Checking...");
                state = Checks.Gather(options, options.GameDir, paths);
                if (!Checks.IsGameFolder(state.GameDir) && state.Installing == null && Ui.Interactive && state.SteamRoot != null)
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
                    foreach (var todo in todos.Where(f => f.Help != null))
                    {
                        if (Ui.Confirm(todo.HelpQuestion, todo.HelpByDefault)) todo.Help(paths);
                    }
                    Ui.WaitForEnter("Do what's listed above, then press Enter to check again.");
                    continue;
                }

                // What the player may do but needn't: asked once, and no unless they say yes.
                var offer = findings.FirstOrDefault(f => f.Level == Level.Note && f.Help != null && asked.Add(f.HelpQuestion));
                if (offer != null && (offer.Accepted || Ui.Confirm(offer.HelpQuestion, false)))
                {
                    offer.Help(paths);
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

            // As administrator, Documents and setup's data folder can be another user's, and the game has to run as the player.
            bool elevated = Platform.IsElevated();
            if (!elevated) Cleanup.Run(state.GameDir, options, paths);
            Ui.Line("Everything is ready.");
            if (elevated)
            {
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

            string role = options.Role ?? AskRole(state, paths);
            if (role == null) return 0;
            if (role == "move")
            {
                bool packed = Campaigns.AskAndPack(options, paths);
                Ui.WaitForEnter("Press Enter to close.");
                return packed ? 0 : 1;
            }

            Launch(state, options.GameArgs);
            ShowInstructions(role, state);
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

            var fileFixes = fixes.Where(f => f.Fix != FixKind.StartSteam && f.Fix != FixKind.InstallTaom).ToList();
            if (fileFixes.Count > 0 && !InstallFiles(state, fileFixes, options, paths)) return false;

            // The long one last: the rest is in place by then.
            return !fixes.Any(f => f.Fix == FixKind.InstallTaom) || TaomDownload.Run(state, options, paths);
        }

        private static bool InstallFiles(SetupState state, List<Finding> fileFixes, Options options, SetupPaths paths)
        {
            // Download and back up before anything in the game folder changes.
            var zips = new Dictionary<PinnedModule, string>();
            try
            {
                foreach (var release in Releases(fileFixes))
                {
                    Ui.Status("FIX", ConsoleColor.Cyan, "Getting " + release.Name + " " + release.Version + "...");
                    zips[release] = Downloads.Ensure(release.Zip, paths, options.GivenZip(release));
                }
                ModuleInstaller.BackUp(state.GameDir, ModulesToReplace(fileFixes).ToList(), paths);
            }
            catch (Exception ex)
            {
                Ui.Error("Nothing changed: " + Describe(ex));
                Ui.Log(ex.ToString());
                FolderOps.TryDelete(paths.Backups); // half a copy, when the drive is full
                return false;
            }
            return ApplyFiles(state, fileFixes, zips, options);
        }

        /// <summary>
        /// Changes one of the game's graphics settings. Where the file can't be written (it is read-only, or Windows guards the
        /// folder), that mustn't hold up the rest: the next round of checks says what to look for in the game.
        /// </summary>
        private static void ChangeGraphics(SetupState state, Options options, string key, int value, string done)
        {
            if (options.GraphicsLocked != null) return;
            try
            {
                File.WriteAllText(state.EngineConfig, EngineConfig.With(File.ReadAllText(state.EngineConfig), key, value));
                Ui.Status("FIX", ConsoleColor.Cyan, done);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Changing " + state.EngineConfig + " failed: " + ex.Message);
                options.GraphicsLocked = ex.Message;
            }
        }

        /// <summary>The file work: install the modules and unblock their files. The backups are already made.</summary>
        private static bool ApplyFiles(SetupState state, List<Finding> fixes, Dictionary<PinnedModule, string> zips, Options options)
        {
            try
            {
                ModuleInstaller.CleanWorkFolder(state.GameDir);
                foreach (var release in Releases(fixes))
                {
                    Ui.Status("FIX", ConsoleColor.Cyan, "Installing " + release.Name + " " + release.Version + "...");
                    ModuleInstaller.InstallRelease(state.GameDir, release, zips[release]);
                    Ui.Detail("Installed in " + ModuleInstaller.ModuleFolder(state.GameDir, release.Id));
                }
                if (fixes.Any(f => f.Fix == FixKind.InstallMod))
                {
                    Ui.Status("FIX", ConsoleColor.Cyan, "Installing " + Pins.ModName + " " + ModPayload.Info().Version + "...");
                    ModuleInstaller.InstallMod(state.GameDir);
                    Ui.Detail("Installed in " + ModuleInstaller.ModuleFolder(state.GameDir, Pins.ModId));
                }
                if (fixes.Any(f => f.Fix == FixKind.TerrainQuality))
                    ChangeGraphics(state, options, TaomPins.TerrainQualityKey, TaomPins.LeastTerrainQuality, "Set the game's Terrain Quality to Medium.");
                if (fixes.Any(f => f.Fix == FixKind.KeepShaders))
                    ChangeGraphics(state, options, TaomPins.KeepShadersKey, 1, "The game now keeps the shaders it builds.");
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
            foreach (var release in Releases(fixes)) yield return release.Id;
            if (fixes.Any(f => f.Fix == FixKind.InstallMod)) yield return Pins.ModId;
        }

        private static IEnumerable<PinnedModule> Releases(List<Finding> fixes) =>
            fixes.Where(f => f.Fix == FixKind.InstallRelease).Select(f => f.Release);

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

        private static string AskRole(SetupState state, SetupPaths paths)
        {
            Ui.Line();
            while (true)
            {
                string answer = Ui.Ask("Are you hosting (H) or joining your friend's game (J)? M moves a campaign you host to another PC. " +
                                       (state.WarSailsFits ? "W switches War Sails " + (state.WarSailsOff ? "on" : "off") + ". " : string.Empty) +
                                       "Press Enter to close without starting the game:");
                if (answer == null || answer.Trim().Length == 0) return null;
                char c = char.ToLowerInvariant(answer.Trim()[0]);
                if (c == 'h') return "host";
                if (c == 'j') return "join";
                if (c == 'm') return "move";
                if (c == 'w' && state.WarSailsFits) SwitchWarSails(state, paths);
            }
        }

        /// <summary>Switches War Sails on or off for co-op and keeps that for the next time.</summary>
        private static void SwitchWarSails(SetupState state, SetupPaths paths)
        {
            try
            {
                if (state.WarSailsOff) File.Delete(paths.WarSailsOff);
                else File.WriteAllText(paths.WarSailsOff, "War Sails is switched off for co-op. Setup's W switches it on again.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Error("Setup can't keep that choice for the next time: " + Describe(ex));
            }

            state.WarSailsOff = !state.WarSailsOff;
            Ui.Line("War Sails is " + (state.WarSailsOff ? "off" : "on") + ". Your friend needs the same, and a campaign keeps what it was begun with.");
        }

        private static void Launch(SetupState state, string extraArguments)
        {
            string bin = Path.Combine(state.GameDir, "bin", "Win64_Shipping_Client");
            var modules = state.LoadOrder(Edition);
            string arguments = LaunchPlan.Arguments(modules, extraArguments);
            Ui.Line();
            Ui.Line("Starting Bannerlord with " + string.Join(", ", modules) + ".");
            Ui.Log("Bannerlord.exe " + arguments);
            // Through the shell, so the game inherits no handles from setup: with setup's output piped somewhere, the
            // pipe would otherwise stay open until the game closes.
            Process.Start(new ProcessStartInfo(Path.Combine(bin, "Bannerlord.exe"), arguments)
            {
                WorkingDirectory = bin,
                UseShellExecute = true,
            })?.Dispose();
            Ui.Line(Edition.NeedsTaom
                ? "The game takes a few minutes to show its menu, and much longer the first time."
                : "The game takes a minute to show its menu.");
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

        private static void ShowInstructions(string role, SetupState state)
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
            Ui.Notes(LaunchPlan.Notes(Edition, state.LoadOrder(Edition).Contains(Pins.WarSailsId)));
            Ui.Line();
        }
    }
}
