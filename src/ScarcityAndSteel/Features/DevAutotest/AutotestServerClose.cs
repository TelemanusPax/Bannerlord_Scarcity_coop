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
    /// </summary>
    internal static class AutotestServerClose
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_close");

        private const double LimitSeconds = 240;

        private static int _step;
        private static DateTime _stepUtc;
        private static Action<string> _finish;

        internal static void Prepare(Action<string> finish)
        {
            if (!Requested) return;
            _finish = finish;
            ServerClose.SavePrefix = "SnsAutotest_closed_";
            ServerClose.BeforeQuit = () =>
            {
                if (_step != 5) Log.Error("dev.autotest", "server close check: the server closed at step " + _step + ", before everybody had left.");
                else Log.Info("[autotest] server close check: closing " + Seconds() + " s after the last player left.");
                _finish(null);
            };
        }

        /// <summary>Every frame while the campaign runs.</summary>
        internal static void Tick()
        {
            if (!Requested || _step > 5) return;
            var passed = _stepUtc == default ? 0 : (DateTime.UtcNow - _stepUtc).TotalSeconds;
            switch (_step)
            {
                case 0:
                    if (!ServerClose.IsWatching) Fail("the server doesn't watch the host's game");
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
