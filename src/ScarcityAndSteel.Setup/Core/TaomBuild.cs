using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>One file of TAOM: where it goes in the game's folder, and what it has to be.</summary>
    public sealed class TaomFile
    {
        public TaomFile(string path, long size, string sha256)
        {
            Path = path;
            Size = size;
            Sha256 = sha256;
        }

        /// <summary>"Modules/TAOM/SubModule.xml", as TAOM's makers list it.</summary>
        public string Path { get; }

        public long Size { get; }
        public string Sha256 { get; }

        public string Module => Path.Split('/')[1];

        /// <summary>The file that makes a folder a module for the game. It is put there last.</summary>
        public bool IsModuleFile => Path.Split('/').Length == 3 && Path.EndsWith("/SubModule.xml", StringComparison.OrdinalIgnoreCase);

        /// <summary>Part of a map's shader cache, which the game goes on writing for the graphics card it runs on.</summary>
        public bool IsShaderCache => Path.IndexOf("/ShaderCache/", StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>The source of one of TAOM's own shaders, which the game builds when it first needs it.</summary>
        public bool IsShaderSource => Path.EndsWith(".rs", StringComparison.OrdinalIgnoreCase) || Path.EndsWith(".rsh", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A public build of TAOM, as its makers' server lists it: every file with its size and SHA-256. Only the files of the
    /// modules setup starts the game with count. The list has a few more, which setup leaves alone: DualWield, and empty
    /// stand-ins for libraries that TAOM has built in. The game would take a stand-in before the library itself from the
    /// Steam Workshop, and other mods would miss theirs.
    /// </summary>
    public sealed class TaomBuild
    {
        private static readonly string[] Devices = { "CON", "PRN", "AUX", "NUL" };
        private const string NotInNames = "<>:\"|?*\\";

        private TaomBuild(string id, List<TaomFile> files)
        {
            Id = id;
            Files = files.Where(f => TaomPins.Modules.Contains(f.Module, StringComparer.OrdinalIgnoreCase)).ToList();
            var map = FileManifest.NewMap();
            foreach (var file in files)
            {
                if (map.ContainsKey(file.Path)) throw new FormatException("TAOM's file list has " + file.Path + " twice.");
                map[file.Path] = file.Sha256;
            }
            Fingerprint = FileManifest.Sha256(Encoding.UTF8.GetBytes(FileManifest.Format(map)));
        }

        /// <summary>Its makers' own name for the build: the time it was published ("2026-12-15-232246").</summary>
        public string Id { get; }

        public IReadOnlyList<TaomFile> Files { get; }

        /// <summary>One checksum over all paths and checksums of the list: two builds with the same one are the same.</summary>
        public string Fingerprint { get; }

        public long Bytes => Files.Sum(f => f.Size);

        /// <summary>"15 December 2026", or the build's name when it doesn't start with a date.</summary>
        public string Published => Id.Length >= 10 && DateTime.TryParseExact(Id.Substring(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var day)
            ? day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)
            : Id;

        /// <summary>Reads the list as the server sends it. Throws <see cref="FormatException"/> for anything but a list of TAOM's files.</summary>
        public static TaomBuild Parse(byte[] json)
        {
            var list = Read<ListJson>(json);
            if (string.IsNullOrEmpty(list.Version) || list.Files == null || list.Files.Count == 0) throw new FormatException("This isn't TAOM's file list.");
            var files = new List<TaomFile>(list.Files.Count);
            foreach (var file in list.Files)
            {
                if (!IsModulePath(file.Path)) throw new FormatException("TAOM's file list has a path setup doesn't accept: " + file.Path);
                if (file.Size < 0 || file.Sha256 == null || file.Sha256.Length != 64 || !file.Sha256.All(Uri.IsHexDigit))
                    throw new FormatException("TAOM's file list has no size or checksum for " + file.Path + ".");
                files.Add(new TaomFile(file.Path, file.Size, file.Sha256.ToLowerInvariant()));
            }
            var build = new TaomBuild(list.Version, files);
            return build.Files.Count > 0 ? build : throw new FormatException("This list has none of TAOM's files.");
        }

        /// <summary>
        /// Why this setup can't play the build, as the end of a sentence ("... v2.1.0, "); null when it can. What its makers
        /// change in it one day may need another Bannerlord or other modules than this setup starts.
        /// </summary>
        /// <param name="main">What the build's own SubModule.xml of <see cref="TaomPins.MainId"/> says.</param>
        public string WhyNot(ModuleInfo main)
        {
            if (!ModuleFiles.IsFor(main.MadeFor, Pins.GameVersion)) return "which is made for Bannerlord " + main.MadeFor.Replace(".*", string.Empty);
            var gone = TaomPins.Modules.Where(id => !Files.Any(f => f.IsModuleFile && f.Module.Equals(id, StringComparison.OrdinalIgnoreCase))).ToList();
            if (gone.Count > 0) return "which has no " + string.Join(", ", gone) + " any more";
            var more = main.Needs.Except(TaomPins.LoadOrder, StringComparer.OrdinalIgnoreCase).ToList();
            return more.Count > 0 ? "which needs " + string.Join(", ", more) + " too" : null;
        }

        /// <summary>A path inside a module's folder, in names Windows takes as they are.</summary>
        public static bool IsModulePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Any(c => c < ' ' || NotInNames.IndexOf(c) >= 0)) return false;
            string[] parts = path.Split('/');
            return parts.Length >= 3 && parts[0] == "Modules" &&
                   parts.All(p => p.Length > 0 && !p.EndsWith(".", StringComparison.Ordinal) && !p.EndsWith(" ", StringComparison.Ordinal) && !IsDevice(p));
        }

        /// <summary>CON, NUL, COM1 and the like, which Windows takes for devices even with an ending.</summary>
        private static bool IsDevice(string name)
        {
            string stem = name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            return Devices.Contains(stem) || stem.Length == 4 && char.IsDigit(stem[3]) &&
                   (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal));
        }

        /// <summary>The question for the download addresses of these files.</summary>
        public static byte[] AskForAddresses(IEnumerable<TaomFile> files)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(QuestionJson)).WriteObject(stream, new QuestionJson { FilePaths = files.Select(f => f.Path).ToList() });
                return stream.ToArray();
            }
        }

        /// <summary>The answer: an address for each path. They are good for a quarter of an hour.</summary>
        public static Dictionary<string, string> ParseAddresses(byte[] json)
        {
            var map = FileManifest.NewMap();
            foreach (var address in Read<AnswerJson>(json).Urls ?? new List<AddressJson>())
            {
                if (address.FilePath != null && address.Url != null) map[address.FilePath] = address.Url;
            }
            return map;
        }

        private static T Read<T>(byte[] json) where T : class
        {
            try
            {
                using (var stream = new MemoryStream(json, false))
                {
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream) ?? throw new FormatException("TAOM's server answered nothing.");
                }
            }
            catch (SerializationException ex)
            {
                throw new FormatException("TAOM's server answered in a way setup doesn't know.", ex);
            }
        }

        [DataContract]
        internal sealed class ListJson
        {
            [DataMember(Name = "version")] public string Version { get; set; }
            [DataMember(Name = "files")] public List<FileJson> Files { get; set; }
        }

        [DataContract]
        internal sealed class FileJson
        {
            [DataMember(Name = "path")] public string Path { get; set; }
            [DataMember(Name = "size")] public long Size { get; set; }
            [DataMember(Name = "sha256")] public string Sha256 { get; set; }
        }

        [DataContract]
        internal sealed class QuestionJson
        {
            [DataMember(Name = "filePaths")] public List<string> FilePaths { get; set; }
        }

        [DataContract]
        internal sealed class AnswerJson
        {
            [DataMember(Name = "urls")] public List<AddressJson> Urls { get; set; }
        }

        [DataContract]
        internal sealed class AddressJson
        {
            [DataMember(Name = "filePath")] public string FilePath { get; set; }
            [DataMember(Name = "url")] public string Url { get; set; }
        }
    }
}
