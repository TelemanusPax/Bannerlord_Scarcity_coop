using System;
using System.Linq.Expressions;
using System.Reflection;
using ScarcityAndSteel.Core.Coop;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Where this process sits in a Bannerlord Coop session (<see cref="SessionRoles.Decide"/>).
    ///
    ///  * local  – no co-op session: ordinary single-player, including a campaign played with Coop enabled but not
    ///             hosted or joined (the Sandbox save a host makes before choosing Host Co-op Sandbox). The authority.
    ///  * server – Coop's server process (listen host launched with /server, or the dedicated server). It runs the
    ///             campaign simulation and is the authority. It has no player hero and usually no UI.
    ///  * client – a player's game joined to a Coop session. Coop disables most campaign simulation here and
    ///             replicates the server's changes; never mutate campaign state from a client.
    ///
    /// A session is running while Coop's session container is active (GameInterface.ContainerProvider, set when Coop
    /// starts hosting or joining and cleared when the session ends). Once seen it holds until the next refresh (main
    /// menu, game start), so a session never turns local halfway. If this Coop build doesn't expose the container, a
    /// game with Coop enabled counts as a client, as before.
    ///
    /// Harmony applies the patch classes once, at module load, before anyone can host or join, so in a player's game the
    /// role is still local then. A patch's Prepare gate therefore asks <see cref="CoopEnabled"/> and never the role
    /// (CoopActive, IsCoopServer, IsCoopClient, IsAuthority, HasLocalPlayer); the patched code checks the role when it
    /// runs. A guard test (PatchGateTests) fails if a Prepare method reads the role.
    ///
    /// Models and mission logic run on every machine and must be deterministic (same inputs => same outputs).
    /// </summary>
    public static class NetworkRole
    {
        private static bool _coopEnabled;
        private static bool _serverArg;
        private static Func<bool> _coopIsServer;
        private static Func<bool> _coopSession;
        private static bool _sessionSeen;

        /// <summary>True when the Coop module is enabled in this process (with or without a co-op session).</summary>
        public static bool CoopEnabled => _coopEnabled;

        /// <summary>True while this process takes part in a Coop session: its server, or a client joined to one.</summary>
        public static bool CoopActive => Role != SessionRole.Local;

        public static bool IsCoopServer => Role == SessionRole.Server;

        public static bool IsCoopClient => Role == SessionRole.Client;

        /// <summary>True where campaign state may be changed: single-player or the Coop server.</summary>
        public static bool IsAuthority => !IsCoopClient;

        /// <summary>True where a human player (and UI) exists: single-player or a Coop client.</summary>
        public static bool HasLocalPlayer => !IsCoopServer;

        public static string Name => NameOf(Role);

        /// <summary>The role the log file is named after (<see cref="SessionRoles.LogRole"/>), fixed at module load.</summary>
        public static string LogName => NameOf(SessionRoles.LogRole(_coopEnabled, IsServerProcess()));

        private static string NameOf(SessionRole role)
            => role == SessionRole.Server ? "server" : role == SessionRole.Client ? "client" : "local";

        /// <summary>For logs: whether Coop is enabled and whether a session runs.</summary>
        public static string CoopState
            => !_coopEnabled ? "Coop not enabled" : CoopActive ? "Coop session" : "Coop enabled, no co-op session";

        private static SessionRole Role
            => _coopEnabled ? SessionRoles.Decide(true, IsServerProcess(), SessionRunning()) : SessionRole.Local;

        /// <summary>Re-detects Coop. Called at module load, at the main menu and at every game start.</summary>
        public static void Refresh()
        {
            _serverArg = HasArg("/server");
            _coopEnabled = DetectCoop();
            _sessionSeen = false;
            if (!_coopEnabled) return;
            if (_coopIsServer == null) _coopIsServer = FindCoopIsServer();
            if (_coopSession == null) _coopSession = FindCoopSession();
        }

        /// <summary>This process was started with /server: Coop's server process, known before any session runs.</summary>
        public static bool LaunchedAsServer => _serverArg;

        /// <summary>The /server argument, or Coop's own server flag (set when Coop starts hosting).</summary>
        private static bool IsServerProcess()
        {
            if (_serverArg) return true;
            var getter = _coopIsServer;
            if (getter == null) return false;
            try
            {
                return getter();
            }
            catch
            {
                return false;
            }
        }

        /// <summary>True while a Coop session runs, null when this Coop build doesn't tell.</summary>
        private static bool? SessionRunning()
        {
            if (_sessionSeen) return true;
            var probe = _coopSession;
            if (probe == null) return null;
            try
            {
                if (!probe()) return false;
                _sessionSeen = true;
                return true;
            }
            catch
            {
                return null;
            }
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

        /// <summary>
        /// Coop's GameInterface.ContainerProvider.TryGetContainer(out ILifetimeScope): true while a Coop session's
        /// container is active (Coop's own GameInterface.dll, v0.1.7 and v0.1.8). Compiled once into a delegate, as
        /// the role is read very often. Null if it can't be found.
        /// </summary>
        private static Func<bool> FindCoopSession()
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm.GetName().Name != "GameInterface") continue;
                    var type = asm.GetType("GameInterface.ContainerProvider", false);
                    var method = type?.GetMethod("TryGetContainer", BindingFlags.Public | BindingFlags.Static);
                    var parameters = method?.GetParameters();
                    if (method == null || method.ReturnType != typeof(bool) || parameters.Length != 1 || !parameters[0].IsOut) continue;
                    var scope = Expression.Variable(parameters[0].ParameterType.GetElementType(), "scope");
                    var body = Expression.Block(typeof(bool), new[] { scope }, Expression.Call(method, scope));
                    return Expression.Lambda<Func<bool>>(body).Compile();
                }
            }
            catch
            {
                // ignored: without it, Coop enabled counts as a session (SessionRoles.Decide)
            }

            return null;
        }
    }
}
