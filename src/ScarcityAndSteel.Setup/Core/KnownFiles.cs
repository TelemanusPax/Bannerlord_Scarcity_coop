using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>
    /// The checksums setup worked out for files earlier, each with the size and the time the file had then. While both are the
    /// same, so is the file. With this setup reads TAOM's 26 GB once at most, not at every start, and still compares each file
    /// by its checksum when TAOM's makers publish another build.
    /// </summary>
    public sealed class KnownFiles
    {
        private const string CompleteMark = "complete ";

        private readonly Dictionary<string, Known> _files = new Dictionary<string, Known>(StringComparer.OrdinalIgnoreCase);

        private struct Known
        {
            public string Sha256;
            public long Size;
            public long Time;
        }

        /// <summary>
        /// The versions of TAOM's modules when setup last found every file as its makers have it. In one build they need not be
        /// the same for all modules, and without the server only this tells such a build from half of an update.
        /// </summary>
        public string Complete { get; set; }

        /// <summary>The checksum of this file, or null when setup hasn't read it as it is now.</summary>
        public string ChecksumOf(string path, long size, DateTime written)
            => _files.TryGetValue(path, out var known) && known.Size == size && known.Time == written.ToUniversalTime().Ticks ? known.Sha256 : null;

        public void Set(string path, long size, DateTime written, string sha256)
            => _files[path] = new Known { Sha256 = sha256, Size = size, Time = written.ToUniversalTime().Ticks };

        public void Remove(string path) => _files.Remove(path);

        /// <summary>"sha256 size time path" lines, after one for <see cref="Complete"/>. One that isn't like that is left out, and setup reads its file again.</summary>
        public static KnownFiles Parse(string text)
        {
            var files = new KnownFiles();
            foreach (var line in (text ?? string.Empty).Split('\n'))
            {
                if (line.StartsWith(CompleteMark, StringComparison.Ordinal)) files.Complete = line.Substring(CompleteMark.Length).TrimEnd('\r');
                string[] parts = line.TrimEnd('\r').Split(new[] { ' ' }, 4);
                if (parts.Length != 4 || parts[0].Length != 64 || !parts[0].All(Uri.IsHexDigit) || parts[3].Length == 0 ||
                    !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long size) ||
                    !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long time)) continue;
                files._files[parts[3]] = new Known { Sha256 = parts[0].ToLowerInvariant(), Size = size, Time = time };
            }
            return files;
        }

        public string Format()
        {
            var text = new StringBuilder();
            if (!string.IsNullOrEmpty(Complete)) text.Append(CompleteMark).Append(Complete).Append('\n');
            foreach (var pair in _files.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                text.Append(pair.Value.Sha256).Append(' ').Append(pair.Value.Size.ToString(CultureInfo.InvariantCulture)).Append(' ')
                    .Append(pair.Value.Time.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(pair.Key).Append('\n');
            }
            return text.ToString();
        }
    }
}
