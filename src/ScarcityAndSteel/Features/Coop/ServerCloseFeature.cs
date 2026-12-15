using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using HarmonyLib;
using ScarcityAndSteel.Core.Coop;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// The server closes after the host (DECISIONS CO36). When a player hosts, Coop starts a second Bannerlord, the server,
    /// and never ends it: after the host quit, it stayed open with its five gigabytes until somebody noticed. It also saves
    /// only now and then, so what was played since was lost when it was closed by hand. This runs in that server alone. Once
    /// the game that started it is gone and nobody is connected any more (<see cref="ServerCloseRule"/>), it has Coop make a
    /// full save and stop, the way Coop's own shutdown command does, and then quits. Without a finished save it stays open.
    /// A server started by hand or by a hosting company has no such game and is left alone.
    /// </summary>
    public sealed class ServerCloseFeature : Feature
    {
        internal const string FeatureId = "coop.server_close";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CoopServerClose;

        public override void OnLoad(Harmony harmony) => ServerClose.Start();

        public override void OnBeforeInitialModuleScreenSetAsRoot() => ServerClose.MenuReached = true;

        public override void OnApplicationTick(float dt) => ServerClose.Tick();

        public override string Describe() => ServerClose.Describe();
    }

    internal static class ServerClose
    {
        private enum Stage
        {
            /// <summary>Not a server that a host's game started.</summary>
            Off,
            Watching,

            /// <summary>Coop is saving.</summary>
            Saving,

            /// <summary>The save failed again and again: the server stays open for somebody to look at it.</summary>
            GaveUp,
            Quitting
        }

        private const int CheckMilliseconds = 1000;
        private const int MaxAttempts = 3;
        private const double RetrySeconds = 60;

        /// <summary>Coop's own limits for closing joins, starting and finishing the save add up to less than this.</summary>
        private const double SaveLimitSeconds = 240;

        /// <summary>A game that hasn't ended this long after it was told to quit is ended; everything is saved by then.</summary>
        private const int QuitLimitMilliseconds = 60000;

        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly ServerCloseRule Rule = new ServerCloseRule();

        private static Stage _stage = Stage.Off;
        private static HostGame _host;
        private static int _checkedAt;
        private static bool _announced;
        private static int _attempts;
        private static double _notBefore;
        private static double _savingSince;
        private static string _saveName;
        private static string _lastProblem;

        /// <summary>The main menu has appeared once; before that the game isn't ready to be told to quit.</summary>
        internal static bool MenuReached;

        /// <summary>Autotest: somebody is connected.</summary>
        internal static bool ConnectedForTest;

        /// <summary>What the saves are called; the autotest has its own.</summary>
        internal static string SavePrefix = "coop_closed_";

        /// <summary>Autotest: called just before the game is told to quit.</summary>
        internal static Action BeforeQuit;

        /// <summary>The save this makes is being written (the autotest blocks every other).</summary>
        internal static bool IsSaving => _stage == Stage.Saving;

        internal static bool IsWatching => _stage != Stage.Off;

        internal static bool HostRuns => _host != null && _host.IsRunning;

        internal static bool HasGivenUp => _stage == Stage.GaveUp;

        internal static string Describe()
        {
            switch (_stage)
            {
                case Stage.Off: return "only on a server that a host's game started (this game is " + NetworkRole.Name + ")";
                case Stage.Watching: return (_host.IsRunning ? "the host's game runs" : "the host's game is closed") + (_lastProblem == null ? string.Empty : "; last attempt: " + _lastProblem);
                case Stage.Saving: return "saving as " + (_saveName ?? "the campaign's own save");
                case Stage.GaveUp: return "could not save: " + _lastProblem;
                default: return "closing";
            }
        }

        /// <summary>At module load, so the host's game is watched from the start and can't be mistaken for a later process.</summary>
        internal static void Start()
        {
            if (!NetworkRole.LaunchedAsServer) return;
            // The command line can hold the server's password, so it is never logged.
            var id = ServerCloseRule.OwnerProcessId(Environment.GetCommandLineArgs());
            if (id <= 0)
            {
                Log.Info("[" + ServerCloseFeature.FeatureId + "] this server wasn't started by a host's game, so it stays open until it is closed.");
                return;
            }

            _host = HostGame.Open(id);
            _stage = Stage.Watching;
            Log.Info("[" + ServerCloseFeature.FeatureId + "] " + (_host.IsRunning
                ? "started by a host's game; closes after it when nobody is connected."
                : "the host's game that started this server can't be watched any more; closes when nobody is connected."));
        }

        internal static void Tick()
        {
            if (_stage == Stage.Off || _stage == Stage.Quitting || !MenuReached) return;
            var ticks = Environment.TickCount;
            if (unchecked(ticks - _checkedAt) < CheckMilliseconds) return;
            _checkedAt = ticks;
            var now = Clock.Elapsed.TotalSeconds;
            var wait = Settings.Int(K.CoopServerCloseWait) * 60;
            var hostRuns = _host.IsRunning;
            var left = Rule.Update(now, hostRuns, _host.Quit, ConnectedForTest || CoopServer.AnyoneConnected(), wait);
            if (_stage == Stage.Saving)
            {
                FollowSave(now);
                return;
            }

            if (left == null || !Settings.On(K.CoopServerClose))
            {
                if (_announced && left == null) Say("Somebody is here again: the server stays open.");
                _announced = false;
                _attempts = 0;
                _notBefore = 0;
                _stage = Stage.Watching;
                return;
            }

            if (_stage == Stage.GaveUp) return;
            if (!_announced)
            {
                _announced = true;
                Say("The host's game is closed and nobody is connected. This server saves and closes in " + Duration(left.Value) + " unless somebody comes back.");
            }

            if (left > 0 || now < _notBefore || GameStateManager.Current?.ActiveState is GameLoadingState) return;
            Close(now);
        }

        private static void Close(double now)
        {
            if (Campaign.Current == null)
            {
                Quit("no campaign is loaded");
                return;
            }

            // First of all: without Coop's list of players nobody can say that nobody played.
            if (CoopServer.SessionListMissing || !CoopServer.TryGetPhase(out var phase))
            {
                GiveUp("this version of Coop has no save-and-stop the mod knows");
                return;
            }

            if (!Rule.EverConnected)
            {
                Quit("nobody played on it, so there is nothing to save");
                return;
            }

            // Somebody used Coop's own command before.
            if (phase == "Completed")
            {
                Quit("Coop has already saved");
                return;
            }

            _savingSince = now;
            _stage = Stage.Saving;
            if (phase == "Countdown" || phase == "Draining" || phase == "Saving") return;
            if (phase == "Failed") CoopServer.TryCancel();
            _saveName = CampaignOptions.IsIronmanMode ? null : NextSaveName();
            if (CoopServer.TrySaveAndStop(_saveName, out var answer))
            {
                Say("Saving as " + (_saveName ?? "the campaign's own save") + ", then closing.");
                return;
            }

            _stage = Stage.Watching;
            Retry(now, answer);
        }

        private static void FollowSave(double now)
        {
            if (!CoopServer.TryGetPhase(out var phase))
            {
                Retry(now, "Coop's server is gone");
                return;
            }

            switch (phase)
            {
                case "Completed":
                    Quit("the campaign is saved" + (_saveName == null ? string.Empty : " as " + _saveName));
                    return;
                case "Failed":
                    var why = CoopServer.DescribeStatus();
                    CoopServer.TryCancel(); // lets players in again
                    Retry(now, why);
                    return;
                case "Idle":
                    _stage = Stage.Watching; // called off by somebody
                    _notBefore = now + RetrySeconds;
                    return;
                default:
                    if (now - _savingSince > SaveLimitSeconds) GiveUp("the save did not finish (" + phase + ")");
                    return;
            }
        }

        private static void Retry(double now, string why)
        {
            _stage = Stage.Watching;
            _lastProblem = why;
            _attempts++;
            Log.Warn("[" + ServerCloseFeature.FeatureId + "] attempt " + _attempts + " to save and close failed: " + why);
            if (_attempts >= MaxAttempts) GiveUp(why);
            else _notBefore = now + RetrySeconds;
        }

        private static void GiveUp(string why)
        {
            _stage = Stage.GaveUp;
            _lastProblem = why;
            Log.Error(ServerCloseFeature.FeatureId, "the server stays open because it could not save: " + why);
            Say("This server could not save and stays open. Save the campaign from its Esc menu, then close this window.");
        }

        private static void Quit(string why)
        {
            _stage = Stage.Quitting;
            Log.Info("[" + ServerCloseFeature.FeatureId + "] closing the server: " + why + ".");
            try
            {
                BeforeQuit?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error(ServerCloseFeature.FeatureId, ex, "before closing");
            }

            // Should the game hang on its way out, nobody is there to see it.
            new Thread(() =>
            {
                Thread.Sleep(QuitLimitMilliseconds);
                Process.GetCurrentProcess().Kill();
            }) { IsBackground = true, Name = "SnsServerClose" }.Start();
            TaleWorlds.Engine.Utilities.QuitGame();
        }

        private static string NextSaveName()
        {
            var made = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            foreach (var file in MBSaveLoad.GetSaveFiles(f => f?.Name != null && f.Name.StartsWith(SavePrefix, StringComparison.Ordinal)))
                made[file.Name] = file.MetaData?.GetCreationTime() ?? DateTime.MinValue;
            return ServerCloseRule.SaveName(SavePrefix, made);
        }

        private static void Say(string text)
        {
            Log.Info("[" + ServerCloseFeature.FeatureId + "] " + text);
            InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: " + text));
        }

        private static string Duration(double seconds)
            => seconds < 90
                ? Math.Ceiling(seconds).ToString(CultureInfo.InvariantCulture) + " seconds"
                : Math.Round(seconds / 60).ToString(CultureInfo.InvariantCulture) + " minutes";
    }

    /// <summary>The game of the player who hosts. Its handle is kept open, so its id can't pass to another program unnoticed.</summary>
    internal sealed class HostGame
    {
        private const uint Synchronize = 0x00100000;
        private const uint QueryLimitedInformation = 0x1000;
        private const uint StillRunning = 0x102; // WAIT_TIMEOUT

        private readonly IntPtr _handle;

        private HostGame(IntPtr handle) => _handle = handle;

        internal static HostGame Open(int processId) => new HostGame(OpenProcess(Synchronize | QueryLimitedInformation, false, processId));

        internal bool IsRunning => _handle != IntPtr.Zero && WaitForSingleObject(_handle, 0) == StillRunning;

        /// <summary>It ended the way a game that is quit ends, not by a crash.</summary>
        internal bool Quit => _handle != IntPtr.Zero && GetExitCodeProcess(_handle, out var code) && ServerCloseRule.IsQuit(code);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetExitCodeProcess(IntPtr handle, out int exitCode);
    }

    /// <summary>
    /// Coop's list of connected players and its save-and-stop, reached by reflection (no compile-time dependency on Coop).
    /// Main thread only, as Coop asks for the latter. Nothing of Coop's is kept between two calls, so a new session is found too.
    /// </summary>
    internal static class CoopServer
    {
        private static bool _bound;
        private static MethodInfo _getConnections;

        /// <summary>Coop v0.1.9 hands out the list on request; null with v0.1.8, whose collection is the list itself.</summary>
        private static MethodInfo _getSnapshot;
        private static MethodInfo _getCoordinator;
        private static MethodInfo _schedule;
        private static MethodInfo _cancel;
        private static MethodInfo _describe;
        private static PropertyInfo _phase;
        private static bool _errorLogged;

        /// <summary>Without Coop's list nobody can say whether a player is connected, so nothing may be closed.</summary>
        internal static bool SessionListMissing
        {
            get
            {
                Bind();
                return _getConnections == null;
            }
        }

        /// <summary>Somebody is connected or connecting. Also true when Coop's list can't be read: better open than cut off.</summary>
        internal static bool AnyoneConnected()
        {
            Bind();
            if (_getConnections == null) return false;
            try
            {
                var connections = Resolve(_getConnections);
                if (connections == null) return false; // no session yet, or no more
                return ((IEnumerable)(_getSnapshot == null ? connections : _getSnapshot.Invoke(connections, null))).Cast<object>().Any();
            }
            catch (Exception ex)
            {
                Error(ex, "reading Coop's list of connected players");
                return true;
            }
        }

        /// <summary>Idle, Countdown, Draining, Saving, Completed or Failed.</summary>
        internal static bool TryGetPhase(out string phase)
        {
            phase = null;
            try
            {
                var coordinator = Coordinator();
                phase = coordinator == null ? null : _phase.GetValue(coordinator)?.ToString();
            }
            catch (Exception ex)
            {
                Error(ex, "reading the state of Coop's save-and-stop");
            }

            return phase != null;
        }

        internal static bool TrySaveAndStop(string saveName, out string answer)
        {
            answer = "Coop's save-and-stop is not there";
            try
            {
                var coordinator = Coordinator();
                if (coordinator == null) return false;
                var arguments = new object[] { 0, saveName, null };
                var accepted = (bool)_schedule.Invoke(coordinator, arguments);
                answer = arguments[2] as string;
                return accepted;
            }
            catch (Exception ex)
            {
                Error(ex, "starting Coop's save-and-stop");
                answer = (ex.InnerException ?? ex).Message;
                return false;
            }
        }

        internal static void TryCancel()
        {
            try
            {
                var coordinator = Coordinator();
                if (coordinator != null) _cancel.Invoke(coordinator, new object[] { null });
            }
            catch (Exception ex)
            {
                Error(ex, "calling off Coop's save-and-stop");
            }
        }

        internal static string DescribeStatus()
        {
            try
            {
                var coordinator = Coordinator();
                return coordinator == null ? "unknown" : _describe.Invoke(coordinator, null) as string;
            }
            catch (Exception ex)
            {
                return (ex.InnerException ?? ex).Message;
            }
        }

        private static object Coordinator()
        {
            Bind();
            return _getCoordinator == null ? null : Resolve(_getCoordinator);
        }

        private static object Resolve(MethodInfo resolve)
        {
            var arguments = new object[] { null };
            return (bool)resolve.Invoke(null, arguments) ? arguments[0] : null;
        }

        private static void Bind()
        {
            if (_bound) return;
            _bound = true;
            try
            {
                var provider = AccessTools.TypeByName("GameInterface.ContainerProvider");
                var connections = AccessTools.TypeByName("Coop.Core.Server.Connections.IConnectionCollection");
                var coordinator = AccessTools.TypeByName("Coop.Core.Server.Services.Shutdown.IServerShutdownCoordinator");
                var resolve = provider?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "TryResolve" && m.IsGenericMethodDefinition && m.ReturnType == typeof(bool) && m.GetParameters().Length == 1);
                var snapshot = connections?.GetMethod("GetSnapshot", Type.EmptyTypes);
                if (resolve == null || connections == null || !typeof(IEnumerable).IsAssignableFrom(snapshot == null ? connections : snapshot.ReturnType))
                {
                    Log.Warn("[" + ServerCloseFeature.FeatureId + "] Coop's list of connected players was not found; the server stays open until it is closed by hand.");
                    return;
                }

                _getSnapshot = snapshot;
                _getConnections = resolve.MakeGenericMethod(connections);
                _schedule = coordinator?.GetMethod("TrySchedule", new[] { typeof(int), typeof(string), typeof(string).MakeByRefType() });
                _cancel = coordinator?.GetMethod("TryCancel", new[] { typeof(string).MakeByRefType() });
                _describe = coordinator?.GetMethod("DescribeStatus", Type.EmptyTypes);
                _phase = coordinator?.GetProperty("Phase");
                if (_schedule != null && _cancel != null && _describe != null && _phase != null) _getCoordinator = resolve.MakeGenericMethod(coordinator);
                else Log.Warn("[" + ServerCloseFeature.FeatureId + "] Coop's save-and-stop was not found; the server stays open until it is closed by hand.");
            }
            catch (Exception ex)
            {
                Error(ex, "finding Coop's server services");
            }
        }

        private static void Error(Exception ex, string what)
        {
            if (_errorLogged) return;
            _errorLogged = true;
            Log.Error(ServerCloseFeature.FeatureId, ex, what);
        }
    }
}
