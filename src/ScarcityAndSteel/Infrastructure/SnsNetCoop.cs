using System;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Coop;
using ScarcityAndSteel.Features.Recruitment;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// SnsNet's co-op transport over Coop's chat (DECISIONS CO10), reusing the chat hooks the recruiting rights and the
    /// skill pool already resolve (Features/Recruitment/CoopChat).
    /// <list type="bullet">
    /// <item>A player's game sends each request or query as a direct chat message with no recipient, which only the
    /// server's router hook sees (<see cref="Route"/> runs first in the router prefix, ServerChatRoutePatch).</item>
    /// <item>The server answers the sender with Coop's own system line; a player's game takes "[snsnet:" system lines
    /// out of the chat (<see cref="ClientReceivePatch"/>), joins long answers and hands them to SnsNet.</item>
    /// </list>
    /// Coop runs both its router and its receive on the game thread (GameThread.RunSafe), so handlers do too.
    /// </summary>
    internal static class SnsNetCoop
    {
        internal const string FeatureId = "net";

        private static readonly SnsWire.Reassembler Joiner = new SnsWire.Reassembler();

        /// <summary>
        /// Server: null when the message isn't SnsNet's (the next handler decides). Otherwise it was handled here and
        /// false is returned, so Coop routes nothing. Never throws.
        /// </summary>
        internal static bool? Route(object handler, object[] args)
        {
            string text;
            try
            {
                text = args == null || args.Length < 2 || args[1] == null ? null : CoopChat.SendText(args[1]);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("RouteMessage: reading a chat message", ex, FeatureId);
                return null;
            }

            if (!SnsWire.MightBeMessage(text)) return null;
            try
            {
                Handle(handler, args[0], text);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("RouteMessage: SnsNet message", ex, FeatureId);
            }

            return false;
        }

        private static void Handle(object handler, object peer, string text)
        {
            var sender = CoopChat.SenderController(handler, peer);
            if (string.IsNullOrEmpty(sender))
            {
                Log.Debug("[" + FeatureId + "] ignored a message from an unregistered peer.");
                return;
            }

            // Players' games only send one-line requests and queries.
            if (!SnsWire.TryDecode(text, out var message) || message.Parts != 1 ||
                (message.Kind != SnsWireKind.Request && message.Kind != SnsWireKind.Query) ||
                !SnsWire.TryUnescape(message.Body, out var body))
            {
                Log.Warn("[" + FeatureId + "] unreadable message from " + sender + ": " + Clip(text));
                return;
            }

            var request = new SnsRequest(message.Topic, message.Key, body, CoopChat.HeroOfController(sender), isLocal: false);
            if (message.Kind == SnsWireKind.Request)
            {
                var refusal = SnsNet.HandleRequest(request);
                Log.Info("[" + FeatureId + "] " + sender + " " + message.Topic + " " + message.Key + " '" + Clip(body) + "': " +
                         (refusal == null ? "applied" : "refused (" + refusal + ")") + ".");
                Reply(handler, peer, SnsWireKind.Answer, message, refusal ?? "");
            }
            else
            {
                var state = SnsNet.HandleQuery(request);
                Reply(handler, peer, SnsWireKind.State, message, state ?? "");
            }
        }

        private static void Reply(object handler, object peer, SnsWireKind kind, SnsWireMessage to, string body)
        {
            var lines = SnsWire.Encode(new SnsWireMessage { Kind = kind, Id = to.Id, Topic = to.Topic, Key = to.Key, Body = body });
            if (lines == null)
            {
                Log.Warn("[" + FeatureId + "] answer to " + to.Topic + " " + to.Key + " is too long to send (" + body.Length + " characters).");
                return;
            }

            foreach (var line in lines) CoopChat.SendSystemNote(handler, peer, string.Empty, line, FeatureId);
        }

        /// <summary>A player's game: sends one request or query to the server; null, or why it couldn't.</summary>
        internal static string SendToServer(SnsWireMessage message)
        {
            if (!CoopChat.ClientReady) return "Coop's chat isn't ready in this game yet";
            var lines = SnsWire.Encode(message);
            if (lines == null || lines.Count != 1) return "the request is too long to send";
            return CoopChat.TrySendToServer(lines[0]) ? null : "Coop's chat couldn't send it";
        }

        /// <summary>A player's game: true when the line was SnsNet's (it is then kept out of the chat).</summary>
        internal static bool TakeIncoming(object message)
        {
            var text = CoopChat.ChatText(message);
            if (!SnsWire.MightBeMessage(text)) return false;

            // Only the server's own lines count; anything else with the tag is dropped as well.
            if (!CoopChat.IsSystemMessage(message)) return true;
            if (!SnsWire.TryDecode(text, out var part) ||
                (part.Kind != SnsWireKind.Answer && part.Kind != SnsWireKind.State))
            {
                Log.Warn("[" + FeatureId + "] unreadable line from the server: " + Clip(text));
                return true;
            }

            var whole = Joiner.Add(part);
            if (whole != null) SnsNet.Receive(whole);
            return true;
        }

        private static string Clip(string text)
            => text == null ? "" : text.Length <= 120 ? text : text.Substring(0, 120) + "...";

        /// <summary>
        /// A player's game: Coop's ChatService.Receive. SnsNet's lines are handled and skipped (the chat box never shows
        /// them); everything else goes on to Coop and the other hooks (ClientChatReceivePatch).
        /// </summary>
        [HarmonyPatch]
        internal static class ClientReceivePatch
        {
            private static bool Prepare() => CoopChat.PrepareClientReceive();

            private static MethodBase TargetMethod() => CoopChat.ReceiveMethod;

            [HarmonyPriority(Priority.First)]
            private static bool Prefix(object[] __args)
            {
                try
                {
                    return __args == null || __args.Length < 1 || !TakeIncoming(__args[0]);
                }
                catch (Exception ex)
                {
                    CoopChat.ErrorOnce("ChatService.Receive (SnsNet)", ex, FeatureId);
                    return true;
                }
            }
        }
    }

    /// <summary>Connects SnsNet to its co-op transport and clears its answers between game sessions.</summary>
    public sealed class SnsNetFeature : Feature
    {
        public override string Id => SnsNetCoop.FeatureId;

        public override void OnLoad(Harmony harmony)
        {
            if (!NetworkRole.CoopEnabled) return;
            SnsNet.SendToServer = SnsNetCoop.SendToServer;
            SnsNet.TransportReady = () => CoopChat.ClientReady;
        }

        public override void OnGameEnd(Game game) => SnsNet.Reset();

        public override string Describe()
            => !NetworkRole.CoopEnabled ? "single-player only (Coop not loaded)"
                : "co-op over Coop's chat: " + CoopChat.Status();
    }
}
