using System;
using System.Diagnostics;
using System.Globalization;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// How fast a test's days pass. /sns_autotest_speed:N runs fast-forward at N times the normal speed, where the game has 4
    /// and TAOM's Extra Fast Forward button 8. The engine counts at most 0.067 s for a frame, so a PC whose frames take
    /// longer falls behind the speed that was asked for: the line of each day says how long the day and its frames took. In a
    /// co-op player's game it also says how long the calendar stood still to let the server catch up (DECISIONS CO40).
    /// </summary>
    internal static class AutotestPace
    {
        internal static readonly int Speed = DevFlags.Autotest ? DevFlags.Int("/sns_autotest_speed:", 0) : 0;

        /// <summary>The speed of fast-forward that the game sets when a campaign starts or loads.</summary>
        private const float GameSpeed = 4;

        /// <summary>A menu that stays open this long (real seconds) while only the days pass was opened by hand.</summary>
        private const double MenuSeconds = 5;

        private static long _last;
        private static long _dayBegan;
        private static int _frames;
        private static long _longest;
        private static long _still;
        private static int _halts;
        private static bool _halted;
        private static double _hours;
        private static long _menuSeen;

        /// <summary>Once a frame, on the main thread, after the campaign's own tick.</summary>
        internal static void Frame()
        {
            var campaign = Campaign.Current;
            if (Speed > 0 && Speed != GameSpeed && campaign != null && campaign.SpeedUpMultiplier == GameSpeed)
            {
                Log.Info("[autotest] fast-forward runs at " + Speed + " times the normal speed instead of " + GameSpeed + ".");
                campaign.SpeedUpMultiplier = Speed;
            }

            // The calendar itself: the campaign's own step is zero behind an open menu, though time goes on there in a session.
            var hours = campaign == null ? 0 : CampaignTime.Now.ToHours;
            var passed = hours - _hours;
            _hours = hours;

            var now = Stopwatch.GetTimestamp();
            if (_last != 0)
            {
                _frames++;
                _longest = Math.Max(_longest, now - _last);
                var halted = NetworkRole.IsCoopClient && campaign != null && passed <= 0 && Coop.PaceFeature.FastForward(campaign);
                if (halted) _still += now - _last;
                if (halted && !_halted) _halts++;
                _halted = halted;
            }

            _last = now;
        }

        /// <summary>How long the day that ends now took.</summary>
        internal static string Day()
        {
            var now = Stopwatch.GetTimestamp();
            var seconds = Seconds(now - _dayBegan);
            var text = _dayBegan == 0 || _frames == 0
                ? "first day"
                : "the day took " + Number(seconds) + " s, " + _frames + " frames of " + Number(seconds * 1000 / _frames) + " ms, the longest " + Number(Seconds(_longest) * 1000) + " ms" +
                  (NetworkRole.IsCoopClient ? ", stood still for " + Number(Seconds(_still)) + " s in " + _halts + " halt(s), speed now " + Number(Campaign.Current?.SpeedUpMultiplier ?? 0) : "");
            _dayBegan = now;
            _frames = 0;
            _longest = 0;
            _still = 0;
            _halts = 0;
            return text;
        }

        /// <summary>
        /// Closes a menu somebody opened by hand in a run that only lets the days pass. Behind an open menu every party on
        /// the map stands still while the calendar goes on, which spoils the run without a sign.
        /// </summary>
        internal static void CloseStrayMenu(GameState state)
        {
            if (NetworkRole.CoopActive || !(state is MapState map) || !map.AtMenu || PlayerEncounter.Current != null)
            {
                _menuSeen = 0;
                return;
            }

            if (_menuSeen == 0) _menuSeen = Stopwatch.GetTimestamp();
            if (Seconds(Stopwatch.GetTimestamp() - _menuSeen) < MenuSeconds) return;
            _menuSeen = 0;
            Log.Info("[autotest] closing the menu " + map.MenuContext?.GameMenu?.StringId + ", which was opened by hand.");
            GameMenu.ExitToLast();
        }

        private static double Seconds(long ticks) => ticks / (double)Stopwatch.Frequency;

        private static string Number(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
