using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>The Host's story between the authority and the players' games: the whole state, a few thousand characters, and three wishes.</summary>
    internal static class AshenNet
    {
        internal const string TopicState = "ashen.state";
        internal const string TopicBeacon = "ashen.beacon";
        internal const string TopicGive = "ashen.give";
        internal const string TopicNow = "ashen.now";

        internal static void Register()
        {
            AshenFightNet.Register();
            SnsNet.OnQuery(TopicState, _ =>
            {
                var behavior = AshenBehavior.Current;
                if (behavior == null) return "";
                behavior.Look();
                return behavior.State.Write();
            });
            SnsNet.OnRequest(TopicBeacon, request => AshenBehavior.Current == null ? "no campaign is running" : AshenBeacons.Light(AshenBehavior.Current.State, request.Sender, AshenBehavior.Today, out var _));
            SnsNet.OnRequest(TopicGive, request => AshenBehavior.Current == null ? "no campaign is running" : AshenBehavior.Current.Give(request.Key, request.Body, request.Sender));
            SnsNet.OnRequest(TopicNow, request => AshenBehavior.Current == null ? "no campaign is running" : AshenBehavior.Current.Hasten(LegendTexts.Name(request.Sender)));
        }
    }
}
