using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>
    /// When the server window that a host's game started closes itself (DECISIONS CO36). It stays open while that game
    /// runs, and while anybody is connected, so a friend can play on after the host has left. With the host's game gone and
    /// nobody connected it closes: soon when the host quit and was the last to leave, after a longer wait when the host's
    /// game crashed or somebody else was the last to go, since they may be on their way back.
    /// Times are seconds on any clock that only moves forward.
    /// </summary>
    public sealed class ServerCloseRule
    {
        /// <summary>How long the server waits after the host quit as the last player.</summary>
        public const double QuitWaitSeconds = 30;

        /// <summary>
        /// A connection that ends this soon after the host's game is the host's own: Coop notices a game that vanished
        /// without saying goodbye after 60 seconds.
        /// </summary>
        public const double SameLeavingSeconds = 90;

        /// <summary>How many saves made on closing are kept before the oldest is replaced.</summary>
        public const int KeptSaves = 3;

        /// <summary>The argument with which the host's game tells the server its own process id.</summary>
        public const string OwnerArgument = "/coopowner";

        private double? _hostGoneAt;
        private double? _lastConnectedAt;
        private bool _hostQuit;

        /// <summary>Somebody played on this server, so there may be progress to save.</summary>
        public bool EverConnected { get; private set; }

        /// <summary>
        /// Takes in how things stand and returns the seconds left until the server should close (0 = now), or null while
        /// it stays open.
        /// </summary>
        public double? Update(double now, bool hostRuns, bool hostQuit, bool anyoneConnected, double waitSeconds)
        {
            if (anyoneConnected)
            {
                EverConnected = true;
                _lastConnectedAt = now;
            }

            if (hostRuns)
            {
                _hostGoneAt = null;
                return null;
            }

            if (_hostGoneAt == null)
            {
                _hostGoneAt = now;
                _hostQuit = hostQuit;
            }

            if (anyoneConnected) return null;
            var hostLeftLast = _hostQuit && (_lastConnectedAt == null || _lastConnectedAt.Value <= _hostGoneAt.Value + SameLeavingSeconds);
            var emptySince = Math.Max(_hostGoneAt.Value, _lastConnectedAt ?? _hostGoneAt.Value);
            var wait = hostLeftLast ? Math.Min(QuitWaitSeconds, waitSeconds) : waitSeconds;
            return Math.Max(0, emptySince + wait - now);
        }

        /// <summary>
        /// Windows' exit code of the host's game says it was quit, not that it crashed. Bannerlord ends with -1 when it is
        /// quit from its menu (seen in every test run on v1.5.7); 0 is the usual code for it.
        /// </summary>
        public static bool IsQuit(int exitCode) => exitCode == 0 || exitCode == -1;

        /// <summary>The process id of the host's game from the server's command line, or 0: nobody's game started this server.</summary>
        public static int OwnerProcessId(IReadOnlyList<string> arguments)
        {
            for (var i = 0; arguments != null && i + 1 < arguments.Count; i++)
            {
                if (!string.Equals(arguments[i], OwnerArgument, StringComparison.OrdinalIgnoreCase)) continue;
                return int.TryParse(arguments[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;
            }

            return 0;
        }

        /// <summary>
        /// The name to save under: the first unused of prefix1, 2, 3, then the oldest, so a save of the player's own is never
        /// replaced. <paramref name="existing"/>: the saves there are, with the time each was made.
        /// </summary>
        public static string SaveName(string prefix, IReadOnlyDictionary<string, DateTime> existing)
        {
            string oldest = null;
            var oldestTime = DateTime.MaxValue;
            for (var i = 1; i <= KeptSaves; i++)
            {
                var name = prefix + i.ToString(CultureInfo.InvariantCulture);
                if (existing == null || !existing.TryGetValue(name, out var made)) return name;
                if (oldest != null && made >= oldestTime) continue;
                oldest = name;
                oldestTime = made;
            }

            return oldest;
        }
    }
}
