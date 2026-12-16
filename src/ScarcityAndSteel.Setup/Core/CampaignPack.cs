using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>One file of a campaign package.</summary>
    public sealed class PackedFile
    {
        /// <summary>Its path inside the game's folder in Documents, with forward slashes ("Game Saves/name.sav").</summary>
        public string Path { get; set; }

        public string Sha256 { get; set; }

        /// <summary>When it was last written on the PC it comes from.</summary>
        public DateTime Written { get; set; }
    }

    /// <summary>What a package holds, after every file in it was checked.</summary>
    public sealed class CampaignPackage
    {
        public string SaveName { get; set; }
        public List<PackedFile> Files { get; } = new List<PackedFile>();

        public PackedFile Save => Files.First(f => f.Path.EndsWith(CampaignPack.SaveType, StringComparison.OrdinalIgnoreCase));

        /// <summary>The settings in it say which edition's campaign it is; without any it fits this one.</summary>
        public bool Fits(SetupEdition edition)
        {
            var settings = Files.Select(f => f.Path).Where(CampaignPack.IsSettings).ToList();
            return settings.Count == 0 || settings.Contains(CampaignPack.SettingsPath(edition));
        }
    }

    public enum PlannedChange
    {
        /// <summary>This PC has no such file yet.</summary>
        New,

        /// <summary>This PC already has the same file.</summary>
        Same,

        /// <summary>This PC has another file of that name.</summary>
        Replace,
    }

    /// <summary>What putting a packed file on this PC would do.</summary>
    public sealed class PlannedFile
    {
        public PackedFile File { get; set; }
        public string Target { get; set; }
        public PlannedChange Change { get; set; }

        /// <summary>When this PC's own file was last written, if there is one.</summary>
        public DateTime? Existing { get; set; }

        /// <summary>This PC's file was written after the packed one, so the packed one may be a step back.</summary>
        public bool IsNewerHere => Change == PlannedChange.Replace && Existing > File.Written.AddSeconds(5);
    }

    /// <summary>A campaign on this PC that can be moved: a save with Coop's session file beside it.</summary>
    public sealed class CoopSave
    {
        public string Name { get; set; }
        public DateTime Written { get; set; }
    }

    /// <summary>
    /// Moves a campaign to another host's PC as one zip. It holds the save, Coop's session file of the same name (which
    /// says who plays which hero: without it everyone has to create a new one) and the settings the campaign runs with.
    /// Only files on that list go in, and only they are accepted on the way out, each with the checksum written on the
    /// first PC. Nothing in a package is a program.
    /// </summary>
    public static class CampaignPack
    {
        public static string FileName(SetupEdition edition) => edition.CampaignZip + ".zip";

        /// <summary>Finds the package on the other PC, also when a browser or Windows added " (1)" to its name.</summary>
        public static string FilePattern(SetupEdition edition) => edition.CampaignZip + "*.zip";

        public const string SaveType = ".sav";
        private const string SessionType = ".json";
        private const string SavesFolder = "Game Saves";
        private const string ModFolder = "Configs/ScarcityAndSteel";
        private const string GroupsFolder = ModFolder + "/ControlGroups";
        private const string GroupsType = ".txt";
        private const string CoopSettingsFile = "CoopData/mod-config.json";

        private const string TextEntry = "campaign.txt";
        private const string ChecksumEntry = "files.sha256";

        private const int MaxEntries = 1000;
        private const long MaxSaveSize = 1024L * 1024 * 1024;
        private const long MaxTextSize = 16L * 1024 * 1024;

        /// <summary>The mod's settings file of an edition, as a package names it.</summary>
        internal static string SettingsPath(SetupEdition edition) => ModFolder + "/" + edition.SettingsFile;

        internal static bool IsSettings(string path) =>
            path == SettingsPath(SetupEdition.Calradia) || path == SettingsPath(SetupEdition.MiddleEarth);

        /// <summary>This edition's co-op campaigns in the game's Documents folder, the newest first.</summary>
        public static List<CoopSave> CoopSaves(string documents, SetupEdition edition)
        {
            string folder = Path.Combine(documents, SavesFolder);
            if (!Directory.Exists(folder)) return new List<CoopSave>();
            return Directory.GetFiles(folder, "*" + SaveType)
                .Where(f => f.EndsWith(SaveType, StringComparison.OrdinalIgnoreCase) && File.Exists(Path.ChangeExtension(f, SessionType)) &&
                            SaveHeader.BelongsTo(f, edition))
                .Select(f => new CoopSave { Name = Path.GetFileNameWithoutExtension(f), Written = File.GetLastWriteTime(f) })
                .OrderByDescending(s => s.Written)
                .ToList();
        }

        /// <summary>Writes the package for a campaign and returns what went in. The caller keeps the game closed meanwhile.</summary>
        public static List<string> Write(Stream output, string documents, string saveName, string madeBy, SetupEdition edition)
        {
            var paths = new List<string> { SavesFolder + "/" + saveName + SaveType, SavesFolder + "/" + saveName + SessionType };
            foreach (var path in paths)
            {
                if (!IsAllowed(path)) throw new InvalidDataException("\"" + saveName + "\" isn't a name setup can pack.");
                if (!File.Exists(Target(documents, path))) throw new FileNotFoundException("There is no " + Target(documents, path) + ".");
            }

            if (File.Exists(Target(documents, SettingsPath(edition)))) paths.Add(SettingsPath(edition));
            if (File.Exists(Target(documents, CoopSettingsFile))) paths.Add(CoopSettingsFile);
            string groups = Target(documents, GroupsFolder);
            if (Directory.Exists(groups))
            {
                paths.AddRange(Directory.GetFiles(groups).Select(f => GroupsFolder + "/" + Path.GetFileName(f)).Where(IsAllowed)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase));
            }

            var checksums = FileManifest.NewMap();
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                foreach (var path in paths)
                {
                    string source = Target(documents, path);
                    var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
                    entry.LastWriteTime = new DateTimeOffset(File.GetLastWriteTime(source));
                    using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        checksums[path] = FileManifest.Sha256(input);
                        input.Position = 0;
                        using (var target = entry.Open()) input.CopyTo(target);
                    }
                }

                WriteText(zip, ChecksumEntry, FileManifest.Format(checksums));
                WriteText(zip, TextEntry, Text(saveName, madeBy, paths, edition));
            }

            return paths;
        }

        /// <summary>
        /// Checks a package without putting anything on this PC. Throws <see cref="InvalidDataException"/> with the reason
        /// when it is damaged or holds anything that doesn't belong in one.
        /// </summary>
        public static CampaignPackage Read(Stream input)
        {
            var package = new CampaignPackage();
            using (var zip = Open(input))
            {
                if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("It holds too many files.");
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, string> checksums = null;
                foreach (var entry in zip.Entries)
                {
                    if (!seen.Add(entry.FullName)) throw new InvalidDataException("It holds \"" + entry.FullName + "\" twice.");
                    if (entry.FullName == TextEntry) continue;
                    if (entry.FullName == ChecksumEntry)
                    {
                        checksums = ReadChecksums(entry);
                        continue;
                    }

                    if (!IsAllowed(entry.FullName))
                        throw new InvalidDataException("It holds \"" + entry.FullName + "\", which doesn't belong in a campaign package.");
                    package.Files.Add(new PackedFile { Path = entry.FullName, Written = entry.LastWriteTime.LocalDateTime });
                }

                if (checksums == null || checksums.Count != package.Files.Count)
                    throw new InvalidDataException("It is incomplete or wasn't made by this setup.");
                foreach (var file in package.Files)
                {
                    file.Sha256 = CopyChecked(zip.GetEntry(file.Path), Stream.Null);
                    if (!checksums.TryGetValue(file.Path, out var expected) || !Same(expected, file.Sha256))
                        throw new InvalidDataException("\"" + file.Path + "\" in it is damaged.");
                }
            }

            var saves = package.Files.Where(f => f.Path.StartsWith(SavesFolder + "/", StringComparison.Ordinal)).ToList();
            var save = saves.SingleOrDefaultOf(SaveType);
            var session = saves.SingleOrDefaultOf(SessionType);
            package.SaveName = save == null ? null : Path.GetFileNameWithoutExtension(save.Path);
            if (save == null || session == null || saves.Count != 2 ||
                !string.Equals(package.SaveName, Path.GetFileNameWithoutExtension(session.Path), StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("It doesn't hold one save with Coop's file for it.");
            }

            return package;
        }

        /// <summary>What putting the package into the game's Documents folder would do, file by file.</summary>
        public static List<PlannedFile> Plan(CampaignPackage package, string documents)
        {
            var plan = new List<PlannedFile>();
            foreach (var file in package.Files)
            {
                var planned = new PlannedFile { File = file, Target = Target(documents, file.Path) };
                if (File.Exists(planned.Target))
                {
                    planned.Existing = File.GetLastWriteTime(planned.Target);
                    using (var existing = new FileStream(planned.Target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        planned.Change = Same(FileManifest.Sha256(existing), file.Sha256) ? PlannedChange.Same : PlannedChange.Replace;
                }

                plan.Add(planned);
            }

            return plan;
        }

        /// <summary>
        /// Puts the planned files in place. Files it replaces are copied to the backup folder first, and everything is
        /// unpacked and checked beside its place before the first file changes.
        /// </summary>
        public static void Apply(Stream input, IEnumerable<PlannedFile> plan, string backupFolder)
        {
            var work = plan.Where(p => p.Change != PlannedChange.Same).ToList();
            foreach (var planned in work.Where(p => p.Change == PlannedChange.Replace))
            {
                string backup = Target(backupFolder, planned.File.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Copy(planned.Target, backup, false);
            }

            try
            {
                using (var zip = Open(input))
                {
                    foreach (var planned in work)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(planned.Target));
                        string checksum;
                        using (var output = new FileStream(Unpacked(planned), FileMode.Create, FileAccess.Write, FileShare.None))
                            checksum = CopyChecked(zip.GetEntry(planned.File.Path), output);
                        if (!Same(checksum, planned.File.Sha256))
                            throw new InvalidDataException("\"" + planned.File.Path + "\" changed while setup was reading the package.");
                        File.SetLastWriteTime(Unpacked(planned), planned.File.Written);
                    }
                }

                foreach (var planned in work)
                {
                    if (File.Exists(planned.Target))
                    {
                        File.SetAttributes(planned.Target, FileAttributes.Normal);
                        File.Delete(planned.Target);
                    }

                    File.Move(Unpacked(planned), planned.Target);
                }
            }
            finally
            {
                foreach (var planned in work.Where(p => File.Exists(Unpacked(p)))) File.Delete(Unpacked(planned));
            }
        }

        /// <summary>True for the files a package may hold. Anything else makes setup refuse the whole package.</summary>
        public static bool IsAllowed(string path)
        {
            if (IsSettings(path) || path == CoopSettingsFile) return true;
            int slash = path.LastIndexOf('/');
            if (slash <= 0) return false;
            string folder = path.Substring(0, slash);
            string file = path.Substring(slash + 1);
            if (!IsPlainFileName(file)) return false;
            string type = Path.GetExtension(file);
            if (folder == SavesFolder)
                return string.Equals(type, SaveType, StringComparison.OrdinalIgnoreCase) || string.Equals(type, SessionType, StringComparison.OrdinalIgnoreCase);
            return folder == GroupsFolder && string.Equals(type, GroupsType, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>A file name that names one file in its own folder on Windows: no path, no drive, no device such as NUL.</summary>
        private static bool IsPlainFileName(string name)
        {
            if (name.Length == 0 || name.Length > 200 || name[0] == ' ' || name[0] == '.') return false;
            if (name.Any(c => c < ' ' || "\\/:*?\"<>|".IndexOf(c) >= 0)) return false;
            string stem = name.Substring(0, name.IndexOf('.') < 0 ? name.Length : name.IndexOf('.')).TrimEnd(' ').ToUpperInvariant();
            if (name[name.Length - 1] == '.' || name[name.Length - 1] == ' ' || stem.Length == 0) return false;
            bool numbered = stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal));
            return !numbered && !new[] { "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$" }.Contains(stem);
        }

        private static string Target(string root, string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

        private static string Unpacked(PlannedFile planned) => planned.Target + ".sns-new";

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static PackedFile SingleOrDefaultOf(this List<PackedFile> files, string type)
        {
            var matches = files.Where(f => f.Path.EndsWith(type, StringComparison.OrdinalIgnoreCase)).ToList();
            return matches.Count == 1 ? matches[0] : null;
        }

        private static ZipArchive Open(Stream input)
        {
            try
            {
                input.Position = 0;
                return new ZipArchive(input, ZipArchiveMode.Read, true);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException("It isn't a complete zip file.", ex);
            }
        }

        private static Dictionary<string, string> ReadChecksums(ZipArchiveEntry entry)
        {
            using (var text = new MemoryStream())
            {
                CopyChecked(entry, text);
                try
                {
                    return FileManifest.Parse(Encoding.UTF8.GetString(text.ToArray()));
                }
                catch (FormatException ex)
                {
                    throw new InvalidDataException("Its list of checksums is damaged.", ex);
                }
            }
        }

        /// <summary>Copies an entry and returns its SHA-256. Counts the bytes itself: a zip can lie about its sizes.</summary>
        private static string CopyChecked(ZipArchiveEntry entry, Stream output)
        {
            long limit = entry.FullName.StartsWith(SavesFolder + "/", StringComparison.Ordinal) ? MaxSaveSize : MaxTextSize;
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var input = entry.Open())
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > limit) throw new InvalidDataException("\"" + entry.FullName + "\" in it is far larger than it should be.");
                    sha.TransformBlock(buffer, 0, read, null, 0);
                    output.Write(buffer, 0, read);
                }

                sha.TransformFinalBlock(buffer, 0, 0);
                return string.Concat(sha.Hash.Select(b => b.ToString("x2")));
            }
        }

        private static void WriteText(ZipArchive zip, string name, string text)
        {
            using (var writer = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                writer.Write(text);
        }

        private static string Text(string saveName, string madeBy, IEnumerable<string> paths, SetupEdition edition)
        {
            var lines = new List<string>
            {
                "A co-op campaign of " + edition.Title + ": " + saveName,
                "Made by " + madeBy + ".",
                string.Empty,
                "To play it on another PC, put this zip in the same folder as " + edition.ExeName + " there and start the setup.",
                "It copies these files into Documents\\Mount and Blade II Bannerlord and keeps a copy of any file it replaces:",
                string.Empty,
            };
            lines.AddRange(paths.Select(p => "  " + p));
            lines.Add(string.Empty);
            lines.Add("Coop's .json file names the campaign's players and their Steam accounts, so keep this zip to yourself.");
            return string.Join("\r\n", lines) + "\r\n";
        }
    }
}
