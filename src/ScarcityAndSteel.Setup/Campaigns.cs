using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    /// <summary>
    /// Moving a campaign to another host's PC (Core\CampaignPack.cs does the file work): packing it here, and putting a
    /// package that lies beside this setup into the game's Documents folder.
    /// </summary>
    internal static class Campaigns
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm";

        /// <summary>The game's folder in Documents, which Windows may keep in OneDrive.</summary>
        public static string Documents(Options options) => options.Documents ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord");

        /// <summary>Asks which campaign to move, packs it and says what to do with the package.</summary>
        public static bool AskAndPack(Options options, SetupPaths paths)
        {
            var saves = CampaignPack.CoopSaves(Documents(options), Program.Edition);
            Ui.Line();
            if (saves.Count == 0)
            {
                Ui.Error("No co-op campaign was found in " + Path.Combine(Documents(options), "Game Saves") + ".");
                return false;
            }

            Ui.Line("Your co-op campaigns, the newest first:");
            var shown = saves.Take(15).ToList();
            for (int i = 0; i < shown.Count; i++)
                Ui.Line("  " + (i + 1) + ". " + shown[i].Name + "  (" + shown[i].Written.ToString(DateFormat) + ")");
            while (true)
            {
                string answer = (Ui.Ask("Which one goes to the other PC? Type its number, or press Enter for 1:") ?? string.Empty).Trim();
                if (answer.Length == 0) return Pack(shown[0].Name, options, paths);
                if (int.TryParse(answer, out int number) && number >= 1 && number <= shown.Count) return Pack(shown[number - 1].Name, options, paths);
            }
        }

        public static bool Pack(string saveName, Options options, SetupPaths paths)
        {
            string target = Path.Combine(PackageFolder(), CampaignPack.FileName(Program.Edition));
            if (File.Exists(target) && !options.Yes &&
                !Ui.Confirm("Replace the package made on " + File.GetLastWriteTime(target).ToString(DateFormat) + " (" + target + ")?", true))
            {
                return false;
            }

            string part = target + ".part";
            try
            {
                List<string> packed;
                using (var output = new FileStream(part, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                {
                    packed = CampaignPack.Write(output, Documents(options), saveName,
                        Path.GetFileNameWithoutExtension(Program.Edition.ExeName) + " " + Program.Version + " on " + DateTime.Now.ToString(DateFormat),
                        Program.Edition);
                    CampaignPack.Read(output); // the other PC will check it the same way
                }

                if (File.Exists(target)) File.Delete(target);
                File.Move(part, target);
                Remember(target, paths);
                Ui.Line();
                Ui.Status("OK", ConsoleColor.Green, "Packed \"" + saveName + "\" into " + target);
                foreach (var path in packed) Ui.Log("  " + path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)
            {
                Ui.Error("Packing \"" + saveName + "\" failed: " + Program.Describe(ex));
                return false;
            }
            finally
            {
                if (File.Exists(part)) File.Delete(part);
            }

            Ui.Line();
            Ui.Line("To play it on the other PC:");
            Ui.Steps(LaunchPlan.MoveSteps(Program.Edition));
            Ui.Line();
            if (Ui.Interactive) Platform.ShowInExplorer(target);
            return true;
        }

        /// <summary>
        /// Puts the given package, or one lying beside this setup, on this PC after asking. Returns false when a package
        /// was given and couldn't be used.
        /// </summary>
        public static bool TakeIn(Options options, SetupPaths paths)
        {
            bool given = options.CampaignZip != null;
            string zip = given ? Path.GetFullPath(options.CampaignZip) : Ui.Interactive ? FindBesideSetup() : null;
            if (zip == null) return true;
            if (!given && IsKnown(zip, paths)) return true;

            string documents = Documents(options);
            try
            {
                using (var input = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var package = CampaignPack.Read(input);
                    if (!package.Fits(Program.Edition))
                    {
                        var other = Program.Edition == SetupEdition.Calradia ? SetupEdition.MiddleEarth : SetupEdition.Calradia;
                        throw new InvalidDataException("It holds a campaign of " + other.Title + ", which " + other.ExeName + " takes in.");
                    }
                    var plan = CampaignPack.Plan(package, documents);
                    if (plan.All(p => p.Change == PlannedChange.Same))
                    {
                        Ui.Status("OK", ConsoleColor.Green, "The campaign \"" + package.SaveName + "\" from " + Path.GetFileName(zip) + " is already on this PC.");
                        Remember(zip, paths);
                        return true;
                    }

                    if (!Agrees(package, plan, zip, documents, options)) return true;
                    CampaignPack.Apply(input, plan, paths.CampaignBackup);
                    Remember(zip, paths);
                    Ui.Status("OK", ConsoleColor.Green, "The campaign \"" + package.SaveName + "\" is on this PC. Host it with Host Co-op Sandbox.");
                    if (plan.Any(p => p.Change == PlannedChange.Replace)) Ui.Detail("The files it replaced are in " + paths.CampaignBackup);
                    Ui.Detail("The package isn't needed any more. You can delete " + zip);
                    return true;
                }
            }
            catch (InvalidDataException ex)
            {
                Ui.Error("Setup won't use " + zip + ". " + ex.Message);
                Ui.Detail("Nothing on this PC changed. Copy the package from the other PC again, or delete this one.");
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Error("Putting the campaign on this PC failed: " + Program.Describe(ex));
                Ui.Log(ex.ToString());
                if (Directory.Exists(paths.CampaignBackup)) Ui.Detail("Files it was about to replace are in " + paths.CampaignBackup);
                Ui.Detail("If Windows' Controlled folder access is on, it may be keeping setup out of your Documents folder.");
            }

            return !given;
        }

        private static bool Agrees(CampaignPackage package, List<PlannedFile> plan, string zip, string documents, Options options)
        {
            Ui.Line();
            Ui.Line("There is a campaign from another PC beside this setup: \"" + package.SaveName + "\", saved " +
                    package.Save.Written.ToString(DateFormat) + ".");
            Ui.Detail("It brings the save, Coop's list of who plays which character, and the settings the campaign was played with, into " + documents + ".", 2);
            foreach (var replaced in plan.Where(p => p.Change == PlannedChange.Replace))
            {
                Ui.Detail("- Replaces your " + replaced.File.Path + " of " + replaced.Existing.Value.ToString(DateFormat) +
                          (replaced.IsNewerHere ? ", which is NEWER than the one in the package." : "."), 2);
            }

            if (plan.Any(p => p.Change == PlannedChange.Replace)) Ui.Detail("Setup keeps a copy of everything it replaces.", 2);
            bool newerSave = plan.Any(p => p.IsNewerHere && p.File == package.Save);
            return options.Yes || Ui.Confirm("Put it on this PC?", !newerSave);
        }

        /// <summary>The folder this setup was started from, or the desktop when nothing can be written there.</summary>
        private static string PackageFolder()
        {
            string beside = SetupFolder();
            return Platform.CanWrite(beside) ? beside : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        }

        private static string FindBesideSetup()
        {
            return new DirectoryInfo(SetupFolder()).GetFiles(CampaignPack.FilePattern(Program.Edition))
                .Where(f => f.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName;
        }

        private static string SetupFolder() => Path.GetDirectoryName(typeof(Campaigns).Assembly.Location);

        /// <summary>Whether this package was made here or is already in: then setup doesn't offer it at every start.</summary>
        private static bool IsKnown(string zip, SetupPaths paths)
        {
            try
            {
                return File.Exists(paths.KnownPackages) && File.ReadAllLines(paths.KnownPackages).Contains(Checksum(zip));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Reading " + paths.KnownPackages + " failed: " + ex.Message);
                return false;
            }
        }

        private static void Remember(string zip, SetupPaths paths)
        {
            try
            {
                if (IsKnown(zip, paths)) return;
                Directory.CreateDirectory(paths.DataDir);
                File.AppendAllText(paths.KnownPackages, Checksum(zip) + Environment.NewLine);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Ui.Log("Writing " + paths.KnownPackages + " failed: " + ex.Message);
            }
        }

        private static string Checksum(string file)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) return FileManifest.Sha256(stream);
        }
    }
}
