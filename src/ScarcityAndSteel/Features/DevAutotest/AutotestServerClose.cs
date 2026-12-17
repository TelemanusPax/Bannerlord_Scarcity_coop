using System;
using System.IO;
using ScarcityAndSteel.Features.Coop;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_close: does a Coop server save and close after the host (DECISIONS CO36)? The test script starts a
    /// stand-in for the host's game and passes its process id as Coop does; it ends when this check writes the signal file.
    /// No real player connects, so "somebody is connected" is set here: the host and a friend play, the host's game ends,
    /// the friend plays on (nothing may happen), leaves, comes back during the countdown (it must stop), and leaves again.
    /// Then the server must save, under a name of the test's own, and quit by itself. The script looks at the files.
    /// With /sns_autotest_serve instead, a real player's game plays the host's (<see cref="AutotestJoin"/>): nothing is set
    /// here, and the server must see it come and go in Coop's own list of players.
    /// </summary>
    internal static class AutotestServerClose
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_close");

        private const double LimitSeconds = 240;

        /// <summary>The player's game starts first, but it loads the campaign only after this server has.</summary>
        private const double JoinLimitSeconds = 1200;

        private static int _step;
        private static DateTime _stepUtc;
        private static Action<string> _finish;

        /// <summary>The save this check is about is being written; it goes to a name of the test's own.</summary>
        internal static bool Saving => (Requested || AutotestServe.Requested) && ServerClose.IsSaving;

        internal static void Prepare(Action<string> finish)
        {
            if (!Requested && !AutotestServe.Requested) return;
            _finish = finish;
            if (DevFlags.Vanilla)
            {
                // The bare comparison run has none of the mod's features, so the test itself ends the server with the player's game.
                ServerClose.Start();
                return;
            }

            ServerClose.SavePrefix = "SnsAutotest_closed_";
            ServerClose.BeforeQuit = () =>
            {
                if (_step != (Requested ? 5 : 2)) Log.Error("dev.autotest", "server close check: the server closed at step " + _step + ", before everybody had left.");
                else Log.Info("[autotest] server close check: closing " + Seconds() + " s after the last player left.");
                _finish(null);
            };
        }

        /// <summary>Every frame while the campaign runs.</summary>
        internal static void Tick()
        {
            if (_step > 5) return;
            if (_stepUtc == default) _stepUtc = DateTime.UtcNow;
            var passed = (DateTime.UtcNow - _stepUtc).TotalSeconds;
            if (DevFlags.Vanilla)
            {
                if (AutotestServe.Requested && passed > 5 && !ServerClose.HostRuns) _finish(null);
                return;
            }

            if (AutotestServe.Requested) TickWithPlayer(passed);
            if (!Requested) return;
            switch (_step)
            {
                case 0:
                    CheckStart();
                    ServerClose.ConnectedForTest = true;
                    Next("the host and a friend are connected");
                    break;
                case 1 when passed > 5:
                    var signal = DevFlags.Value("/sns_autotest_close_signal:");
                    if (string.IsNullOrEmpty(signal)) Fail("no signal file given");
                    else File.WriteAllText(signal, "0");
                    Next("the host's game ends, the friend plays on: " + ServerClose.Describe());
                    break;
                case 2 when passed > 35: // longer than the wait after a host who quits
                    ServerClose.ConnectedForTest = false;
                    Next("the friend leaves: " + ServerClose.Describe());
                    break;
                case 3 when passed > 10:
                    ServerClose.ConnectedForTest = true;
                    Next("the friend is back");
                    break;
                case 4 when passed > 5:
                    ServerClose.ConnectedForTest = false;
                    Next("the friend leaves for good");
                    break;
                case 5 when passed > LimitSeconds || ServerClose.HasGivenUp:
                    Fail("the server did not close: " + ServerClose.Describe());
                    _step = 6;
                    _finish("the server did not close");
                    break;
            }
        }

        /// <summary>A real player's game comes and goes.</summary>
        private static void TickWithPlayer(double passed)
        {
            switch (_step)
            {
                case 0:
                    if (!_started)
                    {
                        _started = true;
                        CheckStart();
                    }

                    if (CoopServer.AnyoneConnected()) Next("Coop's list shows a player");
                    else if (passed > JoinLimitSeconds * AutotestFeature.Patience || !ServerClose.HostRuns) GiveUp("no player ever joined");
                    break;
                case 1 when !ServerClose.HostRuns:
                    // Coop notices a moment after the player's game has ended.
                    if (CoopServer.AnyoneConnected() && passed <= LimitSeconds) break;
                    if (CoopServer.AnyoneConnected()) Fail("Coop's list still shows a player");
                    Next("the player's game, which plays the host's, has ended (" + ServerClose.Describe() + "), and Coop's list shows nobody");
                    break;
                case 2 when passed > LimitSeconds || ServerClose.HasGivenUp:
                    GiveUp("the server did not close: " + ServerClose.Describe());
                    break;
            }
        }

        private static bool _started;

        private static void CheckStart()
        {
            if (!ServerClose.IsWatching) Fail("the server doesn't watch the host's game");
            // A real player's game may be dialling in by now; that its place is empty again later is checked at the end.
            if (CoopServer.SessionListMissing) Fail("Coop's list of connected players was not found");
            else if (Requested && CoopServer.AnyoneConnected()) Fail("Coop's list shows a player although nobody can have joined yet, or it can't be read");
            if (!CoopServer.TryGetPhase(out var phase) || phase != "Idle") Fail("Coop's save-and-stop is " + (phase ?? "not there") + " instead of idle");
        }

        private static void GiveUp(string what)
        {
            Fail(what);
            _step = 6;
            _finish(what);
        }

        private static void Next(string what)
        {
            _step++;
            _stepUtc = DateTime.UtcNow;
            Log.Info("[autotest] server close check, step " + _step + ": " + what + ".");
        }

        private static string Seconds() => ((int)(DateTime.UtcNow - _stepUtc).TotalSeconds).ToString();

        private static void Fail(string what) => Log.Error("dev.autotest", "server close check: " + what + ".");
    }
}
