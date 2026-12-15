using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// What the in-game recruiting-rights answers use from Bannerlord Coop (the same in v0.1.8 and v0.1.9), read by reflection
    /// so the mod keeps no compile-time reference to Coop:
    /// <list type="bullet">
    /// <item>players: PlayerManager.TryGetControlledObjectInfo (hero -> controller id);</item>
    /// <item>messages: NetworkSendChatMessage (client -> server) and NetworkChatMessage (server -> client);</item>
    /// <item>server: ServerChatHandler.RouteMessage, its playerManager and SendSystemMessage;</item>
    /// <item>client: ChatService.Initialize / Receive, its network (SendAll) and controllerIdProvider;</item>
    /// <item>chat box: ChatVM.ActionSend, WrittenText and the selected channel (typed !grant / !refuse).</item>
    /// </list>
    /// Each group resolves once. A missing group is reported once in the log and the parts that need it stay off; the
    /// partner policy setting then keeps deciding, exactly as without this feature.
    /// The skill pool's co-op requests (Features/Skills, SkillRequestServer / SkillRequestClient) use the same channel:
    /// the same router and receive hooks, the player registry and the server's system notes.
    /// </summary>
    internal static class CoopChat
    {
        internal const string FeatureId = "recruit.rights.partner";

        /// <summary>Coop's ChatChannel.Direct.</summary>
        internal const int DirectChannel = 1;

        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const string Fallback = "in-game recruiting-rights answers are off and the partner policy setting decides";

        private static readonly object Gate = new object();
        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);

        // Players
        private static bool _playersResolved;
        private static MethodInfo _controlInfo;
        private static FieldInfo _controlId;

        // Messages
        private static bool _messagesResolved;
        private static bool _messagesOk;
        private static Type _sendType;
        private static Type _chatType;
        private static Type _channelType;
        private static FieldInfo _sendChannel;
        private static FieldInfo _sendRecipient;
        private static FieldInfo _sendText;
        private static ConstructorInfo _sendCtor;
        private static FieldInfo _chatChannel;
        private static FieldInfo _chatSender;
        private static FieldInfo _chatSenderName;
        private static FieldInfo _chatRecipient;
        private static FieldInfo _chatRecipientName;
        private static FieldInfo _chatText;
        private static ConstructorInfo _chatCtor;

        // Server
        private static bool _serverResolved;
        private static MethodInfo _route;
        private static FieldInfo _serverPlayers;
        private static MethodInfo _playerByPeer;
        private static MethodInfo _playerByController;
        private static MethodInfo _peerByController;
        private static FieldInfo _playerControllerId;
        private static MethodInfo _systemMessage;

        // Client
        private static bool _clientResolved;
        private static MethodInfo _receive;
        private static MethodInfo _initialize;
        private static FieldInfo _clientNetwork;
        private static MethodInfo _sendAll;
        private static FieldInfo _clientControllerProvider;
        private static PropertyInfo _localControllerId;
        private static object _chatService;

        // Chat box
        private static bool _chatBoxResolved;
        private static MethodInfo _actionSend;
        private static PropertyInfo _writtenText;
        private static FieldInfo _selectedChannel;
        private static PropertyInfo _channelControllerId;
        private static PropertyInfo _channelIsDirect;

        internal static MethodInfo RouteMessageMethod => _route;
        internal static MethodInfo ReceiveMethod => _receive;
        internal static MethodInfo InitializeMethod => _initialize;
        internal static MethodInfo ActionSendMethod => _actionSend;

        /// <summary>The server-side router is patched (validates and confirms tagged messages).</summary>
        internal static bool ServerHooked { get; set; }

        /// <summary>The client-side receive hook is patched (records confirmed answers, shows requests).</summary>
        internal static bool ClientHooked { get; set; }

        /// <summary>
        /// The chat box's send is patched: typed commands (!grant, !refuse, !withdraw, !march stop) are read instead of
        /// sent.
        /// </summary>
        internal static bool ChatBoxHooked
        {
            get
            {
                if (!ChatBoxPrepared || _actionSend == null) return false;
                if (_chatBoxHooked.HasValue) return _chatBoxHooked.Value;
                try
                {
                    // Prepare only says the method was found: Harmony can still fail to apply the prefix (FeatureHost
                    // logs that and carries on), and then nothing reads the typed commands.
                    var patches = Harmony.GetPatchInfo(_actionSend);
                    _chatBoxHooked = patches != null && patches.Prefixes.Any(p => p.PatchMethod?.DeclaringType == typeof(ClientChatCommandPatch));
                }
                catch (Exception ex)
                {
                    ErrorOnce("chat box hook check", ex);
                    _chatBoxHooked = false;
                }

                return _chatBoxHooked.Value;
            }
        }

        /// <summary>Set by the chat box patch's Prepare: Coop's chat box send method was found.</summary>
        internal static bool ChatBoxPrepared { get; set; }

        private static bool? _chatBoxHooked;

        /// <summary>This client can send direct chat messages and read what it receives.</summary>
        internal static bool ClientReady
        {
            get
            {
                lock (Gate) return ClientHooked && _chatService != null && _sendAll != null;
            }
        }

        // ---------------------------------------------------------------- preparation (Harmony Prepare)

        // Harmony runs these once, while the module loads (FeatureHost.Load in OnSubModuleLoad). No Coop session exists
        // then, because players host or join later from Coop's menu, so they ask whether Coop is loaded and never for a
        // role (CoopActive, IsCoopServer and IsCoopClient follow the session). Coop calls the hooked methods only inside
        // a session, where the role is known.
        internal static bool PrepareServer()
            => NetworkRole.CoopEnabled && Players() && Server();

        internal static bool PrepareClientReceive()
            => NetworkRole.CoopEnabled && Players() && Client();

        internal static bool PrepareClientInitialize()
            => NetworkRole.CoopEnabled && Players() && Client();

        internal static bool PrepareChatBox()
            => NetworkRole.CoopEnabled && Players() && Client() && ChatBox();

        /// <summary>Reports a missing part of Coop once.</summary>
        internal static void Unavailable(string part, string consequence = Fallback, string feature = FeatureId)
        {
            bool first;
            lock (Gate) first = Reported.Add("missing:" + part);
            if (first) Log.Warn("[" + feature + "] Coop's " + part + " was not found (another Coop version?); " + consequence + ".");
        }

        /// <summary>Logs an exception from a hook the first time it happens at that place; Coop's own code then carries on.</summary>
        internal static void ErrorOnce(string where, Exception ex, string feature = FeatureId)
        {
            bool first;
            lock (Gate) first = Reported.Add("error:" + where);
            if (first) Log.Error(feature, ex, where);
            else Log.Debug("[" + feature + "] " + where + " failed again: " + ex.GetType().Name + ": " + ex.Message);
        }

        private static Type FindType(string fullName)
        {
            try
            {
                return AccessTools.TypeByName(fullName);
            }
            catch
            {
                return null;
            }
        }

        private static bool Players()
        {
            lock (Gate)
            {
                if (_playersResolved) return _controlInfo != null;
                _playersResolved = true;
                try
                {
                    var manager = FindType("GameInterface.Services.Players.PlayerManager");
                    var method = manager?.GetMethods(BindingFlags.Public | BindingFlags.Static)
                        .FirstOrDefault(m => m.Name == "TryGetControlledObjectInfo" && m.ReturnType == typeof(bool)
                                             && m.GetParameters().Length == 2
                                             && m.GetParameters()[0].ParameterType == typeof(object)
                                             && m.GetParameters()[1].ParameterType.IsByRef);
                    var field = method?.GetParameters()[1].ParameterType.GetElementType()?.GetField("ObjectControllerId");
                    if (method != null && field != null && field.FieldType == typeof(string))
                    {
                        _controlInfo = method;
                        _controlId = field;
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(FeatureId, ex, "resolve Coop player registry");
                }

                if (_controlInfo == null) Unavailable("player registry (PlayerManager.TryGetControlledObjectInfo)");
                return _controlInfo != null;
            }
        }

        private static bool Messages()
        {
            lock (Gate)
            {
                if (_messagesResolved) return _messagesOk;
                _messagesResolved = true;
                try
                {
                    _sendType = FindType("GameInterface.Services.Chat.Messages.NetworkSendChatMessage");
                    _chatType = FindType("GameInterface.Services.Chat.Messages.NetworkChatMessage");
                    _sendChannel = _sendType?.GetField("Channel");
                    _sendRecipient = _sendType?.GetField("RecipientControllerId");
                    _sendText = _sendType?.GetField("Text");
                    _channelType = _sendChannel?.FieldType;
                    _chatChannel = _chatType?.GetField("Channel");
                    _chatSender = _chatType?.GetField("SenderControllerId");
                    _chatSenderName = _chatType?.GetField("SenderName");
                    _chatRecipient = _chatType?.GetField("RecipientControllerId");
                    _chatRecipientName = _chatType?.GetField("RecipientName");
                    _chatText = _chatType?.GetField("Text");
                    if (_channelType != null && _channelType.IsEnum && _chatChannel?.FieldType == _channelType
                        && Enum.IsDefined(_channelType, Enum.ToObject(_channelType, DirectChannel))
                        && Enum.GetName(_channelType, Enum.ToObject(_channelType, DirectChannel)) == "Direct")
                    {
                        var s = typeof(string);
                        _sendCtor = _sendType.GetConstructor(Members, null, new[] { _channelType, s, s }, null);
                        _chatCtor = _chatType.GetConstructor(Members, null, new[] { _channelType, s, s, s, s, s }, null);
                    }

                    _messagesOk = _sendCtor != null && _chatCtor != null && IsString(_sendRecipient) && IsString(_sendText)
                                  && IsString(_chatSender) && IsString(_chatSenderName) && IsString(_chatRecipient)
                                  && IsString(_chatRecipientName) && IsString(_chatText);
                }
                catch (Exception ex)
                {
                    _messagesOk = false;
                    Log.Error(FeatureId, ex, "resolve Coop chat messages");
                }

                if (!_messagesOk) Unavailable("chat messages (NetworkSendChatMessage / NetworkChatMessage)");
                return _messagesOk;
            }
        }

        private static bool IsString(FieldInfo field) => field != null && field.FieldType == typeof(string);

        private static bool Server()
        {
            if (!Messages()) return false;
            lock (Gate)
            {
                if (_serverResolved) return _route != null;
                _serverResolved = true;
                try
                {
                    var handler = FindType("Coop.Core.Server.Services.Chat.Handlers.ServerChatHandler");
                    var route = handler?.GetMethods(Members).FirstOrDefault(m => m.Name == "RouteMessage"
                        && m.GetParameters().Length == 2 && m.GetParameters()[1].ParameterType == _sendType);
                    var players = handler == null ? null : AccessTools.Field(handler, "playerManager");
                    var methods = players?.FieldType.GetMethods() ?? new MethodInfo[0];
                    var peerType = route?.GetParameters()[0].ParameterType;
                    _playerByPeer = methods.FirstOrDefault(m => IsTryGet(m, "TryGetPlayer", peerType));
                    _playerByController = methods.FirstOrDefault(m => IsTryGet(m, "TryGetPlayer", typeof(string)));
                    _peerByController = methods.FirstOrDefault(m => IsTryGet(m, "TryGetPeer", typeof(string)));
                    _playerControllerId = _playerByPeer?.GetParameters()[1].ParameterType.GetElementType()?.GetField("ControllerId");
                    _systemMessage = handler?.GetMethods(Members).FirstOrDefault(m => m.Name == "SendSystemMessage"
                        && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == peerType
                        && m.GetParameters()[1].ParameterType == typeof(string) && m.GetParameters()[2].ParameterType == typeof(string));
                    if (route != null && players != null && _playerByPeer != null && _playerByController != null
                        && _peerByController != null && IsString(_playerControllerId))
                    {
                        _route = route;
                        _serverPlayers = players;
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(FeatureId, ex, "resolve Coop server chat");
                }

                if (_route == null) Unavailable("server chat router (ServerChatHandler.RouteMessage)");
                else if (_systemMessage == null)
                    Log.Warn("[" + FeatureId + "] Coop's ServerChatHandler.SendSystemMessage was not found; refused recruiting-rights messages are only logged.");
                return _route != null;
            }
        }

        private static bool IsTryGet(MethodInfo method, string name, Type key)
        {
            if (method.Name != name || method.ReturnType != typeof(bool) || key == null) return false;
            var parameters = method.GetParameters();
            return parameters.Length == 2 && parameters[0].ParameterType == key && parameters[1].ParameterType.IsByRef;
        }

        private static bool Client()
        {
            if (!Messages()) return false;
            lock (Gate)
            {
                if (_clientResolved) return _receive != null;
                _clientResolved = true;
                try
                {
                    var service = FindType("GameInterface.Services.Chat.ChatService");
                    if (service != null)
                    {
                        var receive = service.GetMethod("Receive", Members, null, new[] { _chatType }, null);
                        var initialize = service.GetMethod("Initialize", Members, null, Type.EmptyTypes, null);
                        var network = AccessTools.Field(service, "network");
                        var sendAll = network?.FieldType.GetMethods().FirstOrDefault(m => m.Name == "SendAll"
                            && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsAssignableFrom(_sendType));
                        if (receive != null && initialize != null && sendAll != null)
                        {
                            _receive = receive;
                            _initialize = initialize;
                            _clientNetwork = network;
                            _sendAll = sendAll;
                            _clientControllerProvider = AccessTools.Field(service, "controllerIdProvider");
                            var property = _clientControllerProvider?.FieldType.GetProperty("ControllerId");
                            if (property != null && property.PropertyType == typeof(string)) _localControllerId = property;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(FeatureId, ex, "resolve Coop client chat");
                }

                if (_receive == null) Unavailable("client chat service (ChatService.Receive / Initialize / network)");
                return _receive != null;
            }
        }

        private static bool ChatBox()
        {
            lock (Gate)
            {
                if (_chatBoxResolved) return _actionSend != null;
                _chatBoxResolved = true;
                try
                {
                    var vm = FindType("GameInterface.Services.Chat.ChatVM");
                    var send = vm?.GetMethod("ActionSend", Members, null, Type.EmptyTypes, null);
                    var text = vm?.GetProperty("WrittenText", Members);
                    var selected = vm == null ? null : AccessTools.Field(vm, "selectedChannel");
                    var controller = selected?.FieldType.GetProperty("ControllerId", Members);
                    var direct = selected?.FieldType.GetProperty("IsDirect", Members);
                    if (send != null && text != null && text.PropertyType == typeof(string) && text.CanRead && text.CanWrite
                        && controller != null && controller.PropertyType == typeof(string)
                        && direct != null && direct.PropertyType == typeof(bool))
                    {
                        _actionSend = send;
                        _writtenText = text;
                        _selectedChannel = selected;
                        _channelControllerId = controller;
                        _channelIsDirect = direct;
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(FeatureId, ex, "resolve Coop chat box");
                }

                if (_actionSend == null)
                    Unavailable("chat box (ChatVM.ActionSend)", "typed !grant / !refuse commands are off (the pop-up and the fief menu still work)");
                return _actionSend != null;
            }
        }

        // ---------------------------------------------------------------- players

        /// <summary>The Coop controller id of the player controlling <paramref name="hero"/>, or null (AI or unknown).</summary>
        internal static string ControllerOf(Hero hero) => ControllerOfObject(hero);

        /// <summary>
        /// The Coop controller id of the player whose clan this is (the player controlling its leader, else the player
        /// Coop registered the clan to), or null.
        /// </summary>
        internal static string ControllerOfClan(Clan clan) => ControllerOfObject(clan);

        private static string ControllerOfObject(object obj)
        {
            if (obj == null || !Players()) return null;
            var args = new[] { obj, null };
            if (!(bool)_controlInfo.Invoke(null, args) || args[1] == null) return null;
            return _controlId.GetValue(args[1]) as string;
        }

        /// <summary>The living hero a controller id plays, or null.</summary>
        internal static Hero HeroOfController(string controllerId)
        {
            if (string.IsNullOrEmpty(controllerId)) return null;
            foreach (var hero in OtherPlayers(includeLocal: true))
                if (ControllerOf(hero) == controllerId) return hero;
            return null;
        }

        /// <summary>Living heroes controlled by human players, the local player's own hero excluded unless asked for.</summary>
        internal static List<Hero> OtherPlayers(bool includeLocal = false)
        {
            var result = new List<Hero>();
            var main = NetworkRole.HasLocalPlayer ? Hero.MainHero : null;
            foreach (var hero in Hero.AllAliveHeroes)
            {
                if (hero == null || (!includeLocal && hero == main)) continue;
                if (PlayerHeroes.IsHumanPlayer(hero)) result.Add(hero);
            }

            return result;
        }

        // ---------------------------------------------------------------- messages

        internal static string SendText(object message) => _sendText?.GetValue(message) as string;

        internal static string SendRecipient(object message) => _sendRecipient?.GetValue(message) as string;

        internal static int SendChannel(object message) => Convert.ToInt32(_sendChannel.GetValue(message));

        /// <summary>A copy of a client's message with another text (same channel and recipient).</summary>
        internal static object WithSendText(object message, string text)
            => _sendCtor.Invoke(new[] { _sendChannel.GetValue(message), _sendRecipient.GetValue(message), text });

        internal static string ChatText(object message) => _chatText?.GetValue(message) as string;

        internal static string ChatSender(object message) => _chatSender?.GetValue(message) as string;

        internal static string ChatRecipient(object message) => _chatRecipient?.GetValue(message) as string;

        internal static int ChatChannel(object message) => Convert.ToInt32(_chatChannel.GetValue(message));

        /// <summary>A server-authored line (Coop's ChatChannel.System, matched by name; only the server sends those).</summary>
        internal static bool IsSystemMessage(object message)
        {
            var value = message == null ? null : _chatChannel?.GetValue(message);
            return value != null && value.GetType().IsEnum && Enum.GetName(value.GetType(), value) == "System";
        }

        /// <summary>A copy of a received chat line with another text (what the player reads).</summary>
        internal static object WithChatText(object message, string text)
            => _chatCtor.Invoke(new[]
            {
                _chatChannel.GetValue(message), _chatSender.GetValue(message), _chatSenderName.GetValue(message),
                _chatRecipient.GetValue(message), _chatRecipientName.GetValue(message), text
            });

        // ---------------------------------------------------------------- server

        /// <summary>Controller id of the registered player behind a peer, as Coop's router sees the sender.</summary>
        internal static string SenderController(object handler, object peer)
        {
            var players = _serverPlayers?.GetValue(handler);
            if (players == null || peer == null) return null;
            var args = new[] { peer, null };
            if (!(bool)_playerByPeer.Invoke(players, args) || args[1] == null) return null;
            return _playerControllerId.GetValue(args[1]) as string;
        }

        /// <summary>The recipient is a registered player with a connected peer (Coop delivers direct messages only then).</summary>
        internal static bool RecipientConnected(object handler, string controllerId)
        {
            var players = _serverPlayers?.GetValue(handler);
            if (players == null || string.IsNullOrEmpty(controllerId)) return false;
            var player = new object[] { controllerId, null };
            if (!(bool)_playerByController.Invoke(players, player) || player[1] == null) return false;
            var peer = new object[] { controllerId, null };
            return (bool)_peerByController.Invoke(players, peer) && peer[1] != null;
        }

        /// <summary>
        /// Coop's own "[Chat] ..." system line to the sender of a message the server dropped. Without Coop's
        /// SendSystemMessage the text is only logged (tagged with <paramref name="feature"/>).
        /// </summary>
        internal static void SendSystemNote(object handler, object peer, string recipientControllerId, string text, string feature = FeatureId)
        {
            if (_systemMessage == null || handler == null || peer == null)
            {
                Log.Info("[" + feature + "] " + text);
                return;
            }

            _systemMessage.Invoke(handler, new[] { peer, recipientControllerId ?? string.Empty, text });
        }

        // ---------------------------------------------------------------- client

        internal static void Capture(object chatService)
        {
            if (chatService == null) return;
            lock (Gate) _chatService = chatService;
        }

        internal static void Release()
        {
            lock (Gate) _chatService = null;
        }

        /// <summary>The local player's controller id (Coop's controller id provider; else the main hero's controller).</summary>
        internal static string LocalControllerId()
        {
            object service;
            lock (Gate) service = _chatService;
            try
            {
                var provider = service == null ? null : _clientControllerProvider?.GetValue(service);
                var id = provider == null ? null : _localControllerId?.GetValue(provider) as string;
                if (!string.IsNullOrEmpty(id)) return id;
            }
            catch (Exception ex)
            {
                ErrorOnce("local controller id", ex);
            }

            return NetworkRole.HasLocalPlayer ? ControllerOf(Hero.MainHero) : null;
        }

        /// <summary>Sends a direct chat message through the server, like the chat box does. False if it couldn't be sent.</summary>
        internal static bool TrySendDirect(string recipientControllerId, string text)
            => !string.IsNullOrEmpty(recipientControllerId) && TrySend(recipientControllerId, text);

        /// <summary>
        /// Sends a message meant only for the server's own hook (a skill pool request): direct channel, no recipient.
        /// The hook handles and drops it; a server without the hook answers "Choose a player before sending a direct
        /// message." and delivers it to nobody. False if it couldn't be sent.
        /// </summary>
        internal static bool TrySendToServer(string text) => TrySend(string.Empty, text);

        private static bool TrySend(string recipientControllerId, string text)
        {
            if (string.IsNullOrEmpty(text) || _sendCtor == null) return false;
            object service;
            lock (Gate) service = _chatService;
            var network = service == null ? null : _clientNetwork?.GetValue(service);
            if (network == null || _sendAll == null) return false;
            var message = _sendCtor.Invoke(new object[] { Enum.ToObject(_channelType, DirectChannel), recipientControllerId ?? string.Empty, text });
            _sendAll.Invoke(network, new[] { message });
            return true;
        }

        // ---------------------------------------------------------------- chat box

        internal static string WrittenText(object chatVm) => _writtenText?.GetValue(chatVm, null) as string;

        internal static void SetWrittenText(object chatVm, string text) => _writtenText?.SetValue(chatVm, text ?? string.Empty, null);

        /// <summary>The chat box's selected channel: direct or not, and the other player's controller id when direct.</summary>
        internal static bool SelectedDirectChannel(object chatVm, out string controllerId)
        {
            controllerId = null;
            var channel = _selectedChannel?.GetValue(chatVm);
            if (channel == null || !(bool)_channelIsDirect.GetValue(channel, null)) return false;
            controllerId = _channelControllerId.GetValue(channel, null) as string;
            return !string.IsNullOrEmpty(controllerId);
        }

        internal static string Status()
            => "chat hooks: server " + (ServerHooked ? "on" : "off") + ", client " + (ClientHooked ? "on" : "off")
               + (ClientReady ? " (ready)" : string.Empty);
    }
}
