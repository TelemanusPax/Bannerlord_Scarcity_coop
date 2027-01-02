using System;
using System.Collections.Generic;
using System.Globalization;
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

    internal enum FixKind { None, StartSteam, InstallRelease, InstallMod, InstallTaom, Unblock, TerrainQuality, KeepShaders }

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

        /// <summary>The module a <see cref="FixKind.InstallRelease"/> installs.</summary>
        public PinnedModule Release { get; set; }

        /// <summary>
        /// What setup can do to help with a Todo, such as opening a Workshop page, and how it asks whether it should.
        /// </summary>
        public Action<SetupPaths> Help { get; private set; }
        public string HelpQuestion { get; private set; }

        /// <summary>The answer when the player just presses Enter. For a Note that is always no.</summary>
        public bool HelpByDefault { get; private set; }

        /// <summary>The player has said yes on the command line.</summary>
        public bool Accepted { get; set; }

        public Finding Offer(string question, Action<SetupPaths> help, bool byDefault = true)
        {
            HelpQuestion = question;
            Help = help;
            HelpByDefault = byDefault;
            return this;
        }

        /// <summary>True for a Stop the player may choose to continue past (a different game version).</summary>
        public bool CanOverride { get; set; }
    }

    internal sealed class WorkshopCopy
    {
        public string ItemId { get; set; }
        public string Folder { get; set; }
        public ModuleInfo Info { get; set; }
    }

    /// <summary>A module folder that setup looks after, and how it differs from what setup would install.</summary>
    internal sealed class InstalledModule
    {
        /// <summary>Null when it isn't installed.</summary>
        public ModuleInfo Info { get; set; }

        /// <summary>The folder is a link to another one: setup leaves it alone.</summary>
        public bool IsLink { get; set; }

        /// <summary>Null when it isn't installed or is a link.</summary>
        public ManifestDiff Diff { get; set; }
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

        /// <summary>What Steam says about a Bannerlord that it hasn't finished installing; null without one.</summary>
        public AppManifest Installing { get; set; }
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

        /// <summary>War Sails as it is installed, null without it; and whether the player has switched it off.</summary>
        public ModuleInfo WarSails { get; set; }
        public bool WarSailsOff { get; set; }

        /// <summary>War Sails is here, in the version that goes with the game.</summary>
        public bool WarSailsFits => string.Equals(WarSails?.Version, Pins.WarSailsVersion, StringComparison.OrdinalIgnoreCase);

        public InstalledModule Coop { get; set; }
        public InstalledModule Mod { get; set; }

        // Only with TAOM:

        /// <summary>The modules of TAOM, by id; null for one that isn't there.</summary>
        public Dictionary<string, ModuleInfo> Taom { get; } = new Dictionary<string, ModuleInfo>(StringComparer.OrdinalIgnoreCase);
        public InstalledModule Compat { get; set; }

        /// <summary>The newest public build of TAOM's makers and its version; null when their server doesn't say.</summary>
        public TaomBuild TaomBuild { get; set; }
        public string TaomNewest { get; set; }

        /// <summary>What their server has when this setup can't play it, and why; null otherwise.</summary>
        public string TaomUnfit { get; set; }

        /// <summary>The files of that build that aren't here, or not like that; null without the build.</summary>
        public List<TaomFile> TaomDifferences { get; set; }

        /// <summary>What is still to download of them, and the free space they need on the drive.</summary>
        public long TaomBytes { get; set; }
        public double TaomGigabytes { get; set; }

        /// <summary>An earlier run of setup began to download TAOM and didn't finish.</summary>
        public bool TaomUnfinished { get; set; }

        /// <summary>The game's graphics settings file, and the terrain quality in it; null when there is none yet.</summary>
        public string EngineConfig { get; set; }
        public int? TerrainQuality { get; set; }
        public int? KeepShaders { get; set; }

        /// <summary>Free space on the game's drive; 0 when Windows doesn't say.</summary>
        public double FreeGigabytes { get; set; }

        public string TaomVersion => Taom.TryGetValue(TaomPins.MainId, out var info) ? info?.Version : null;

        /// <summary>"TAOM_Map v2.0.42.3, ...": the versions of all its modules.</summary>
        public string TaomVersions => string.Join(", ", TaomPins.Modules.Select(id => id + " " + (Taom[id]?.Version ?? "-")));

        /// <summary>With just these versions setup has found every file of TAOM in place before.</summary>
        public bool TaomSeenComplete { get; set; }

        /// <summary>TAOM.CoopCompat fits the TAOM that is installed, so the game may load it.</summary>
        public bool CompatFits => Compat?.Info != null && TaomVersion != null &&
                                  string.Equals(Compat.Info.Version, TaomVersion, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// The modules the game is started with: the edition's, with War Sails if it is here and not switched off, and without a
        /// TAOM.CoopCompat made for another TAOM.
        /// </summary>
        public List<string> LoadOrder(SetupEdition edition) =>
            edition.Modules(WarSailsFits && !WarSailsOff).Where(id => id != TaomPins.CompatId || CompatFits).ToList();

        public List<WorkshopCopy> WorkshopCopies { get; } = new List<WorkshopCopy>();
        public List<string> BlockedFiles { get; } = new List<string>();
    }

    internal static class Checks
    {
        /// <summary>The only files Bannerlord and Coop load that a fresh Windows may not have.</summary>
        private static readonly string[] RuntimeFiles = { "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" };

        public static SetupState Gather(Options options, string gameDir, SetupPaths paths)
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
                    if (!manifest.IsInstalled)
                    {
                        state.Installing = manifest;
                        continue;
                    }
                    string candidate = Path.Combine(library, "steamapps", "common", manifest.InstallDir);
                    if (!IsGameFolder(candidate)) continue;
                    state.GameDir = candidate;
                    state.Manifest = manifest;
                    state.Installing = null;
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
                    if (Program.Edition.LoadOrder.Except(Pins.OfficialModules).Contains(info.Id, StringComparer.OrdinalIgnoreCase))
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

            if (Program.Edition.TakesWarSails)
            {
                // The folder alone says nothing: Steam's list does, where there is one.
                if (state.Manifest == null || state.Manifest.HasWarSails) state.WarSails = ReadModule(ModuleInstaller.ModuleFolder(state.GameDir, Pins.WarSailsId));
                state.WarSailsOff = options.WarSails == null ? File.Exists(paths.WarSailsOff) : !options.WarSails.Value;
            }

            state.Coop = Look(state.GameDir, Pins.CoopId, () => ModuleRelease.Manifest(Pins.Coop));
            state.Mod = Look(state.GameDir, Pins.ModId, ModPayload.Manifest);
            if (Program.Edition.NeedsTaom) GatherTaom(state, options, paths);
            state.BlockedFiles.AddRange(ModuleInstaller.BlockableFiles(state.GameDir).Where(Platform.IsBlocked));
            return state;
        }

        private static string Progress(AppManifest manifest) => manifest.BytesToDownload <= 0
            ? string.Empty
            : string.Format(CultureInfo.InvariantCulture, " ({0:0.0} of {1:0.0} GB are downloaded)", manifest.BytesDownloaded / 1e9, manifest.BytesToDownload / 1e9);

        private static void GatherTaom(SetupState state, Options options, SetupPaths paths)
        {
            foreach (var id in TaomPins.Modules) state.Taom[id] = ReadModule(ModuleInstaller.ModuleFolder(state.GameDir, id));
            state.TaomUnfinished = TaomDownload.IsUnfinished(state.GameDir);
            state.TaomBuild = TaomServer.Build();
            state.TaomUnfit = TaomServer.Unfit;
            if (state.TaomBuild != null)
            {
                state.TaomNewest = TaomServer.Version;
                state.TaomDifferences = TaomFiles.Differences(state.TaomBuild, state.GameDir, paths);
                long room = TaomDownload.RoomFor(state.GameDir, state.TaomDifferences, out long arrived);
                state.TaomBytes = state.TaomDifferences.Sum(f => f.Size) - arrived;
                state.TaomGigabytes = room / (1024.0 * 1024 * 1024) + 1;
                if (state.TaomDifferences.Count == 0) TaomFiles.RememberComplete(paths, state.TaomVersions);
            }
            state.TaomSeenComplete = TaomFiles.Known(paths).Complete == state.TaomVersions;
            state.Compat = Look(state.GameDir, TaomPins.CompatId, () => ModuleRelease.Manifest(TaomPins.Compat));
            state.EngineConfig = Path.Combine(Campaigns.Documents(options), EngineConfig.RelativePath);
            string graphics = ReadGraphics(state.EngineConfig, options);
            state.TerrainQuality = EngineConfig.Read(graphics, TaomPins.TerrainQualityKey);
            state.KeepShaders = EngineConfig.Read(graphics, TaomPins.KeepShadersKey);
            state.FreeGigabytes = options.FreeGigabytes ?? Platform.FreeGigabytes(state.GameDir);
        }

        private static string ReadGraphics(string file, Options options)
        {
            try
            {
                return File.Exists(file) ? File.ReadAllText(file) : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Reading " + file + " failed: " + ex.Message);
                options.GraphicsLocked = ex.Message;
                return null;
            }
        }

        /// <summary>What is in the folder of a module setup installs. The list of its files is only asked for when it is there.</summary>
        private static InstalledModule Look(string gameDir, string id, Func<Dictionary<string, string>> manifest)
        {
            string folder = ModuleInstaller.ModuleFolder(gameDir, id);
            var module = new InstalledModule { Info = ReadModule(folder), IsLink = FolderOps.IsLink(folder) };
            if (module.Info != null && !module.IsLink) module.Diff = FileManifest.Compare(manifest(), FileManifest.Compute(folder));
            return module;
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

            if (state.Installing != null)
            {
                var installing = new Finding(Level.Todo, "Steam hasn't finished installing Bannerlord" + Progress(state.Installing) + ".")
                    .Offer("Open Steam's Downloads page?", _ => Platform.OpenLink("steam://open/downloads"));
                installing.Details.Add("If the download is paused in Steam -> Downloads, press Resume there. Setup goes on once the game is installed.");
                findings.Add(installing);
                return findings;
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
                    .Offer("Open its Workshop page in Steam?", _ => Platform.OpenLink("steam://url/CommunityFilePage/" + copy.ItemId));
                duplicate.Details.Add("Setup installs its own copy in the game's Modules folder. Unsubscribe from the " +
                                      "Workshop item (setup can open its page), wait until Steam has removed it, then " +
                                      "check again.");
                findings.Add(duplicate);
            }

            if (Program.Edition.TakesWarSails && state.MissingOfficial.Count == 0) findings.Add(WarSailsFinding(state));
            findings.Add(ReleaseFinding(Pins.Coop, state.Coop));
            if (Program.Edition.NeedsTaom) findings.AddRange(TaomFindings(state, options));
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

            // What a PC is sold with, less what Windows keeps from the count.
            if (state.MemoryGigabytes > 0 && state.MemoryGigabytes < Program.Edition.HostGigabytes - 1)
            {
                var memory = new Finding(Level.Note, "This PC has " + Math.Round(state.MemoryGigabytes) + " GB of memory. That is little for hosting.");
                memory.Details.Add("Whoever hosts runs Bannerlord twice: their own game and Coop's server, which takes about " +
                                   Program.Edition.ServerGigabytes + " GB by itself. With less than " + Program.Edition.HostGigabytes +
                                   " GB both can become slow or crash. To join a friend's game it is enough.");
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
                                                      Pins.Coop.Name + " " + Pins.Coop.Version + " and this mod are made for.")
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

        /// <summary>War Sails: every player has it on, or none. Setup can't see the friend's PC, so it always says which it is here.</summary>
        private static Finding WarSailsFinding(SetupState state)
        {
            if (state.WarSails == null)
            {
                var none = new Finding(Level.Note, "War Sails isn't installed, so this PC plays without it.");
                none.Details.Add("Your friend has to switch it off too (W in their setup): Coop only lets players in who have the same modules.");
                return none;
            }

            if (!state.WarSailsFits)
            {
                var other = new Finding(Level.Note, "War Sails is " + state.WarSails.Version + ", not the " + Pins.WarSailsVersion + " that goes with Bannerlord " +
                                                    Pins.GameVersion + ", so it stays off.");
                other.Details.Add("In Steam: right-click Mount & Blade II: Bannerlord -> Properties -> Installed Files -> Verify integrity " +
                                  "of game files, then run setup again. Without it, your friend has to switch it off too (W in their setup).");
                return other;
            }

            if (state.WarSailsOff)
            {
                var off = new Finding(Level.Note, "War Sails is installed but switched off for co-op.");
                off.Details.Add("It has to be off for your friend too. W switches it on again, when setup asks whether you host or join.");
                return off;
            }

            var on = new Finding(Level.Ok, "War Sails " + state.WarSails.Version + " is on. Your friend needs it on too.");
            on.Details.Add("A campaign begun without War Sails needs it off: press W when setup asks whether you host or join.");
            return on;
        }

        private static Finding RuntimeFinding(SetupState state)
        {
            var finding = new Finding(Level.Todo, "Windows doesn't have Microsoft's C++ runtime yet (" +
                                                  string.Join(", ", state.MissingRuntime) + "), and Bannerlord can't start without it.")
                .Offer("Start Bannerlord from Steam now?", _ => Platform.OpenLink("steam://rungameid/" + Pins.SteamAppId));
            finding.Details.Add("Steam installs it the first time you press Play. Start Bannerlord from Steam once, wait until its " +
                                "launcher opens, close the launcher, then check again.");
            if (state.RuntimeInstaller != null)
                finding.Details.Add("If it is still missing after that, run Microsoft's installer that Steam downloaded: " + state.RuntimeInstaller);
            return finding;
        }

        private static Finding ReleaseFinding(PinnedModule module, InstalledModule installed)
        {
            string name = module.Name;
            if (installed.IsLink)
            {
                return new Finding(Level.Stop, "Modules\\" + module.Id + " is a link to another folder; setup leaves it alone. " +
                                               "Replace it with " + name + " " + module.Version + " yourself.");
            }
            if (installed.Info == null)
            {
                return new Finding(Level.Fix, name + " isn't installed. Setup will download " + module.Version +
                                              " from GitHub (" + Megabytes(module.Zip.Size) + " MB) and install it.",
                    FixKind.InstallRelease) { Release = module };
            }
            if (installed.Diff.NeedsReinstall)
            {
                return new Finding(Level.Fix, name + " " + installed.Info.Version + " doesn't match the " + module.Version +
                                              " release (files: " + installed.Diff.Summary() + "). Setup will replace it with " +
                                              module.Version + " from GitHub and keep the old one until the new one is in place.",
                    FixKind.InstallRelease) { Release = module };
            }
            return new Finding(Level.Ok, name + " " + installed.Info.Version + ": all " + ModuleRelease.Manifest(module).Count +
                                         " files match the GitHub release.");
        }

        /// <summary>TAOM itself, the module that carries it through Coop, and the one graphics setting it can't do without.</summary>
        private static IEnumerable<Finding> TaomFindings(SetupState state, Options options)
        {
            var taom = TaomFinding(state, options);
            yield return taom;
            if (taom.Level == Level.Todo || taom.Level == Level.Stop) yield break;

            // What TAOM needs besides depends on the one that is there, or will be once setup got it.
            bool coming = taom.Fix == FixKind.InstallTaom;
            if (string.Equals(coming ? state.TaomNewest : state.TaomVersion, TaomPins.Version, StringComparison.OrdinalIgnoreCase))
            {
                yield return ReleaseFinding(TaomPins.Compat, state.Compat);
            }
            else if (coming)
            {
                // The next round of checks sees which it is.
            }
            else if (state.CompatFits)
            {
                yield return new Finding(Level.Ok, TaomPins.CompatId + " " + state.Compat.Info.Version + " fits this TAOM.");
            }
            else
            {
                var without = new Finding(Level.Note, "This setup has no " + TaomPins.CompatId + " for TAOM " + state.TaomVersion + ", so the game starts without it.");
                without.Details.Add("Co-op works, but your games don't tell each other about TAOM's own systems, such as the momentum of " +
                                    "the War of the Ring and the careers. A newer version of this setup may bring it.");
                yield return without;
            }

            if (!File.Exists(state.EngineConfig))
            {
                var never = new Finding(Level.Todo, "Bannerlord has never been started on this PC, so it has no graphics settings yet.")
                    .Offer("Start Bannerlord from Steam now?", _ => Platform.OpenLink("steam://rungameid/" + Pins.SteamAppId));
                never.Details.Add("Start it from Steam once without any mods: press Play, wait for the main menu, then Exit Game. " +
                                  "TAOM needs the settings the game writes on the way.");
                yield return never;
            }
            if (options.GraphicsLocked != null && !(state.TerrainQuality >= TaomPins.LeastTerrainQuality && state.KeepShaders != 0))
            {
                var locked = new Finding(Level.Note, "Setup can't change the game's graphics settings: " + options.GraphicsLocked);
                if (!(state.TerrainQuality >= TaomPins.LeastTerrainQuality))
                    locked.Details.Add("Look in the game's Options that Terrain Quality is Medium or higher. Below that, TAOM's map has no ground.");
                if (state.KeepShaders != 1)
                    locked.Details.Add("After a switch between Calradia and Middle-earth the first battles load for minutes, because the game throws away " +
                                       "the shaders it has built.");
                yield return locked;
                yield break;
            }
            if (state.TerrainQuality < TaomPins.LeastTerrainQuality)
            {
                yield return new Finding(Level.Fix, "The game's Terrain Quality is below Medium, and TAOM's map needs Medium or higher. " +
                                                    "Setup will set it to Medium.", FixKind.TerrainQuality);
            }
            if (state.KeepShaders == 0)
            {
                yield return new Finding(Level.Fix, "The game throws away the shaders it has built whenever the list of mods changes, so after " +
                                                    "each switch between Calradia and Middle-earth the first battles would load for minutes. " +
                                                    "Setup will let it keep them.", FixKind.KeepShaders);
            }
        }

        private static Finding TaomFinding(SetupState state, Options options)
        {
            string version = state.TaomVersion, problem = TaomProblem(state);
            bool interrupted = problem == null && state.TaomUnfinished && state.TaomDifferences?.Count != 0;
            if (interrupted) problem = "TAOM isn't complete: its download was interrupted.";

            if (state.TaomUnfit != null)
            {
                if (problem != null) return new Finding(Level.Stop, problem + " Its makers' server only has " + state.TaomUnfit + ", so you need a newer version of this setup.");
                var gone = new Finding(Level.Note, "TAOM is " + version + ", and its makers have published " + state.TaomUnfit + ".");
                gone.Details.Add("Stay with " + version + " until there is a version of this setup for the new one, and don't let TAOM's launcher bring it up to date.");
                return gone;
            }
            if (state.TaomBuild == null)
            {
                return interrupted ? AskWhetherComplete(state, problem) : problem != null ? AskForTaom(state, problem) : Installed(version, "is installed");
            }

            int differences = state.TaomDifferences.Count;
            if (differences == 0)
            {
                // As its makers have it, whatever the versions of its modules say.
                return Installed(version, "has all " + state.TaomBuild.Files.Count + " files, as its makers published them on " + state.TaomBuild.Published);
            }
            if (problem != null) return GetTaom(state, problem);
            int? behind = ModuleFiles.CompareVersions(version, state.TaomNewest);
            if (behind == 0) return GetTaom(state, differences + " file(s) of TAOM are missing or not as its makers have them.");
            return behind < 0 ? OfferUpdate(state, options) : Installed(version, "is installed");
        }

        private static Finding Installed(string version, string how)
        {
            if (version == TaomPins.Version) return new Finding(Level.Ok, TaomPins.Name + " " + version + " " + how + ".");
            var other = new Finding(Level.Note, "TAOM is " + version + ". This setup was made for " + TaomPins.Version + " and tested with that.");
            other.Details.Add("It will most likely work. If something goes wrong, look for a newer version of this setup first. Both of you " +
                              "need the same TAOM.");
            return other;
        }

        private static Finding OfferUpdate(SetupState state, Options options)
        {
            string version = state.TaomVersion;
            var update = new Finding(Level.Note, "TAOM's makers have published " + state.TaomNewest + " (" + state.TaomBuild.Published + "). You have " +
                                                 version + (version == TaomPins.Version ? ", which this setup was made for." : "."));
            update.Details.Add("Both of you need the same TAOM, and someone who installs it now gets the new one. If you both have " + version +
                               ", you can stay with it.");
            update.Details.Add("There is no way back from an update: their server only has the newest one. And this setup has no " + TaomPins.CompatId + " for it, so " +
                               "your games won't tell each other about TAOM's own systems, such as the careers.");
            if (!HasRoom(state))
            {
                update.Details.Add("An update needs " + Math.Ceiling(state.TaomGigabytes) + " GB of free space in the game's drive, which has " + Math.Floor(state.FreeGigabytes) + ".");
                return update;
            }
            update.Accepted = options.UpdateTaom;
            return update.Offer("Bring TAOM up to date now (" + TaomDownload.Size(state.TaomBytes) + ")?", paths => TaomDownload.Run(state, options, paths));
        }

        /// <summary>Why the modules of TAOM that are there can't be played; null when they can.</summary>
        private static string TaomProblem(SetupState state)
        {
            string version = state.TaomVersion;
            if (TaomPins.Modules.All(id => state.Taom[id] == null)) return TaomPins.Name + " (TAOM) isn't installed.";

            var wrong = state.TaomSeenComplete
                ? new List<string>()
                : TaomPins.Modules.Where(id => state.Taom[id] == null || state.Taom[id].Version != version).ToList();
            if (version == null || wrong.Count > 0)
            {
                return "TAOM isn't complete: " + string.Join(", ", wrong.Select(id =>
                           id + (state.Taom[id] == null ? " is missing" : " is " + state.Taom[id].Version))) +
                       (version == null ? "." : ", but TAOM is " + version + ".");
            }
            return ModuleFiles.CompareVersions(version, TaomPins.Version) < 0
                ? "TAOM is " + version + ", and this setup needs " + TaomPins.Version + " or newer."
                : null;
        }

        private static bool HasRoom(SetupState state) => state.FreeGigabytes <= 0 || state.FreeGigabytes >= state.TaomGigabytes;

        /// <summary>Setup downloads TAOM, or what is missing of it, once the drive has room.</summary>
        private static Finding GetTaom(SetupState state, string problem)
        {
            long bytes = state.TaomBytes;
            if (!HasRoom(state))
            {
                var room = new Finding(Level.Todo, problem);
                room.Details.Add("Setup can download it, but the game's drive has only " + Math.Floor(state.FreeGigabytes) + " GB free, and this takes " +
                                 Math.Ceiling(state.TaomGigabytes) + " GB. Make room there first.");
                return room;
            }

            var finding = new Finding(Level.Fix, problem + " Setup will download " + state.TaomNewest + " from its makers (" + TaomDownload.Size(bytes) +
                                                 ") into the game's folder.", FixKind.InstallTaom);
            if (bytes > 1e9)
            {
                finding.Details.Add("That takes about " + Math.Ceiling(bytes * 8 / 100e6 / 60) + " minutes with 100 Mbps. It comes from the server of TAOM's " +
                                    "makers that their own launcher uses, and setup compares every file with their list. You can close setup in " +
                                    "between: the next run goes on where it stopped.");
                finding.Details.Add("If you would rather use their launcher, install TAOM with it (" + TaomPins.DownloadPage + "), then run setup again.");
            }
            return finding;
        }

        /// <summary>
        /// Without the server, after a download of setup's that didn't finish: every module is there, but the files may be of two
        /// builds. Only the player knows whether TAOM's launcher has put that right since.
        /// </summary>
        private static Finding AskWhetherComplete(SetupState state, string text)
        {
            var finding = new Finding(Level.Todo, text + " Its makers' server doesn't answer now, or not in the way setup knows.")
                .Offer("Has TAOM's own launcher installed all of it since then?", _ => FolderOps.TryDelete(TaomDownload.PartsFolder(state.GameDir)), false);
            finding.Details.Add("Look whether this PC is online, then check again. If that doesn't help, install TAOM with its makers' own launcher (" +
                                TaomPins.DownloadPage + "): let it finish, don't press Play there, come back here and answer the question with y.");
            return finding;
        }

        /// <summary>Without the server: the launcher of TAOM's makers may still get there.</summary>
        private static Finding AskForTaom(SetupState state, string text)
        {
            var finding = new Finding(Level.Todo, text)
                .Offer("Download the TAOM Launcher from taommod.com (" + Megabytes(TaomPins.Launcher.Size) + " MB) and start it?", TaomLauncher.Start);
            finding.Details.Add("Setup would download it from its makers, but their server doesn't answer, or not in the way setup knows. Look whether " +
                                "this PC is online, then check again. If that doesn't help, install TAOM with its makers' own launcher.");
            finding.Details.Add("It downloads about " + TaomPins.Gigabytes + " GB. Windows asks whether the launcher may make changes: it has to, to " +
                                "put TAOM into the game's folder.");
            finding.Details.Add("In the TAOM Launcher: look whether it found the game (" + state.GameDir + "), or choose that folder with " +
                                "Browse. Then press Check for Updates and Download Update, and wait until it is done. Don't press Play there: " +
                                "close the launcher and come back here.");
            if (state.FreeGigabytes > 0 && state.FreeGigabytes < TaomPins.Gigabytes * 2)
            {
                finding.Details.Add("The game's drive has " + Math.Floor(state.FreeGigabytes) + " GB free. Make room first: keep about " +
                                    TaomPins.Gigabytes * 2 + " GB free, for the download and for what is unpacked from it.");
            }
            return finding;
        }

        private static Finding ModFinding(SetupState state)
        {
            var payload = ModPayload.Info();
            string name = Pins.ModName;
            if (state.Mod.IsLink)
            {
                return new Finding(Level.Stop, "Modules\\" + Pins.ModId + " is a link to another folder; setup leaves it alone.");
            }
            string build = payload.Version + " (build " + ModPayload.BuildId() + ")";
            if (state.Mod.Info == null)
            {
                return new Finding(Level.Fix, name + " isn't installed. Setup will install " + build + ".", FixKind.InstallMod);
            }
            if (state.Mod.Diff.NeedsReinstall)
            {
                return new Finding(Level.Fix, name + " " + state.Mod.Info.Version + " differs from the " + build +
                                              " in this setup (files: " + state.Mod.Diff.Summary() + "). Setup will replace it and " +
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
