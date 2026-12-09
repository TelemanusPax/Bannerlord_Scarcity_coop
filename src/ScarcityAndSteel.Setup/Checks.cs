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

        /// <summary>A page that helps with a Todo, such as a Workshop item to unsubscribe from.</summary>
        public string Link { get; set; }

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
        public List<string> Libraries { get; set; } = new List<string>();
        public string GameDir { get; set; }
        public AppManifest Manifest { get; set; }
        public string GameVersion { get; set; }

        /// <summary>The game folder has Steam's API (steam_api64.dll): the Steam version, not Epic's or GOG's.</summary>
        public bool SteamCopy { get; set; }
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
        public static SetupState Gather(Options options, string gameDir)
        {
            var state = new SetupState();
            state.SteamRoot = options.SteamRoot != null ? SteamLibrary.Normalize(options.SteamRoot) : Platform.SteamRoot();
            state.SteamExe = Platform.SteamExe(state.SteamRoot);
            state.SteamRunning = Platform.IsSteamRunning();
            if (state.SteamRoot != null)
            {
                string vdf = Path.Combine(state.SteamRoot, "steamapps", "libraryfolders.vdf");
                state.Libraries = SteamLibrary.LibraryPaths(File.Exists(vdf) ? File.ReadAllText(vdf) : null, state.SteamRoot);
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

            string version = Path.Combine(state.GameDir, "bin", "Win64_Shipping_Client", "Version.xml");
            state.GameVersion = File.Exists(version) ? ModuleFiles.ParseGameVersion(File.ReadAllText(version)) : null;
            state.SteamCopy = File.Exists(Path.Combine(state.GameDir, "bin", "Win64_Shipping_Client", "steam_api64.dll"));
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

            if (!string.Equals(state.GameVersion, Pins.GameVersion, StringComparison.OrdinalIgnoreCase) && !options.IgnoreGameVersion)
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
                                    "Properties -> Betas. \"None\" gives the current release; let Steam update the game, " +
                                    "then run setup again.");
                findings.Add(version);
            }
            else if (state.MissingOfficial.Count > 0)
            {
                var broken = new Finding(Level.Stop, "Bannerlord's own modules are missing or damaged: " +
                                                     string.Join(", ", state.MissingOfficial) + ".");
                broken.Details.Add("In Steam: right-click Mount & Blade II: Bannerlord -> Properties -> Installed Files -> " +
                                   "Verify integrity of game files, then run setup again.");
                findings.Add(broken);
            }
            else
            {
                bool otherVersion = !string.Equals(state.GameVersion, Pins.GameVersion, StringComparison.OrdinalIgnoreCase);
                findings.Add(new Finding(Level.Ok, "Bannerlord " + (state.GameVersion ?? "(version unknown)") + " at " + state.GameDir +
                                                   (otherVersion ? " (not " + Pins.GameVersion + "; going on as you asked)" : "")));
            }

            if (!state.SteamCopy)
            {
                var notSteam = new Finding(Level.Stop, "This Bannerlord isn't the Steam version " +
                                                       "(bin\\Win64_Shipping_Client\\steam_api64.dll is missing).");
                notSteam.Details.Add("Co-op here goes through Steam: hosting and joining use Steam lobbies. If it is the Steam " +
                                     "version, in Steam: right-click Mount & Blade II: Bannerlord -> Properties -> Installed " +
                                     "Files -> Verify integrity of game files, then run setup again.");
                findings.Add(notSteam);
            }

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
            return findings;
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
                                              Pins.CoopVersion + " from GitHub; your old copy is backed up first.",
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
                                              " in this setup (files: " + state.ModDiff.Summary() + "). Setup will replace it; " +
                                              "your old copy is backed up first.",
                    FixKind.InstallMod);
            }
            return new Finding(Level.Ok, name + " " + build + ": all " + ModPayload.Manifest().Count +
                                         " files match this setup.");
        }

        public static long Megabytes(long bytes) => (bytes + 512 * 1024) / (1024 * 1024);

        public static bool IsGameFolder(string folder) =>
            folder != null && File.Exists(Path.Combine(folder, "bin", "Win64_Shipping_Client", "Bannerlord.exe"));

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
