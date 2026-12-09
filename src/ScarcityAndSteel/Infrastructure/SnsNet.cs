using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Coop;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>A player's request or query as the authority receives it.</summary>
    public sealed class SnsRequest
    {
        public SnsRequest(string topic, string key, string body, Hero sender, bool isLocal)
        {
            Topic = topic ?? "";
            Key = key ?? "";
            Body = body ?? "";
            Sender = sender;
            IsLocal = isLocal;
        }

        public string Topic { get; }

        /// <summary>What the request is about, for example a settlement's StringId.</summary>
        public string Key { get; }

        /// <summary>The request's data, for example "0.25".</summary>
        public string Body { get; }

        /// <summary>
        /// The player's hero who sent it: <c>Hero.MainHero</c> in single-player, in co-op the hero Coop has registered for
        /// the sender. Null when the sender can't be told: refuse then.
        /// </summary>
        public Hero Sender { get; }

        /// <summary>Handled inside the player's own game (single-player), not received over the network.</summary>
        public bool IsLocal { get; }
    }

    /// <summary>
    /// The mod's own messages between a player's game and the authority (the single-player game, or Coop's server).
    /// Coop has no channel for a mod's data (DEV_GUIDE 5), so in co-op these travel over Coop's chat as tagged lines
    /// (<see cref="SnsWire"/>) that the chat box never shows.
    /// <list type="bullet">
    /// <item><b>Requests</b>: a player's choice (a tax slider, a decree). <see cref="Send"/> in the player's game;
    /// the handler registered with <see cref="OnRequest"/> runs on the authority, checks the sender may do it and
    /// applies it, through synchronised vanilla APIs or its own saved state. Its refusal text reaches the player.</item>
    /// <item><b>Queries</b>: state the authority keeps that a player's game needs to show (a window's numbers).
    /// <see cref="Query"/> in the player's game; the handler registered with <see cref="OnQuery"/> answers on the
    /// authority; the answer is kept in <see cref="Cached"/> and announced by <see cref="StateReceived"/>.</item>
    /// </list>
    /// In single-player both run at once, inside the call. There is no push from the server: a player's game has the
    /// authority's state from the save it loaded on joining, plus what its queries brought back. Register handlers on
    /// every machine (in <c>OnGameStart</c> or <c>OnCampaignGameStart</c>); they run only on the authority. Handlers
    /// run on the game thread. Topics are short, dot-separated and owned by one area, for example "food.slaughter".
    /// </summary>
    public static class SnsNet
    {
        /// <summary>Returns null when the request was accepted and applied, else the reason shown to the player.</summary>
        public delegate string RequestHandler(SnsRequest request);

        /// <summary>Returns the state to send back (any text; null or empty for none).</summary>
        public delegate string QueryHandler(SnsRequest request);

        private const string FeatureId = "net";
        private static readonly Dictionary<string, RequestHandler> Requests = new Dictionary<string, RequestHandler>(StringComparer.Ordinal);
        private static readonly Dictionary<string, QueryHandler> Queries = new Dictionary<string, QueryHandler>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> Answers = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly object Gate = new object();

        /// <summary>
        /// Co-op transport, set while Coop's chat can carry the mod's lines (a player's game in a session): sends one
        /// message to the server and returns null, or the reason it couldn't.
        /// </summary>
        internal static Func<SnsWireMessage, string> SendToServer { get; set; }

        /// <summary>Co-op transport: whether it can send right now (Coop's chat hooked and running).</summary>
        internal static Func<bool> TransportReady { get; set; }

        /// <summary>Raised on the game thread when a query's answer arrives (topic, key).</summary>
        public static event Action<string, string> StateReceived;

        /// <summary>
        /// True where <see cref="Send"/> and <see cref="Query"/> can reach the authority: always in single-player, and in
        /// a co-op player's game while Coop's chat is hooked.
        /// </summary>
        public static bool Available
        {
            get
            {
                if (!NetworkRole.IsCoopClient) return !NetworkRole.IsCoopServer;
                var ready = TransportReady;
                return SendToServer != null && (ready == null || ready());
            }
        }

        public static void OnRequest(string topic, RequestHandler handler)
        {
            if (string.IsNullOrEmpty(topic) || handler == null) return;
            lock (Gate) Requests[topic] = handler;
        }

        public static void OnQuery(string topic, QueryHandler handler)
        {
            if (string.IsNullOrEmpty(topic) || handler == null) return;
            lock (Gate) Queries[topic] = handler;
        }

        /// <summary>
        /// From a player's game. Single-player: runs the handler now and returns its result (null = applied). Co-op:
        /// sends the request to the host and returns null; a refusal later shows as a message. Returns the reason when
        /// the request can't be handled or sent at all.
        /// </summary>
        public static string Send(string topic, string key, string body)
        {
            if (NetworkRole.IsCoopServer) return "the server has no player of its own";
            if (!NetworkRole.IsCoopClient)
                return HandleRequest(new SnsRequest(topic, key, body, Hero.MainHero, isLocal: true));

            var send = SendToServer;
            if (send == null) return "Scarcity & Steel can't reach the host's game in this session (see its log)";
            return send(new SnsWireMessage { Kind = SnsWireKind.Request, Id = NextId(), Topic = topic, Key = key, Body = body });
        }

        /// <summary>
        /// From a player's game: asks the authority for a topic's state. Single-player: answered now, inside the call
        /// (<see cref="StateReceived"/> is raised before it returns). Co-op: the answer arrives later. Meanwhile
        /// <see cref="Cached"/> keeps the last answer.
        /// </summary>
        public static void Query(string topic, string key)
        {
            if (NetworkRole.IsCoopServer) return;
            if (!NetworkRole.IsCoopClient)
            {
                var answer = HandleQuery(new SnsRequest(topic, key, "", Hero.MainHero, isLocal: true));
                Store(topic, key, answer);
                return;
            }

            var send = SendToServer;
            if (send == null) return;
            var problem = send(new SnsWireMessage { Kind = SnsWireKind.Query, Id = NextId(), Topic = topic, Key = key });
            if (problem != null) Log.Debug("[" + FeatureId + "] query " + topic + "/" + key + " not sent: " + problem);
        }

        /// <summary>The last answer to a query for this topic and key in this game session, or null.</summary>
        public static string Cached(string topic, string key)
        {
            lock (Gate) return Answers.TryGetValue(topic + "\n" + key, out var value) ? value : null;
        }

        /// <summary>Authority: runs a request's handler. Never throws; returns the refusal text or null.</summary>
        internal static string HandleRequest(SnsRequest request)
        {
            RequestHandler handler;
            lock (Gate) Requests.TryGetValue(request.Topic, out handler);
            if (handler == null) return "nothing in this game handles '" + request.Topic + "' (different Scarcity & Steel versions?)";
            if (request.Sender == null) return "the host couldn't tell which player sent this";
            try
            {
                return handler(request);
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "handling " + request.Topic + " for " + request.Key);
                return "the request hit an error in the host's game (see its Scarcity & Steel log)";
            }
        }

        /// <summary>Authority: runs a query's handler. Never throws; null when there is nothing to send.</summary>
        internal static string HandleQuery(SnsRequest request)
        {
            QueryHandler handler;
            lock (Gate) Queries.TryGetValue(request.Topic, out handler);
            if (handler == null) return null;
            try
            {
                return handler(request);
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "answering " + request.Topic + " for " + request.Key);
                return null;
            }
        }

        /// <summary>A player's game: an answer or state from the server (called on the game thread).</summary>
        internal static void Receive(SnsWireMessage message)
        {
            if (message == null) return;
            if (message.Kind == SnsWireKind.State)
            {
                Store(message.Topic, message.Key, message.Body);
            }
            else if (message.Kind == SnsWireKind.Answer && !string.IsNullOrEmpty(message.Body))
            {
                InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: " + message.Body, Colors.Red));
            }
        }

        /// <summary>Forgets every answer (a new game session).</summary>
        internal static void Reset()
        {
            lock (Gate) Answers.Clear();
        }

        private static void Store(string topic, string key, string value)
        {
            lock (Gate)
            {
                if (value == null) Answers.Remove(topic + "\n" + key);
                else Answers[topic + "\n" + key] = value;
            }

            try
            {
                StateReceived?.Invoke(topic, key);
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "a StateReceived handler for " + topic);
            }
        }

        private static int _nextId;

        private static string NextId() => System.Threading.Interlocked.Increment(ref _nextId).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
