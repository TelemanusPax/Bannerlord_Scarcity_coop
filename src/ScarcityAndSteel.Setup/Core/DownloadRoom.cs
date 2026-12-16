using System;
using System.Collections.Generic;
using System.Linq;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>A file to download: its size, what an earlier run already got of it, and the size of the file it replaces.</summary>
    public struct FileToGet
    {
        public FileToGet(long size, long arrived, long replaces)
        {
            Size = size;
            Arrived = arrived;
            Replaces = replaces;
        }

        public long Size { get; }
        public long Arrived { get; }
        public long Replaces { get; }
    }

    /// <summary>How much free space a download of many files needs.</summary>
    public static class DownloadRoom
    {
        /// <summary>
        /// The most these files take beyond what is there, when so many arrive at once: a file that is replaced stays until
        /// its successor is whole.
        /// </summary>
        public static long Needed(IReadOnlyCollection<FileToGet> files, int atOnce)
        {
            long more = files.Sum(f => More(f) - Math.Min(f.Arrived, More(f)));
            long twice = files.Select(f => Math.Min(f.Size, f.Replaces)).OrderByDescending(s => s).Take(atOnce).Sum();
            return more + twice;
        }

        private static long More(FileToGet file) => Math.Max(0, file.Size - file.Replaces);
    }
}
