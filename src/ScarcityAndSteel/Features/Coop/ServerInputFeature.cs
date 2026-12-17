using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// The server's window takes input only while it is in front (DECISIONS CO44). Coop keeps its server running when the
    /// window is behind others (it switches the game's "stop on focus lost" off there), and the game then still read the game
    /// controller, which Windows gives to every program. A press of a gamepad button, in the host's own game or anywhere
    /// else, reached the server's map as well: a press that stops or starts the time there, or a click on the map, which sets
    /// it to play, changed the time for every player. The test found it while somebody played another game with a controller
    /// on the same PC. Behind other windows the server now gets the game's empty input, the one the game uses while an
    /// on-screen keyboard is open; brought to the front on purpose, it takes input as before. The test runs (DEV_GUIDE) do the
    /// same in all their games, which also run behind the windows of whoever uses the PC meanwhile.
    /// </summary>
    public sealed class ServerInputFeature : Feature
    {
        private const float LookSeconds = 0.2f;

        private static float _since;
        private static bool _ignoring;
        private static int _times;
        private static int _process;

        public override string Id => "coop.server_input";

        public override string ToggleKey => K.CoopServerInput;

        public override void OnApplicationTick(float dt)
        {
            if (!NetworkRole.IsCoopServer && !DevFlags.Autotest) return;
            _since += dt;
            if (_since < LookSeconds) return;
            _since = 0f;
            var ignore = (Enabled || DevFlags.Autotest) && !InFront();
            if (ignore)
            {
                if (_ignoring && Input.IsOnScreenKeyboardActive) return;
                if (!_ignoring) _times++;
                _ignoring = true;
                Input.IsOnScreenKeyboardActive = true;
                if (_times == 1) Log.Info("[" + Id + "] " + (NetworkRole.IsCoopServer ? "the server's" : "this test game's") + " window is behind others: it takes no keys, clicks or controller buttons until it is in front.");
                return;
            }

            if (!_ignoring) return;
            _ignoring = false;
            Input.IsOnScreenKeyboardActive = false;
        }

        public override void OnGameEnd(Game game) => _since = LookSeconds;

        public override string Describe() =>
            !NetworkRole.IsCoopServer && !DevFlags.Autotest
                ? "for a co-op server's window"
                : "input ignored behind other windows " + _times + " time(s)" + (_ignoring ? ", now too" : string.Empty);

        /// <summary>Whether the window in front belongs to this process.</summary>
        private static bool InFront()
        {
            try
            {
                if (_process == 0)
                    using (var self = Process.GetCurrentProcess())
                        _process = self.Id;
                GetWindowThreadProcessId(GetForegroundWindow(), out var owner);
                return owner == (uint)_process;
            }
            catch (Exception)
            {
                return true; // no way to tell: as Coop has it
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    }
}
