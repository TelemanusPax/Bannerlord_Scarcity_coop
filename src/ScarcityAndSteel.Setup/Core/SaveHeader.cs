using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>
    /// The first part of a Bannerlord save: the length of a text, then that text, which describes the campaign and names
    /// the modules it was played with. The game's own list of saves reads the same part.
    /// </summary>
    public static class SaveHeader
    {
        private const int LongestText = 4 * 1024 * 1024;

        private static readonly Regex ModulesEntry = new Regex("\"Modules\"\\s*:\\s*\"([^\"]*)\"");

        /// <summary>The ids of the modules a campaign was saved with, or null when the file doesn't say.</summary>
        public static string[] Modules(Stream save)
        {
            var reader = new BinaryReader(save, Encoding.UTF8);
            try
            {
                int length = reader.ReadInt32();
                if (length <= 0 || length > LongestText) return null;
                byte[] text = reader.ReadBytes(length);
                if (text.Length != length) return null;
                var match = ModulesEntry.Match(Encoding.UTF8.GetString(text));
                return match.Success ? match.Groups[1].Value.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries) : null;
            }
            catch (EndOfStreamException)
            {
                return null;
            }
        }

        /// <summary>
        /// Whether a campaign belongs to this edition: one saved with TAOM to Middle-earth, any other to Calradia. A save that
        /// doesn't say belongs to every edition, so it isn't hidden from the player.
        /// </summary>
        public static bool BelongsTo(string file, SetupEdition edition)
        {
            string[] modules;
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) modules = Modules(stream);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return true;
            }

            return modules == null || (Array.IndexOf(modules, TaomPins.MainId) >= 0) == edition.NeedsTaom;
        }
    }
}
