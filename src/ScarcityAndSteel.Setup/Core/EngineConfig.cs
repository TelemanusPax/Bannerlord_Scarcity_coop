using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ScarcityAndSteel.Setup.Core
{
    /// <summary>The game's graphics settings file (Documents\...\Configs\engine_config.txt): one "name = value" per line.</summary>
    public static class EngineConfig
    {
        public const string RelativePath = "Configs\\engine_config.txt";

        /// <summary>The whole number a setting has, or null when the file doesn't say.</summary>
        public static int? Read(string text, string key)
        {
            var match = Line(key).Match(text ?? string.Empty);
            return match.Success && int.TryParse(match.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
                ? value
                : (int?)null;
        }

        /// <summary>The text with this one setting changed and everything else as it was; the same text when it has no such line.</summary>
        public static string With(string text, string key, int value)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            return Line(key).Replace(text, m => m.Groups[1].Value + value.ToString(CultureInfo.InvariantCulture), 1);
        }

        private static Regex Line(string key) =>
            new Regex("^([ \\t]*" + Regex.Escape(key) + "[ \\t]*=[ \\t]*)(-?[0-9]+)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
    }
}
