using System;
using System.Globalization;
using HarmonyLib;
using SandBox.GauntletUI.Map;
using SandBox.View.Map;
using ScarcityAndSteel.Features.Coop;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.Map.MapBar;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The join test in Middle-earth presses Extra Fast Forward on the map bar (DECISIONS CO42), by the command that a click on
    /// the button gives, lets a day pass at that speed and goes back to the ordinary fast-forward. Not when the whole run has a
    /// speed of its own (-Speed).
    /// </summary>
    internal static class AutotestExtraSpeed
    {
        private enum Step
        {
            Pressing,
            Waiting,
            Running,
            Returning
        }

        internal static readonly bool Wanted = DevFlags.Autotest && GameWorld.MiddleEarth && !DevFlags.Vanilla && AutotestPace.Speed == 0;

        private static Step _step = Step.Pressing;
        private static double _startDay;

        /// <summary>Every half second. True when this part is over, whatever came out.</summary>
        internal static bool Tick(Campaign campaign)
        {
            var bar = Bar();
            if (bar == null)
            {
                AutotestJoin.Check("the time buttons on the map bar", false, "not found");
                return true;
            }

            var seconds = AutotestJoin.Seconds;
            var lit = Shows(bar, "IsExtraFastForwardActive");
            if (campaign.CurrentMenuContext != null) AutotestJoin.LeaveMenu(campaign);
            switch (_step)
            {
                case Step.Pressing:
                    if (!Shows(bar, "IsExtraFastForwardAvailable") && seconds < 10) return false;
                    AutotestJoin.Check("the map bar has the Extra Fast Forward button", Shows(bar, "IsExtraFastForwardAvailable"), "it is hidden, as TAOM has it in co-op");
                    AutotestJoin.Check("it isn't lit before it is pressed", !lit, "it is, at " + ExtraFastForward.Known);
                    Press(bar, "ExecuteExtraFastForward");
                    Next(Step.Waiting);
                    return false;

                case Step.Waiting:
                    if (!(lit && ExtraFastForward.Known.IsExtra) && seconds < 15) return false;
                    AutotestJoin.Check("the server runs at Extra Fast Forward and the button is lit", lit && ExtraFastForward.Known.Times > 4,
                        "the server's speed is " + ExtraFastForward.Known + ", the button is " + (lit ? "lit" : "dark") + ", " + campaign.TimeControlMode);
                    _startDay = CampaignTime.Now.ToDays;
                    AutotestPace.Day();
                    Next(Step.Running);
                    return false;

                case Step.Running:
                    var passed = CampaignTime.Now.ToDays - _startDay;
                    if (passed < 1 && seconds < 120)
                    {
                        if (campaign.CurrentMenuContext == null && campaign.TimeControlMode == CampaignTimeControlMode.Stop && (int)seconds % 5 == 0) AutotestJoin.SetSpeed(campaign, 2);
                        return false;
                    }

                    AutotestJoin.Check("a day at Extra Fast Forward: " + AutotestPace.Day(), passed >= 1, "only " + passed.ToString("0.0", CultureInfo.InvariantCulture) + " days passed");
                    Press(bar, "ExecuteFastForward");
                    Next(Step.Returning);
                    return false;

                default:
                    if ((lit || ExtraFastForward.Known.IsExtra) && seconds < 15) return false;
                    AutotestJoin.Check("the other button goes back to the ordinary fast-forward", !lit && !ExtraFastForward.Known.IsExtra && ExtraFastForward.Known.Times <= 4,
                        "the server's speed is " + ExtraFastForward.Known + ", the button is " + (lit ? "lit" : "dark"));
                    return true;
            }
        }

        private static void Next(Step step)
        {
            _step = step;
            AutotestJoin.Begin(null);
        }

        /// <summary>The map bar's time controls, with what TAOM adds to them.</summary>
        private static ViewModel Bar()
        {
            var view = MapScreen.Instance?.GetMapView<GauntletMapBarView>();
            var layer = view == null ? null : AccessTools.Field(typeof(GauntletMapBarView), "_mapBarGlobalLayer")?.GetValue(view);
            return (layer == null ? null : AccessTools.Field(layer.GetType(), "_dataSource")?.GetValue(layer) as MapBarVM)?.MapTimeControl;
        }

        private static bool Shows(ViewModel bar, string property) => bar.GetPropertyValue(property) is bool on && on;

        /// <summary>The button's command and parameter as TAOM's map bar has them.</summary>
        private static void Press(ViewModel bar, string command)
        {
            Log.Info("[autotest] join check: pressing " + command + " on the map bar.");
            bar.ExecuteCommand(command, new object[] { "2" });
        }
    }
}
