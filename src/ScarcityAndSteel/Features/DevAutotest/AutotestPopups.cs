using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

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
