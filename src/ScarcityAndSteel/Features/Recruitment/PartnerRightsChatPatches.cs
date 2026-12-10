using System;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// The server's authority over recruiting-rights messages (Coop's ServerChatHandler.RouteMessage, game thread).
    /// A message carrying a tag is checked against the game (the sender plays the hero who may send it, the recipient
    /// plays the other hero, the fief exists and the owner holds it); a valid one is recorded (answers) and stamped as
    /// confirmed before Coop routes it, anything else is dropped with a chat note to its sender. Ordinary chat passes
    /// untouched.
    /// </summary>
    internal static class PartnerRightsServer
    {
        /// <summary>Returns false to drop the message (Coop's router then doesn't run).</summary>
        internal static bool Route(object handler, object[] args)
        {
            if (args == null || args.Length < 2 || args[1] == null) return true;
            var request = args[1];
            var text = CoopChat.SendText(request);
            if (!RightsChat.MightContainTag(text) || !RightsChat.TryParse(text, out var tag, out var shown)) return true;

            var peer = args[0];
            var senderController = CoopChat.SenderController(handler, peer);
            // An unregistered sender: Coop's router ignores the message itself.
            if (string.IsNullOrEmpty(senderController)) return true;

            var recipient = CoopChat.SendRecipient(request);
            if (!Settings.On(K.RecruitRightsPartnerRequests))
            {
                CoopChat.SendSystemNote(handler, peer, recipient,
                    "Recruiting rights: in-game answers are off in this campaign (recruit.rights.partner_requests); the partner policy setting decides.");
                return false;
            }

            if (CoopChat.SendChannel(request) != CoopChat.DirectChannel)
            {
                CoopChat.SendSystemNote(handler, peer, recipient,
                    "Recruiting rights: requests and answers go to one player; send them as a direct message.");
                return false;
            }

            var problem = RightsChat.Check(tag, Facts(tag, senderController, recipient));
            if (problem != RightsTagProblem.None)
            {
                Log.Info("[" + PartnerRightsFeature.FeatureId + "] dropped " + RightsChat.KindWord(tag.Kind) + " from " + senderController
                         + " (" + problem + ").");
                CoopChat.SendSystemNote(handler, peer, recipient, RightsChat.ProblemText(problem, tag.Kind));
                return false;
            }

            // Coop delivers direct messages only to a connected player and tells the sender otherwise: nothing to record.
            if (!CoopChat.RecipientConnected(handler, recipient)) return true;

            var confirmed = tag.AsConfirmed(PartnerRights.Today);
            var stamped = RightsChat.Compose(shown, confirmed, RightsChat.MaxMessageLength);
            var replacement = stamped == null ? null : CoopChat.WithSendText(request, stamped);
            if (replacement == null)
            {
                CoopChat.SendSystemNote(handler, peer, recipient, "Recruiting rights: the message could not be confirmed and was not sent.");
                return false;
            }

            if (confirmed.IsAnswer && PartnerRights.Apply(confirmed))
                Log.Info("[" + PartnerRightsFeature.FeatureId + "] " + confirmed.OwnerId + " " + RightsChat.KindWord(confirmed.Kind) + " "
                         + confirmed.RequesterId + " at " + confirmed.SettlementId + " (day " + confirmed.Day + ").");
            args[1] = replacement;
            return true;
        }

        private static RightsTagFacts Facts(RightsChatTag tag, string senderController, string recipientController)
        {
            var ask = tag.Kind == RightsMessageKind.Ask;
            var sender = Hero.Find(ask ? tag.RequesterId : tag.OwnerId);
            var other = Hero.Find(ask ? tag.OwnerId : tag.RequesterId);
            var owner = ask ? other : sender;
            var settlement = tag.IsAllFiefs ? null : Settlement.Find(tag.SettlementId);
            return new RightsTagFacts
            {
                SenderMatches = sender != null && sender.IsAlive && CoopChat.ControllerOf(sender) == senderController,
                RecipientMatches = other != null && other.IsAlive && !string.IsNullOrEmpty(recipientController)
                                   && CoopChat.ControllerOf(other) == recipientController,
                SettlementKnown = tag.IsAllFiefs || PartnerRights.IsFief(settlement),
                OwnerHoldsFief = owner != null && (tag.IsAllFiefs
                    ? PartnerRights.HoldsAnyFief(owner)
                    : settlement != null && PartnerRights.LordOf(settlement) == owner)
            };
        }
    }

    /// <summary>
    /// Server: the one prefix on Coop's chat router. Skill pool requests first (handled and always dropped, see
    /// <see cref="SkillRequestServer"/>); then recruiting-rights messages are validated, recorded and confirmed
    /// before Coop routes them. Ordinary chat passes untouched.
    /// </summary>
    [HarmonyPatch]
    internal static class ServerChatRoutePatch
    {
        private static bool Prepare()
        {
            var ready = CoopChat.PrepareServer();
            CoopChat.ServerHooked = ready;
            return ready;
        }

        private static MethodBase TargetMethod() => CoopChat.RouteMessageMethod;

        private static bool Prefix(object __instance, object[] __args)
        {
            // SnsNet's requests and queries (Infrastructure/SnsNetCoop): catches its own exceptions, never routed.
            var snsNet = SnsNetCoop.Route(__instance, __args);
            if (snsNet.HasValue) return snsNet.Value;

            // Catches its own exceptions; a message with a skill request tag is never routed.
            var skillRequest = SkillRequestServer.Route(__instance, __args);
            if (skillRequest.HasValue) return skillRequest.Value;

            try
            {
                return PartnerRightsServer.Route(__instance, __args);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("ServerChatHandler.RouteMessage", ex);
                return true;
            }
        }
    }

    /// <summary>
    /// Clients: the host's answers to skill pool requests reach the Skill pool window (<see cref="SkillRequestClient"/>);
    /// recruiting-rights tags are hidden, confirmed answers recorded and requests queued for the owner's pop-up.
    /// </summary>
    [HarmonyPatch]
    internal static class ClientChatReceivePatch
    {
        private static bool Prepare()
        {
            var ready = CoopChat.PrepareClientReceive();
            CoopChat.ClientHooked = ready;
            return ready;
        }

        private static MethodBase TargetMethod() => CoopChat.ReceiveMethod;

        private static void Prefix(object __instance, object[] __args)
        {
            try
            {
                CoopChat.Capture(__instance);
                SkillRequestClient.OnReceive(__args);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("ChatService.Receive (skill pool answers)", ex, SkillRequestServer.FeatureId);
            }

            try
            {
                PartnerRightsUi.OnReceive(__args);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("ChatService.Receive", ex);
            }
        }
    }

    /// <summary>Clients: remembers the session's chat service (to send direct messages).</summary>
    [HarmonyPatch]
    internal static class ClientChatInitializePatch
    {
        private static bool Prepare() => CoopChat.PrepareClientInitialize();

        private static MethodBase TargetMethod() => CoopChat.InitializeMethod;

        private static void Postfix(object __instance)
        {
            try
            {
                CoopChat.Capture(__instance);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("ChatService.Initialize", ex);
            }
        }
    }

    /// <summary>
    /// Clients: typed !grant / !refuse / !withdraw in a direct chat become answers instead of chat lines; "!march stop"
    /// in any channel ends a march together (Features/Coop, <see cref="ScarcityAndSteel.Features.Coop.CoopMarch"/>).
    /// </summary>
    [HarmonyPatch]
    internal static class ClientChatCommandPatch
    {
        private static bool Prepare()
        {
            var ready = CoopChat.PrepareChatBox();
            CoopChat.ChatBoxPrepared = ready;
            return ready;
        }

        private static MethodBase TargetMethod() => CoopChat.ActionSendMethod;

        private static bool Prefix(object __instance)
        {
            try
            {
                if (ScarcityAndSteel.Features.Coop.CoopMarch.TryHandleCommand(__instance)) return false;
                return !PartnerRightsUi.TryHandleCommand(__instance);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("ChatVM.ActionSend", ex);
                return true;
            }
        }
    }
}
