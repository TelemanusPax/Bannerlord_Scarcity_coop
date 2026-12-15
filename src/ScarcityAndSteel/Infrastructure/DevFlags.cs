using System;
using System.Globalization;
using System.Linq;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Developer command-line flags, read once. Players never pass them; the autotest script (tools/autotest.ps1) does.
    /// </summary>
    public static class DevFlags
    {
        private static readonly string[] Args = ReadArgs();

        /// <summary>The autotest harness is running (/sns_autotest).</summary>
        public static readonly bool Autotest = Has("/sns_autotest");

        /// <summary>
        /// Autotest baseline (/sns_autotest_vanilla, only with /sns_autotest): the mod loads none of its features or
        /// patches except the test harness and the performance diagnostics, so a run measures the game on its own
        /// (DECISIONS PF1, LAG.md).
        /// </summary>
        public static readonly bool Vanilla = Autotest && Has("/sns_autotest_vanilla");

        public static bool Has(string flag) => Args.Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

        public static string Value(string prefix)
        {
            foreach (var a in Args)
            {
                if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && a.Length > prefix.Length)
                    return a.Substring(prefix.Length).Trim('"');
            }

            return null;
        }

        public static int Int(string prefix, int fallback)
        {
            var text = Value(prefix);
            return text != null && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : fallback;
        }

        private static string[] ReadArgs()
        {
            try
            {
                return Environment.GetCommandLineArgs() ?? new string[0];
            }
            catch
            {
                return new string[0];
            }
        }
    }
}
