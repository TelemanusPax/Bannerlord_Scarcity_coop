using System;
using System.Globalization;
using System.IO;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using Utilities = TaleWorlds.Engine.Utilities;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The story pages of Tales from the Age of Men (Features/Coop/StoryPagesFeature). In single-player one stops the game
    /// until somebody presses its button, so a test does that at once. As a co-op player the test leaves each page open for a
    /// few seconds, in which the campaign must run on, and takes a picture of the first. So that a short run has a page to
    /// read, it asks the server for one: TAOM's own notice that the war is won, which changes nothing in the campaign.
    /// </summary>
    internal static class AutotestPages
    {
        internal const string Topic = "autotest.page";
        internal const string Make = "make";

        private const double ReadSeconds = 4;

        private static DateTime _openSince;
        private static double _openHour;

        /// <summary>Closed at once (single-player).</summary>
        internal static int Closed { get; private set; }

        /// <summary>Read as a co-op player.</summary>
        internal static int Seen { get; private set; }

        /// <summary>Read, and the campaign stood still behind them.</summary>
        internal static int Frozen { get; private set; }

        /// <summary>Every half second.</summary>
        internal static void Tick()
        {
            if (!GameWorld.MiddleEarth || NetworkRole.IsCoopServer || Campaign.Current == null) return;
            if (!TaomPages.IsOpen)
            {
                _openSince = default;
                return;
            }

            if (!NetworkRole.IsCoopClient)
            {
                TaomPages.Close();
                Closed++;
                return;
            }

            if (_openSince == default)
            {
                _openSince = DateTime.UtcNow;
                _openHour = CampaignTime.Now.ToHours;
                return;
            }

            if ((DateTime.UtcNow - _openSince).TotalSeconds < ReadSeconds) return;
            var ran = CampaignTime.Now.ToHours - _openHour;
            var running = Campaign.Current.TimeControlMode != CampaignTimeControlMode.Stop;
            Seen++;
            if (running && ran <= 0) Frozen++;
            if (Seen == 1) Utilities.TakeScreenshot(Path.Combine(Path.GetDirectoryName(Log.FilePath), "sns_ui_story_page.png"));
            Log.Info("[autotest] a story page was open for " + ReadSeconds.ToString(CultureInfo.InvariantCulture) + " s; the campaign (" + Campaign.Current.TimeControlMode + ") ran on for " +
                     ran.ToString("0.0", CultureInfo.InvariantCulture) + " hours behind it.");
            _openSince = default;
            TaomPages.Close();
        }

        /// <summary>The server: TAOM tells that the Free Peoples have won, the way it would on that day.</summary>
        internal static string Answer(SnsRequest request)
        {
            try
            {
                var behavior = AccessTools.TypeByName("TAOM.Features.WarOfTheRingMomentum.WarOfTheRingMomentumBehavior");
                var show = AccessTools.Method(behavior, "ShowVictoryInquiry");
                show.Invoke(null, new[] { Enum.ToObject(show.GetParameters()[0].ParameterType, 1) });
                return "done=yes";
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "making a story page");
                return "problem=" + (ex.InnerException ?? ex).Message;
            }
        }
    }
}
