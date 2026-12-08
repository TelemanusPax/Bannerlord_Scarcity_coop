using System;
using System.Reflection;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Where this process sits in a Bannerlord Coop session.
    ///
    ///  * local  – Coop is not active: ordinary single-player. This process is the authority.
    ///  * server – Coop's server process (listen host launched with /server, or the dedicated server). It runs the
    ///             campaign simulation and is the authority. It has no player hero and usually no UI.
    ///  * client – every player's game while Coop is active. Coop disables most campaign simulation here and
    ///             replicates the server's changes; never mutate campaign state from a client.
    ///
    /// Models and mission logic run on every machine and must be deterministic (same inputs => same outputs).
    /// </summary>
    public static class NetworkRole
    {
        private static bool _coopActive;
        private static bool _serverArg;
        private static Func<bool> _coopIsServer;

        /// <summary>True when the Coop module is enabled in this process.</summary>
        public static bool CoopActive => _coopActive;

        public static bool IsCoopServer
        {
            get
            {
                if (!_coopActive) return false;
                var getter = _coopIsServer;
                if (getter != null)
                {
                    try
                    {
                        return getter();
                    }
                    catch
                    {
                        // fall back to the command line below
                    }
                }

                return _serverArg;
            }
        }

        public static bool IsCoopClient => _coopActive && !IsCoopServer;

        /// <summary>True where campaign state may be changed: single-player or the Coop server.</summary>
        public static bool IsAuthority => !IsCoopClient;

        /// <summary>True where a human player (and UI) exists: single-player or a Coop client.</summary>
        public static bool HasLocalPlayer => !IsCoopServer;

        public static string Name => !_coopActive ? "local" : IsCoopServer ? "server" : "client";

        /// <summary>Re-detects Coop. Called at module load, at the main menu and at every game start.</summary>
        public static void Refresh()
        {
            _serverArg = HasArg("/server");
            _coopActive = DetectCoop();
            if (_coopActive && _coopIsServer == null) _coopIsServer = FindCoopIsServer();
        }

        private static bool HasArg(string arg)
        {
            try
            {
                foreach (var a in Environment.GetCommandLineArgs())
                {
                    if (string.Equals(a, arg, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch
            {
                // ignored
            }

            return false;
        }

        private static bool DetectCoop()
        {
            try
            {
                foreach (var id in TaleWorlds.Engine.Utilities.GetModulesNames())
                {
                    if (string.Equals(id, "Coop", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch
            {
                // engine not ready (unit tests, tools): fall through to the assembly check
            }

            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name == "Coop") return true;
                }
            }
            catch
            {
                // ignored
            }

            return false;
        }

        /// <summary>
        /// Coop keeps its role in the static property Common.ModInformation.IsServer (Coop's own Common.dll).
        /// Read by reflection so this mod has no compile-time dependency on Coop.
        /// </summary>
        private static Func<bool> FindCoopIsServer()
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "Common") continue;
                    var type = asm.GetType("Common.ModInformation", false);
                    var prop = type?.GetProperty("IsServer", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                    var getter = prop?.GetGetMethod(true);
                    if (getter == null || getter.ReturnType != typeof(bool)) continue;
                    return (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), getter);
                }
            }
            catch
            {
                // ignored: command-line detection is used instead
            }

            return null;
        }
    }
}
