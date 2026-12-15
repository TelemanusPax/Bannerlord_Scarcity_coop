using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    internal enum Level
    {
        /// <summary>Fine.</summary>
        Ok,

        /// <summary>Fine too, but the player should know.</summary>
        Note,

        /// <summary>Setup can fix it.</summary>
        Fix,

        /// <summary>Only the player can fix it, then setup checks again.</summary>
        Todo,

        /// <summary>Setup can't go on.</summary>
        Stop,
    }

    internal enum FixKind { None, StartSteam, InstallCoop, InstallMod, Unblock }

    internal sealed class Finding
    {
        public Finding(Level level, string text, FixKind fix = FixKind.None)
        {
            Level = level;
            Text = text;
            Fix = fix;
        }

        public Level Level { get; }
        public string Text { get; }
        public FixKind Fix { get; }
        public List<string> Details { get; } = new List<string>();

        /// <summary>Something setup can open that helps with a Todo, such as a Workshop page, and how it asks to open it.</summary>
        public string Link { get; set; }
        public string LinkQuestion { get; set; }

        /// <summary>True for a Stop the player may choose to continue past (a different game version).</summary>
        public bool CanOverride { get; set; }
    }

    internal sealed class WorkshopCopy
    {
        public string ItemId { get; set; }
        public string Folder { get; set; }
        public ModuleInfo Info { get; set; }
    }

    /// <summary>Everything setup looks at, gathered in one pass.</summary>
    internal sealed class SetupState
    {
        public string SteamRoot { get; set; }
        public string SteamExe { get; set; }
        public bool SteamRunning { get; set; }
        public bool SteamSignedIn { get; set; }
        public List<string> Libraries { get; set; } = new List<string>();
        public string GameDir { get; set; }
        public AppManifest Manifest { get; set; }
        public string GameVersion { get; set; }

        /// <summary>The game folder has Steam's API (steam_api64.dll): the Steam version, not Epic's or GOG's.</summary>
        public bool SteamCopy { get; set; }

        /// <summary>The folders of the game that this Windows user must be able to write to, but can't.</summary>
        public List<string> ReadOnlyFolders { get; } = new List<string>();
        public bool ModulesIsLink { get; set; }

        /// <summary>The files of Microsoft's C++ runtime that Windows lacks; Steam installs it when the game first starts.</summary>
        public List<string> MissingRuntime { get; } = new List<string>();
        public string RuntimeInstaller { get; set; }
        public bool SmartAppControl { get; set; }

        /// <summary>This PC's memory; 0 when Windows doesn't say.</summary>
        public double MemoryGigabytes { get; set; }
        public List<string> MissingOfficial { get; } = new List<string>();
        public List<string> RunningGame { get; set; } = new List<string>();
        public ModuleInfo Coop { get; set; }
        public ManifestDiff CoopDiff { get; set; }
        public bool CoopIsLink { get; set; }
        public ModuleInfo Mod { get; set; }
        public ManifestDiff ModDiff { get; set; }
        public bool ModIsLink { get; set; }
        public List<WorkshopCopy> WorkshopCopies { get; } = new List<WorkshopCopy>();
        public List<string> BlockedFiles { get; } = new List<string>();
    }

    internal static class Checks
    {
        /// <summary>The only files Bannerlord and Coop load that a fresh Windows may not have.</summary>
        private static readonly string[] RuntimeFiles = { "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" };

        /// <summary>
        /// What a PC sold with 16 GB reports at least. Whoever hosts runs two Bannerlords; the server alone takes about 6 GB
        /// (5.9 to 6.1 measured, with a campaign of about 300 days).
        /// </summary>
        private const double HostGigabytes = 15;

        public static SetupState Gather(Options options, string gameDir)
        {
            var state = new SetupState();
            state.SteamRoot = options.SteamRoot != null ? SteamLibrary.Normalize(options.SteamRoot) : Platform.SteamRoot();
            state.SteamExe = Platform.SteamExe(state.SteamRoot);
            state.SteamRunning = Platform.IsSteamRunning();
            state.SteamSignedIn = Platform.IsSteamSignedIn();
            state.SmartAppControl = Platform.SmartAppControlIsOn();
            state.MemoryGigabytes = options.MemoryGigabytes ?? Platform.MemoryGigabytes();
            string system = options.SystemDir ?? Environment.SystemDirectory;
            state.MissingRuntime.AddRange(RuntimeFiles.Where(f => !File.Exists(Path.Combine(system, f))));
            if (state.SteamRoot != null)
            {
                string vdf = Path.Combine(state.SteamRoot, "steamapps", "libraryfolders.vdf");
                state.Libraries = SteamLibrary.LibraryPaths(File.Exists(vdf) ? File.ReadAllText(vdf) : null, state.SteamRoot);
                if (state.MissingRuntime.Count > 0) state.RuntimeInstaller = FindRuntimeInstaller(state.Libraries);
            }

            if (gameDir != null)
            {
                state.GameDir = SteamLibrary.Normalize(gameDir);
                // steamapps\common\<game> -> steamapps\appmanifest_261550.acf, for the branch.
                string steamapps = Path.GetDirectoryName(Path.GetDirectoryName(state.GameDir) ?? string.Empty);
                state.Manifest = ReadManifest(steamapps == null ? null : Path.Combine(steamapps, "appmanifest_" + Pins.SteamAppId + ".acf"));
            }
            else
            {
                foreach (var library in state.Libraries)
                {
                    var manifest = ReadManifest(Path.Combine(library, "steamapps", "appmanifest_" + Pins.SteamAppId + ".acf"));
                    if (manifest?.InstallDir == null) continue;
                    string candidate = Path.Combine(library, "steamapps", "common", manifest.InstallDir);
                    if (!IsGameFolder(candidate)) continue;
                    state.GameDir = candidate;
                    state.Manifest = manifest;
                    break;
                }
            }

            state.RunningGame = Platform.RunningGameProcesses();

            foreach (var library in state.Libraries)
            {
                string content = Path.Combine(library, "steamapps", "workshop", "content", Pins.SteamAppId);
                if (!Directory.Exists(content)) continue;
                foreach (var item in Directory.GetDirectories(content))
                {
                    var info = ReadModule(item);
                    if (info == null) continue;
                    if (string.Equals(info.Id, Pins.CoopId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(info.Id, Pins.ModId, StringComparison.OrdinalIgnoreCase))
                    {
                        state.WorkshopCopies.Add(new WorkshopCopy { ItemId = Path.GetFileName(item), Folder = item, Info = info });
                    }
                }
            }

            if (state.GameDir == null || !IsGameFolder(state.GameDir)) return state;

            string bin = Path.Combine(state.GameDir, "bin", "Win64_Shipping_Client");
            string modules = Path.Combine(state.GameDir, "Modules");
            string version = Path.Combine(bin, "Version.xml");
            state.GameVersion = File.Exists(version) ? ModuleFiles.ParseGameVersion(File.ReadAllText(version)) : null;
            state.SteamCopy = File.Exists(Path.Combine(bin, "steam_api64.dll"));
            state.ModulesIsLink = FolderOps.IsLink(modules);
            state.ReadOnlyFolders.AddRange(new[] { bin, modules }.Where(f => Directory.Exists(f) && !Platform.CanWrite(f)));
            foreach (var id in Pins.OfficialModules)
            {
                var info = ReadModule(ModuleInstaller.ModuleFolder(state.GameDir, id));
                if (info == null || !string.Equals(info.Id, id, StringComparison.OrdinalIgnoreCase)) state.MissingOfficial.Add(id);
            }

            string coop = ModuleInstaller.ModuleFolder(state.GameDir, Pins.CoopId);
            state.CoopIsLink = FolderOps.IsLink(coop);
            state.Coop = ReadModule(coop);
            if (state.Coop != null && !state.CoopIsLink)
            {
                state.CoopDiff = FileManifest.Compare(CoopRelease.Manifest(), FileManifest.Compute(coop));
            }

            string mod = ModuleInstaller.ModuleFolder(state.GameDir, Pins.ModId);
            state.ModIsLink = FolderOps.IsLink(mod);
            state.Mod = ReadModule(mod);
            if (state.Mod != null && !state.ModIsLink)
            {
                state.ModDiff = FileManifest.Compare(ModPayload.Manifest(), FileManifest.Compute(mod));
            }

            foreach (var folder in new[] { coop, mod })
            {
                state.BlockedFiles.AddRange(FileManifest.FilesOf(folder).Where(Platform.IsBlocked));
            }
            return state;
        }

        public static List<Finding> Evaluate(SetupState state, Options options)
        {
            var findings = new List<Finding>();

            if (state.SteamRoot == null)
            {
                findings.Add(new Finding(Level.Stop, "Steam isn't installed for this Windows user. Install Steam and Bannerlord first."));
            }
            else if (!state.SteamRunning)
            {
                findings.Add(new Finding(Level.Fix, "Steam isn't running. Setup will start it.", FixKind.StartSteam));
            }
            else if (!state.SteamSignedIn)
            {
                var signIn = new Finding(Level.Todo, "Steam is running, but nobody is signed in.");
                signIn.Details.Add("Sign in to Steam with the account that owns Bannerlord on this PC. Coop knows each player's " +
                                   "character by their Steam account.");
                findings.Add(signIn);
            }
            else
            {
                findings.Add(new Finding(Level.Ok, "Steam is running."));
            }

            if (state.GameDir == null || !IsGameFolder(state.GameDir))
            {
                var missing = new Finding(Level.Stop, state.GameDir == null
                    ? "Bannerlord wasn't found in your Steam libraries."
                    : "No Bannerlord at " + state.GameDir + " (bin\\Win64_Shipping_Client\\Bannerlord.exe is missing).");
                missing.Details.Add("Install it in Steam, or run setup with --game \"<the game folder>\".");
                findings.Add(missing);
                return findings;
            }

            findings.Add(GameFinding(state, options));

            if (!state.SteamCopy)
            {
                var notSteam = new Finding(Level.Stop, "This Bannerlord isn't the Steam version " +
                                                       "(bin\\Win64_Shipping_Client\\steam_api64.dll is missing).");
                notSteam.Details.Add("Co-op here goes through Steam: hosting and joining use Steam lobbies. If it is the Steam " +
                                     "version, in Steam: right-click Mount & Blade II: Bannerlord -> Properties -> Installed " +
                                     "Files -> Verify integrity of game files, then run setup again.");
                findings.Add(notSteam);
            }

            if (state.ReadOnlyFolders.Count > 0)
            {
                var readOnly = new Finding(Level.Stop, "Windows doesn't let you change files in " + string.Join(" or ", state.ReadOnlyFolders) + ".");
                readOnly.Details.Add("Coop writes there while you play, so co-op can't run like this. In Steam: Steam -> Settings -> " +
                                     "Storage -> the drive with Bannerlord -> the three dots -> Repair Folder, then run setup again. If " +
                                     "that doesn't help, move the game: right-click it -> Properties -> Installed Files -> Move " +
                                     "install folder.");
                findings.Add(readOnly);
            }

            if (state.ModulesIsLink)
            {
                findings.Add(new Finding(Level.Stop, "The game's Modules folder is a link to another folder; setup leaves it alone."));
            }

            if (state.MissingRuntime.Count > 0) findings.Add(RuntimeFinding(state));

            if (state.RunningGame.Count > 0)
            {
                var running = new Finding(Level.Todo, "Bannerlord or one of its tools is running (" +
                                                      string.Join(", ", state.RunningGame) + ").");
                running.Details.Add("Close every Bannerlord window (when you host, Coop's server is a second one), so " +
                                    "setup can check files and start the game.");
                findings.Add(running);
            }

            foreach (var copy in state.WorkshopCopies)
            {
                var duplicate = new Finding(Level.Todo, (copy.Info.Name ?? copy.Info.Id) + " " + copy.Info.Version +
                                                        " is also installed from the Steam Workshop (item " + copy.ItemId +
                                                        "), so the game would find two copies.")
                {
                    Link = "steam://url/CommunityFilePage/" + copy.ItemId,
                    LinkQuestion = "Open its Workshop page in Steam?",
                };
                duplicate.Details.Add("Setup installs its own copy in the game's Modules folder. Unsubscribe from the " +
                                      "Workshop item (setup can open its page), wait until Steam has removed it, then " +
                                      "check again.");
                findings.Add(duplicate);
            }

            findings.Add(CoopFinding(state));
            findings.Add(ModFinding(state));

            if (state.BlockedFiles.Count > 0)
            {
                findings.Add(new Finding(Level.Fix, state.BlockedFiles.Count + " mod file(s) are marked by Windows as downloaded " +
                                                    "from the internet, which stops the game loading them. Setup will unblock them.",
                    FixKind.Unblock));
            }

            if (state.SmartAppControl)
            {
                var control = new Finding(Level.Note, "Windows' Smart App Control is on. It can stop the game loading Coop and " +
                                                      Pins.ModName + ", because their files aren't signed.");
                control.Details.Add("If Windows says it blocked a part of this game, or the main menu has no Host Co-op Sandbox, " +
                                    "that is why. Windows has no exception for single files. The switch is in Windows Security -> " +
                                    "App & browser control -> Smart App Control settings; read what Windows says there before " +
                                    "you change it, as it protects the whole PC.");
                findings.Add(control);
            }

            if (state.MemoryGigabytes > 0 && state.MemoryGigabytes < HostGigabytes)
            {
                var memory = new Finding(Level.Note, "This PC has " + Math.Round(state.MemoryGigabytes) + " GB of memory. That is little for hosting.");
                memory.Details.Add("Whoever hosts runs Bannerlord twice: their own game and Coop's server, which takes about 6 GB by " +
                                   "itself. With less than 16 GB both can become slow or crash. To join a friend's game it is enough.");
                findings.Add(memory);
            }
            return findings;
        }

        private static Finding GameFinding(SetupState state, Options options)
        {
            bool otherVersion = !string.Equals(state.GameVersion, Pins.GameVersion, StringComparison.OrdinalIgnoreCase);
            if (otherVersion && !options.IgnoreGameVersion)
            {
                var version = new Finding(Level.Stop, "Bannerlord is " + (state.GameVersion ?? "an unknown version") +
                                                      ", but co-op needs " + Pins.GameVersion + ": the version " +
                                                      Pins.CoopName + " " + Pins.CoopVersion + " and this mod are made for.")
                {
                    CanOverride = true,
                };
                if (state.Manifest != null && !state.Manifest.IsPublicBranch)
                {
                    version.Details.Add("Steam has the \"" + state.Manifest.BetaKey + "\" branch selected for Bannerlord.");
                }
                version.Details.Add("Both players need the same version. In Steam: right-click Mount & Blade II: Bannerlord -> " +
                                    "Properties -> Betas.");
                version.Details.Add(ModuleFiles.CompareVersions(state.GameVersion, Pins.GameVersion) > 0
                    ? "Your game is newer. If the list there has " + Pins.GameVersion + ", choose it, let Steam change the game, then " +
                      "run setup again. If it doesn't, you need a newer version of this setup."
                    : "\"None\" there gives the current release. Let Steam update the game, then run setup again.");
                return version;
            }

            if (state.MissingOfficial.Count > 0)
            {
                var broken = new Finding(Level.Stop, "Bannerlord's own modules are missing or damaged: " +
                                                     string.Join(", ", state.MissingOfficial) + ".");
                broken.Details.Add("In Steam: right-click Mount & Blade II: Bannerlord -> Properties -> Installed Files -> " +
                                   "Verify integrity of game files, then run setup again.");
                return broken;
            }

            return new Finding(Level.Ok, "Bannerlord " + (state.GameVersion ?? "(version unknown)") + " at " + state.GameDir +
                                         (otherVersion ? " (not " + Pins.GameVersion + "; going on as you asked)" : ""));
        }

        private static Finding RuntimeFinding(SetupState state)
        {
            var finding = new Finding(Level.Todo, "Windows doesn't have Microsoft's C++ runtime yet (" +
                                                  string.Join(", ", state.MissingRuntime) + "), and Bannerlord can't start without it.")
            {
                Link = "steam://rungameid/" + Pins.SteamAppId,
                LinkQuestion = "Start Bannerlord from Steam now?",
            };
            finding.Details.Add("Steam installs it the first time you press Play. Start Bannerlord from Steam once, wait until its " +
                                "launcher opens, close the launcher, then check again.");
            if (state.RuntimeInstaller != null)
                finding.Details.Add("If it is still missing after that, run Microsoft's installer that Steam downloaded: " + state.RuntimeInstaller);
            return finding;
        }

        private static Finding CoopFinding(SetupState state)
        {
            string name = Pins.CoopName;
            if (state.CoopIsLink)
            {
                return new Finding(Level.Stop, "Modules\\" + Pins.CoopId + " is a link to another folder; setup leaves it alone. " +
                                               "Replace it with Coop " + Pins.CoopVersion + " yourself.");
            }
            if (state.Coop == null)
            {
                return new Finding(Level.Fix, name + " isn't installed. Setup will download " + Pins.CoopVersion +
                                              " from GitHub (" + Megabytes(Pins.CoopZipSize) + " MB) and install it.",
                    FixKind.InstallCoop);
            }
            if (state.CoopDiff.NeedsReinstall)
            {
                return new Finding(Level.Fix, name + " " + state.Coop.Version + " doesn't match the " + Pins.CoopVersion +
                                              " release (files: " + state.CoopDiff.Summary() + "). Setup will replace it with " +
                                              Pins.CoopVersion + " from GitHub and keep the old one until the new one is in place.",
                    FixKind.InstallCoop);
            }
            return new Finding(Level.Ok, name + " " + state.Coop.Version + ": all " + CoopRelease.Manifest().Count +
                                         " files match the GitHub release.");
        }

        private static Finding ModFinding(SetupState state)
        {
            var payload = ModPayload.Info();
            string name = Pins.ModName;
            if (state.ModIsLink)
            {
                return new Finding(Level.Stop, "Modules\\" + Pins.ModId + " is a link to another folder; setup leaves it alone.");
            }
            string build = payload.Version + " (build " + ModPayload.BuildId() + ")";
            if (state.Mod == null)
            {
                return new Finding(Level.Fix, name + " isn't installed. Setup will install " + build + ".", FixKind.InstallMod);
            }
            if (state.ModDiff.NeedsReinstall)
            {
                return new Finding(Level.Fix, name + " " + state.Mod.Version + " differs from the " + build +
                                              " in this setup (files: " + state.ModDiff.Summary() + "). Setup will replace it and " +
                                              "keep the old one until the new one is in place.",
                    FixKind.InstallMod);
            }
            return new Finding(Level.Ok, name + " " + build + ": all " + ModPayload.Manifest().Count +
                                         " files match this setup.");
        }

        public static long Megabytes(long bytes) => (bytes + 512 * 1024) / (1024 * 1024);

        public static bool IsGameFolder(string folder) =>
            folder != null && File.Exists(Path.Combine(folder, "bin", "Win64_Shipping_Client", "Bannerlord.exe"));

        /// <summary>The newest 64-bit C++ runtime installer among those Steam keeps for its games, or null.</summary>
        private static string FindRuntimeInstaller(IEnumerable<string> libraries)
        {
            foreach (var library in libraries)
            {
                foreach (var year in new[] { "2022", "2019", "2017", "2015" })
                {
                    string file = Path.Combine(library, "steamapps", "common", "Steamworks Shared", "_CommonRedist", "vcredist", year, "VC_redist.x64.exe");
                    if (File.Exists(file)) return file;
                }
            }
            return null;
        }

        private static AppManifest ReadManifest(string path)
        {
            try
            {
                return path != null && File.Exists(path) ? SteamLibrary.ParseAppManifest(File.ReadAllText(path)) : null;
            }
            catch (Exception ex)
            {
                Ui.Log("Reading " + path + " failed: " + ex.Message);
                return null;
            }
        }

        private static ModuleInfo ReadModule(string folder)
        {
            string file = Path.Combine(folder, "SubModule.xml");
            try
            {
                return File.Exists(file) ? ModuleFiles.ParseSubModule(File.ReadAllText(file)) : null;
            }
            catch (Exception ex)
            {
                Ui.Log("Reading " + file + " failed: " + ex.Message);
                return null;
            }
        }
    }
}
