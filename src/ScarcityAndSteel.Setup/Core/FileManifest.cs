using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>How an installed folder differs from the files it should hold.</summary>
    public sealed class ManifestDiff
    {
        public List<string> Missing { get; } = new List<string>();
        public List<string> Changed { get; } = new List<string>();
        public List<string> Extra { get; } = new List<string>();

        /// <summary>
        /// True when the folder needs reinstalling: a file is missing or changed, or an extra assembly could load
        /// (left over from another version). Other extra files, such as notes, don't matter to the game.
        /// </summary>
        public bool NeedsReinstall =>
            Missing.Count > 0 || Changed.Count > 0 ||
            Extra.Any(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));

        public string Summary()
        {
            var parts = new List<string>();
            if (Missing.Count > 0) parts.Add(Missing.Count + " missing");
            if (Changed.Count > 0) parts.Add(Changed.Count + " changed");
            int extraDlls = Extra.Count(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
            if (extraDlls > 0) parts.Add(extraDlls + " extra DLL" + (extraDlls == 1 ? "" : "s"));
            return parts.Count == 0 ? "no differences" : string.Join(", ", parts);
        }
    }

    /// <summary>
    /// Lists of files with their SHA-256, keyed by the path inside the module folder ("bin/Win64_Shipping_Client/x.dll").
    /// Paths compare without case, as Windows does.
    /// </summary>
    public static class FileManifest
    {
        public static Dictionary<string, string> NewMap() => new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Reads "sha256  path" lines (the sha256sum format); # starts a comment line.</summary>
        public static Dictionary<string, string> Parse(string text)
        {
            var map = NewMap();
            foreach (var raw in (text ?? string.Empty).Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                int split = line.IndexOf("  ", StringComparison.Ordinal);
                if (split != 64) throw new FormatException("Not a manifest line: " + line);
                map[NormalizePath(line.Substring(66))] = line.Substring(0, 64).ToLowerInvariant();
            }
            return map;
        }

        public static string Format(IDictionary<string, string> map)
        {
            var sb = new StringBuilder();
            foreach (var pair in map.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append(pair.Value).Append("  ").Append(pair.Key).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Every file under the folder, without following links: a linked folder or file inside is skipped, so nothing
        /// outside the folder is read or changed through it, and a link back up the tree can't loop. A folder that is
        /// itself a link gives nothing.
        /// </summary>
        public static IEnumerable<string> FilesOf(string folder)
        {
            var start = new DirectoryInfo(folder);
            if (!start.Exists || (start.Attributes & FileAttributes.ReparsePoint) != 0) yield break;
            var pending = new Stack<DirectoryInfo>();
            pending.Push(start);
            while (pending.Count > 0)
            {
                foreach (var entry in pending.Pop().EnumerateFileSystemInfos())
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (entry is DirectoryInfo directory) pending.Push(directory);
                    else yield return entry.FullName;
                }
            }
        }

        /// <summary>Hashes every file under the folder (links inside are skipped), leaving out the setup's marker files.</summary>
        public static Dictionary<string, string> Compute(string folder)
        {
            var map = NewMap();
            if (!Directory.Exists(folder)) return map;
            string root = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
            foreach (var file in FilesOf(root))
            {
                string relative = NormalizePath(file.Substring(root.Length));
                if (IsMarker(relative)) continue;
                using (var stream = File.OpenRead(file))
                {
                    map[relative] = Sha256(stream);
                }
            }
            return map;
        }

        public static ManifestDiff Compare(IDictionary<string, string> expected, IDictionary<string, string> actual)
        {
            var diff = new ManifestDiff();
            foreach (var pair in expected.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (!actual.TryGetValue(pair.Key, out var hash)) diff.Missing.Add(pair.Key);
                else if (!string.Equals(hash, pair.Value, StringComparison.OrdinalIgnoreCase)) diff.Changed.Add(pair.Key);
            }
            foreach (var key in actual.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                if (!expected.ContainsKey(key) && !IsMarker(key)) diff.Extra.Add(key);
            }
            return diff;
        }

        public static string Sha256(Stream stream)
        {
            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(stream));
            }
        }

        public static string Sha256(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                return ToHex(sha.ComputeHash(data));
            }
        }

        public static string NormalizePath(string path) => path.Replace('\\', '/').TrimStart('/');

        /// <summary>True for the marker files the setup or tools\deploy.ps1 leave at the top of a module folder.</summary>
        public static bool IsMarker(string relativePath) =>
            Pins.MarkerFiles.Any(m => string.Equals(m, NormalizePath(relativePath), StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The dated backup folders (named yyyyMMdd-HHmmss) to delete so that only the newest ones stay. Anything else in
        /// the folder is left alone.
        /// </summary>
        public static List<string> OldBackups(IEnumerable<string> folderNames, int keep) =>
            folderNames.Where(n => n.Length == 15 && n[8] == '-' && n.Where((c, i) => i != 8).All(c => c >= '0' && c <= '9'))
                .OrderByDescending(n => n, StringComparer.Ordinal).Skip(keep).ToList();

        private static string ToHex(byte[] hash)
        {
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
