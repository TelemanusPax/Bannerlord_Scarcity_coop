using HarmonyLib;
using SandBox.GauntletUI.Map;
using SandBox.View.Map;
using SandBox.ViewModelCollection.Map.Incidents;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The test writes into its log each pop-up its game shows, and before a campaign each message as well. Coop tells why it
    /// ended a session only there (a joining player's game that gave up says so in a pop-up at the main menu), and the test
    /// otherwise closes pop-ups without reading them.
    /// </summary>
    internal static class AutotestPopups
    {
        private const int LogAtMost = 40;

        private static int _logged;
        private static string _last;

        /// <summary>Each text once in a row: Coop says "Retrying connection to server..." every few seconds while it waits.</summary>
        private static void Note(string what, string text)
        {
            if (_logged >= LogAtMost || string.IsNullOrWhiteSpace(text) || text == _last) return;
            _last = text;
            _logged++;
            Log.Info("[autotest] " + what + ": " + text.Replace('\r', ' ').Replace('\n', ' '));
        }

        /// <summary>
        /// Answers a random event of the game's on the map (its "map incidents") as a player does, with the first choice that can be
        /// confirmed. Unanswered it keeps the engine paused, also in a battle entered meanwhile, whose clock then never starts.
        /// </summary>
        internal static void AnswerMapEvent()
        {
            var map = MapScreen.Instance;
            if (map == null || !map.IsMapIncidentActive || ScreenManager.TopScreen != map) return;
            var view = map.GetMapView<GauntletMapIncidentView>();
            if (view == null || !(AccessTools.Field(typeof(GauntletMapIncidentView), "_dataSource")?.GetValue(view) is MapIncidentVM incident)) return;
            foreach (var option in incident.Options)
            {
                option.ExecuteSelect();
                if (incident.CanConfirm) break;
            }

            if (!incident.CanConfirm) return;
            Log.Info("[autotest] map event: " + incident.Title + ": " + incident.SelectedOption?.Description + ".");
            incident.ExecuteConfirm();
        }

        [HarmonyPatch(typeof(InformationManager), nameof(InformationManager.ShowInquiry))]
        private static class InquiryPatch
        {
            private static bool Prepare() => AutotestFeature.IsActive;

            private static void Prefix(InquiryData data)
            {
                if (data != null) Note("pop-up", data.TitleText + ": " + data.Text);
            }
        }

        [HarmonyPatch(typeof(InformationManager), nameof(InformationManager.DisplayMessage))]
        private static class MessagePatch
        {
            private static bool Prepare() => AutotestFeature.IsActive;

            private static void Prefix(InformationMessage message)
            {
                if (Campaign.Current == null && message != null) Note("message before a campaign", message.Information);
            }
        }
    }
}
