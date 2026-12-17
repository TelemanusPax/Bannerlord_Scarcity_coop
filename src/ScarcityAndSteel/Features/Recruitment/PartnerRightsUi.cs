using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// The players' side of in-game recruiting rights (co-op clients): the "Ask" and "Recruiting rights for other
    /// players" fief menu options, the owner's pop-up, the typed !grant / !refuse / !withdraw commands and the chat
    /// feedback. Nothing here changes campaign state: answers are only recorded when the server's confirmed message
    /// comes back (<see cref="OnReceive"/>).
    /// </summary>
    internal static class PartnerRightsUi
    {
        private const string FeatureId = PartnerRightsFeature.FeatureId;
        private const string AskOptionId = "sns_rights_ask";
        private const string ManageOptionId = "sns_rights_manage";
        private const string LordVariable = "SNS_RIGHTS_LORD";
        private const int MaxPending = 20;

        /// <summary>The menus of places with recruits, and the option after which ours stand: the one that opens the recruits.</summary>
        private static readonly Dictionary<string, string> Menus = new Dictionary<string, string>
        {
            { "town", "recruit_volunteers" },
            { "village", "recruit_volunteers" },
            { "castle", "taom_castle_recruit_volunteers" },
        };

        private static readonly TimeSpan AskCooldown = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan PopupWatchdog = TimeSpan.FromMinutes(3);

        private static readonly object Gate = new object();
        private static readonly List<PendingAsk> Pending = new List<PendingAsk>();
        private static readonly Dictionary<string, DateTime> AskedAt = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> LastAskedFief = new Dictionary<string, string>(StringComparer.Ordinal);
        private static bool _refreshMenu;
        private static DateTime _cooldownEnds;
        private static DateTime _popupShownAt;
        private static bool _popupOpen;
        private static bool _unconfirmedReported;

        private enum Choice
        {
            GrantHere,
            GrantAll,
            RefuseHere,
            RefuseAll,
            WithdrawHere,
            WithdrawAll
        }

        private sealed class PendingAsk
        {
            public string SettlementId;
            public string RequesterId;
        }

        internal static void Reset()
        {
            lock (Gate)
            {
                Pending.Clear();
                AskedAt.Clear();
                LastAskedFief.Clear();
                _refreshMenu = false;
                _cooldownEnds = DateTime.MinValue;
                _popupOpen = false;
                _unconfirmedReported = false;
            }
        }

        /// <summary>A co-op client with recruiting rights and in-game answers on, and Coop's chat hooked.</summary>
        private static bool Active()
            => NetworkRole.IsCoopClient && Settings.On(K.RecruitRights) && Settings.On(K.RecruitRightsPartnerRequests)
               && CoopChat.ClientHooked;

        /// <summary>What applies at the fief without its owner's answer: closed by the owner, else the campaign's default.</summary>
        private static string Fallback(Settlement settlement) => Fallback(FiefRecruiting.IsClosed(settlement));

        private static string Fallback(bool closed)
            => GameWorld.MiddleEarth
                ? closed ? RightsChat.ClosedFiefTextMiddleEarth : RightsChat.SimpleRuleText
                : closed ? RightsChat.ClosedFiefText : RightsChat.FallbackText(Policy());

        private static PartnerPolicy Policy() => RecruitingRights.PolicyFromSetting(Settings.Int(K.RecruitRightsPartnerPolicy));

        /// <summary>
        /// What applies at the fief once the answer in <paramref name="tag"/> (already recorded) is withdrawn: withdrawing
        /// one fief leaves the owner's all-fiefs answer in force there; withdrawing all leaves the policy.
        /// </summary>
        private static string AfterWithdraw(RightsChatTag tag)
        {
            if (tag.IsAllFiefs) return Fallback(FiefRecruiting.IsClosedByDefault(Hero.Find(tag.OwnerId)?.Clan));
            var allFiefs = PartnerRights.Table.Get(tag.OwnerId, tag.RequesterId, PartnerRightsTable.AllFiefs);
            if (allFiefs == PartnerDecision.None) return Fallback(Settlement.Find(tag.SettlementId));
            return GameWorld.MiddleEarth && allFiefs != PartnerDecision.Granted && allFiefs != PartnerDecision.Refused
                ? RightsChat.SimpleRuleText
                : RightsChat.AfterWithdrawText(allFiefs, Policy());
        }

        // ---------------------------------------------------------------- menus

        internal static void AddMenuOptions(CampaignGameStarter starter)
        {
            foreach (var pair in Menus)
            {
                var menu = pair.Key;
                if (menu == "castle" && !GameWorld.MiddleEarth) continue;
                var index = IndexAfter(starter, menu, pair.Value);
                starter.AddGameMenuOption(menu, AskOptionId, "{=!}Ask {" + LordVariable + "} for recruiting rights",
                    AskCondition, AskConsequence, false, index);
                starter.AddGameMenuOption(menu, ManageOptionId, "{=!}Recruiting rights for other players",
                    ManageCondition, ManageConsequence, false, index < 0 ? -1 : index + 1);
            }
        }

        private static int IndexAfter(CampaignGameStarter starter, string menuId, string optionId)
        {
            try
            {
                var options = starter.GetPresumedGameMenu(menuId)?.MenuOptions;
                if (options == null) return -1;
                var i = 0;
                foreach (var option in options)
                {
                    if (option?.IdString == optionId) return i + 1;
                    i++;
                }
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "menu index");
            }

            return -1;
        }

        private static bool AskCondition(MenuCallbackArgs args)
        {
            try
            {
                if (!Active()) return false;
                var settlement = Settlement.CurrentSettlement;
                var main = Hero.MainHero;
                var owner = PartnerRights.LordOf(settlement);
                if (!PartnerRights.IsFief(settlement) || main == null || owner == null || owner == main || !owner.IsAlive) return false;
                if (main.Clan != null && main.Clan == settlement.OwnerClan) return false;
                if (!PlayerHeroes.IsHumanPlayer(owner)) return false;
                var answer = PartnerRights.Lookup(owner, main, settlement);
                if (answer == PartnerDecision.Granted) return false;

                MBTextManager.SetTextVariable(LordVariable, owner.Name);
                args.optionLeaveType = GameMenuOption.LeaveType.Conversation;
                var ownerName = owner.Name.ToString();
                // Middle-earth's simpler rights have no clan tier (DECISIONS ME18).
                var minTier = GameWorld.MiddleEarth ? 0 : Settings.Int(K.RecruitRightsPlayerMinTier);
                var clanTier = main.Clan?.Tier ?? 0;
                if (clanTier < minTier) return Disabled(args, RecruitingRights.ClanTierMessage(minTier, clanTier));
                if (AtWar(main, settlement))
                    return Disabled(args, "You are at war with " + ownerName + "'s realm: nobody grants an enemy recruiting rights.");
                if (!CoopChat.ClientReady) return Disabled(args, "Coop's chat isn't ready yet; until then " + Fallback(settlement) + ".");
                if (CoolingDown(settlement))
                    return Disabled(args, "Request sent. " + ownerName + " answers in a pop-up; until then " + Fallback(settlement) + ".");

                var now = DescribeNow(RightsService.Decide(main, settlement, true));
                Tooltip(args, answer == PartnerDecision.Refused
                    ? ownerName + " refused you recruiting rights here (now: " + now + "). You can ask again."
                    : "Until " + ownerName + " answers, " + Fallback(settlement) + " (now: " + now + "). Nobody waits for the answer.");
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "ask option");
                return false;
            }
        }

        private static void AskConsequence(MenuCallbackArgs args)
        {
            try
            {
                var settlement = Settlement.CurrentSettlement;
                var main = Hero.MainHero;
                var owner = PartnerRights.LordOf(settlement);
                if (settlement == null || main == null || owner == null) return;
                var controller = CoopChat.ControllerOf(owner);
                if (string.IsNullOrEmpty(controller))
                {
                    Say(owner.Name + " isn't a player any more; " + Fallback(settlement) + ".", Colors.Yellow);
                    return;
                }

                var tag = new RightsChatTag
                {
                    Kind = RightsMessageKind.Ask,
                    SettlementId = settlement.StringId,
                    OwnerId = owner.StringId,
                    RequesterId = main.StringId
                };
                var text = RightsChat.Compose(RightsChat.AskText(settlement.Name?.ToString()), tag);
                if (text == null || !CoopChat.TrySendDirect(controller, text))
                {
                    Say("The request couldn't be sent; " + Fallback(settlement) + ".", Colors.Yellow);
                    return;
                }

                var now = DateTime.UtcNow;
                lock (Gate)
                {
                    AskedAt[settlement.StringId] = now;
                    _cooldownEnds = now + AskCooldown;
                }

                Say("Request sent to " + owner.Name + ". Until they answer, " + Fallback(settlement) + ".", Colors.Green);
                _refreshMenu = true;
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "ask");
            }
        }

        private static bool ManageCondition(MenuCallbackArgs args)
        {
            try
            {
                if (!Active()) return false;
                var settlement = Settlement.CurrentSettlement;
                var main = Hero.MainHero;
                if (!PartnerRights.IsFief(settlement) || main == null || PartnerRights.LordOf(settlement) != main) return false;
                if (CoopChat.OtherPlayers().Count == 0) return false;
                args.optionLeaveType = GameMenuOption.LeaveType.Manage;
                if (!CoopChat.ClientReady) return Disabled(args, "Coop's chat isn't ready yet.");
                Tooltip(args, "Grant or refuse the other players recruiting rights here or at all your fiefs, or withdraw an answer.");
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "manage option");
                return false;
            }
        }

        private static void ManageConsequence(MenuCallbackArgs args)
        {
            try
            {
                var settlement = Settlement.CurrentSettlement;
                var others = CoopChat.OtherPlayers();
                if (settlement == null || others.Count == 0) return;
                if (others.Count == 1)
                {
                    ShowAnswerChoice(others[0], settlement, false);
                    return;
                }

                var elements = new List<InquiryElement>();
                foreach (var hero in others)
                    elements.Add(new InquiryElement(hero, hero.Name?.ToString() ?? hero.StringId, new EmptyImageIdentifier()));
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "Recruiting rights at " + settlement.Name, "Which player do you answer?", elements, true, 1, 1,
                    "Choose", "Cancel", chosen =>
                    {
                        if (chosen != null && chosen.Count > 0 && chosen[0]?.Identifier is Hero hero)
                            ShowAnswerChoice(hero, settlement, false);
                    }, null));
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "manage");
            }
        }

        private static bool Disabled(MenuCallbackArgs args, string tooltip)
        {
            args.IsEnabled = false;
            Tooltip(args, tooltip);
            return true;
        }

        private static void Tooltip(MenuCallbackArgs args, string text) => args.Tooltip = new TextObject("{=!}" + text);

        private static bool AtWar(Hero hero, Settlement settlement)
        {
            var mine = hero.MapFaction;
            var theirs = settlement.MapFaction;
            return mine != null && theirs != null && mine != theirs && FactionManager.IsAtWarAgainstFaction(mine, theirs);
        }

        private static bool CoolingDown(Settlement settlement)
        {
            lock (Gate)
                return AskedAt.TryGetValue(settlement.StringId, out var at) && DateTime.UtcNow - at < AskCooldown;
        }

        /// <summary>The rights now, with what recruits cost: the premium (and in the paid band the fee) go to the lord.</summary>
        private static string DescribeNow(RightsDecision decision)
            => RecruitPricing.DescribeTerms(decision, RecruitPrices.CurrentRules().PremiumPercent);

        // ---------------------------------------------------------------- answering

        /// <summary>The owner's choice for one player and one of their fiefs (also used for a received request).</summary>
        private static void ShowAnswerChoice(Hero requester, Settlement settlement, bool asked)
        {
            var main = Hero.MainHero;
            if (main == null || requester == null || settlement == null) return;
            var requesterName = requester.Name?.ToString() ?? requester.StringId;
            var fief = settlement.Name?.ToString() ?? settlement.StringId;
            var table = PartnerRights.Table;
            var hasHere = table.TryGetExact(main.StringId, requester.StringId, settlement.StringId, out var here);
            var hasAll = table.TryGetExact(main.StringId, requester.StringId, PartnerRightsTable.AllFiefs, out var all);

            var description = (asked ? requesterName + " asks for the rights to recruit at " + fief + ".\n\n" : string.Empty)
                              + "Your answer at " + fief + ": " + State(hasHere ? here.Decision : PartnerDecision.None)
                              + ". At all your fiefs: " + State(hasAll ? all.Decision : PartnerDecision.None) + ".\n"
                              + "Without an answer " + Fallback(settlement) + ".\n\n"
                              + (asked ? "Closing this changes nothing. " : string.Empty)
                              + "You can change your answer later in the fief's menu or by typing !grant, !refuse or !withdraw "
                              + "(with a fief name or 'all') in a direct chat with " + requesterName + ".";

            var image = new EmptyImageIdentifier();
            var elements = new List<InquiryElement>
            {
                new InquiryElement(Choice.GrantHere, "Grant rights at " + fief, image),
                new InquiryElement(Choice.GrantAll, "Grant rights at all my fiefs", image),
                new InquiryElement(Choice.RefuseHere, "Refuse rights at " + fief, image)
            };
            if (!asked)
            {
                elements.Add(new InquiryElement(Choice.RefuseAll, "Refuse rights at all my fiefs", image));
                elements.Add(new InquiryElement(Choice.WithdrawHere, "Withdraw my answer at " + fief, image, hasHere,
                    hasHere ? "The answer for all your fiefs, else the campaign default, applies again here." : "You haven't answered for this fief."));
                elements.Add(new InquiryElement(Choice.WithdrawAll, "Withdraw all my answers to " + requesterName, image,
                    table.HasAny(main.StringId, requester.StringId), "The campaign default applies again at all your fiefs."));
            }

            _popupOpen = true;
            _popupShownAt = DateTime.UtcNow;
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                "Recruiting rights for " + requesterName, description, elements, true, 1, 1, "Answer", asked ? "Later" : "Cancel",
                chosen =>
                {
                    _popupOpen = false;
                    OnChosen(chosen, requester, settlement);
                },
                _ => _popupOpen = false), false, false);
        }

        private static string State(PartnerDecision decision)
            => decision == PartnerDecision.Granted ? "granted" : decision == PartnerDecision.Refused ? "refused" : "no answer";

        private static void OnChosen(List<InquiryElement> chosen, Hero requester, Settlement settlement)
        {
            try
            {
                if (chosen == null || chosen.Count == 0 || !(chosen[0]?.Identifier is Choice choice)) return;
                var here = settlement.StringId;
                const string all = PartnerRightsTable.AllFiefs;
                switch (choice)
                {
                    case Choice.GrantHere: SendAnswer(requester, here, RightsMessageKind.Grant); break;
                    case Choice.GrantAll: SendAnswer(requester, all, RightsMessageKind.Grant); break;
                    case Choice.RefuseHere: SendAnswer(requester, here, RightsMessageKind.Refuse); break;
                    case Choice.RefuseAll: SendAnswer(requester, all, RightsMessageKind.Refuse); break;
                    case Choice.WithdrawHere: SendAnswer(requester, here, RightsMessageKind.Withdraw); break;
                    case Choice.WithdrawAll: SendAnswer(requester, all, RightsMessageKind.Withdraw); break;
                }
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "answer");
            }
        }

        /// <summary>Sends the owner's answer; it counts once the server's confirmation comes back.</summary>
        private static bool SendAnswer(Hero requester, string settlementId, RightsMessageKind kind)
        {
            var main = Hero.MainHero;
            if (main == null || requester == null) return false;
            var controller = CoopChat.ControllerOf(requester);
            if (string.IsNullOrEmpty(controller))
            {
                Say(requester.Name + " isn't a player any more.", Colors.Yellow);
                return false;
            }

            var tag = new RightsChatTag
            {
                Kind = kind,
                SettlementId = settlementId,
                OwnerId = main.StringId,
                RequesterId = requester.StringId
            };
            var fief = settlementId == PartnerRightsTable.AllFiefs ? null : PartnerRights.NameOfSettlement(settlementId);
            var text = RightsChat.Compose(RightsChat.AnswerText(kind, fief), tag);
            if (text != null && CoopChat.TrySendDirect(controller, text)) return true;
            Say("The answer couldn't be sent.", Colors.Yellow);
            return false;
        }

        /// <summary>
        /// The chat box's send: <c>!grant</c>, <c>!refuse</c> or <c>!withdraw</c> [fief name | all] typed in a direct chat
        /// answers that player. True when handled (Coop must then not send the text as a chat line).
        /// </summary>
        internal static bool TryHandleCommand(object chatVm)
        {
            if (!Active()) return false;
            var text = CoopChat.WrittenText(chatVm);
            if (!RightsChat.TryParseCommand(text, out var kind, out var argument)) return false;
            var main = Hero.MainHero;
            if (main == null) return false;
            var command = "!" + RightsChat.KindWord(kind);

            if (!CoopChat.SelectedDirectChannel(chatVm, out var controller))
            {
                Say("Type " + command + " in a direct chat with the player you answer (choose their name in the chat).", Colors.Yellow);
                return true;
            }

            var requester = CoopChat.HeroOfController(controller);
            if (requester == null || requester == main)
            {
                Say("That player has no living character in this campaign.", Colors.Yellow);
                return true;
            }

            string settlementId;
            if (RightsChat.IsAllFiefsArgument(argument))
            {
                if (!PartnerRights.HoldsAnyFief(main))
                {
                    Say("You hold no town or village.", Colors.Yellow);
                    return true;
                }

                settlementId = PartnerRightsTable.AllFiefs;
            }
            else if (argument.Length == 0)
            {
                settlementId = DefaultFief(main, requester);
                if (settlementId == null)
                {
                    Say("Name the fief, or 'all': for example " + command + " all.", Colors.Yellow);
                    return true;
                }
            }
            else
            {
                var fiefs = new List<KeyValuePair<string, string>>();
                foreach (var fief in PartnerRights.OwnFiefs(main))
                    fiefs.Add(new KeyValuePair<string, string>(fief.StringId, fief.Name?.ToString()));
                var match = RightsChat.MatchFief(argument, fiefs, out settlementId);
                if (match == FiefMatch.NotFound)
                {
                    Say("You hold no town or village called '" + argument + "'.", Colors.Yellow);
                    return true;
                }

                if (match == FiefMatch.Ambiguous)
                {
                    Say("Several of your fiefs match '" + argument + "'; type more of the name.", Colors.Yellow);
                    return true;
                }
            }

            if (SendAnswer(requester, settlementId, kind)) CoopChat.SetWrittenText(chatVm, string.Empty);
            return true;
        }

        /// <summary>No fief named: the fief the owner stands in, else the one this player asked about last.</summary>
        private static string DefaultFief(Hero main, Hero requester)
        {
            var current = Settlement.CurrentSettlement;
            if (PartnerRights.IsFief(current) && PartnerRights.LordOf(current) == main) return current.StringId;
            lock (Gate)
            {
                if (!LastAskedFief.TryGetValue(requester.StringId, out var id)) return null;
                var settlement = Settlement.Find(id);
                return PartnerRights.IsFief(settlement) && PartnerRights.LordOf(settlement) == main ? id : null;
            }
        }

        // ---------------------------------------------------------------- receiving

        /// <summary>
        /// Coop's ChatService.Receive (client, game thread): hides the tag from the chat line, records confirmed answers
        /// and queues confirmed requests for the owner's pop-up. <paramref name="args"/> are Receive's arguments.
        /// </summary>
        internal static void OnReceive(object[] args)
        {
            var message = args == null || args.Length == 0 ? null : args[0];
            if (message == null) return;
            var text = CoopChat.ChatText(message);
            if (!RightsChat.MightContainTag(text) || !RightsChat.TryParse(text, out var tag, out var shown)) return;

            var fief = PartnerRights.NameOfSettlement(tag.SettlementId);
            var readable = shown.Length > 0 ? shown
                : tag.Kind == RightsMessageKind.Ask ? RightsChat.AskText(fief) : RightsChat.AnswerText(tag.Kind, fief);
            args[0] = CoopChat.WithChatText(message, readable);

            if (CoopChat.ChatChannel(message) != CoopChat.DirectChannel) return;
            var local = CoopChat.LocalControllerId();
            var sender = CoopChat.ChatSender(message);
            var mine = !string.IsNullOrEmpty(local) && sender == local;
            if (!tag.Confirmed)
            {
                if (mine) ReportUnconfirmed();
                return;
            }

            if (!Settings.On(K.RecruitRightsPartnerRequests)) return;
            var main = Hero.MainHero;
            if (tag.IsAnswer)
            {
                PartnerRights.Apply(tag);
                _refreshMenu = true;
                Feedback(tag, main);
                return;
            }

            if (main != null && tag.OwnerId == main.StringId && !mine) Enqueue(tag);
        }

        private static void Enqueue(RightsChatTag tag)
        {
            lock (Gate)
            {
                LastAskedFief[tag.RequesterId] = tag.SettlementId;
                var duplicate = false;
                foreach (var pending in Pending)
                    if (pending.SettlementId == tag.SettlementId && pending.RequesterId == tag.RequesterId) duplicate = true;
                if (!duplicate)
                {
                    if (Pending.Count >= MaxPending) Pending.RemoveAt(0);
                    Pending.Add(new PendingAsk { SettlementId = tag.SettlementId, RequesterId = tag.RequesterId });
                }
            }

            Say(PartnerRights.NameOf(Hero.Find(tag.RequesterId), tag.RequesterId) + " asks for recruiting rights at "
                + PartnerRights.NameOfSettlement(tag.SettlementId) + ". Answer in the pop-up (on the map), in the fief's menu, "
                + "or type !grant / !refuse in a direct chat. Until you answer, " + Fallback(Settlement.Find(tag.SettlementId)) + ".", Colors.Yellow);
        }

        private static void Feedback(RightsChatTag tag, Hero main)
        {
            if (main == null) return;
            var owner = PartnerRights.NameOf(Hero.Find(tag.OwnerId), tag.OwnerId);
            var requester = PartnerRights.NameOf(Hero.Find(tag.RequesterId), tag.RequesterId);
            if (main.StringId == tag.RequesterId)
            {
                var where = tag.IsAllFiefs ? "all " + owner + "'s fiefs" : PartnerRights.NameOfSettlement(tag.SettlementId);
                if (tag.Kind == RightsMessageKind.Grant) Say(owner + " granted you recruiting rights at " + where + ".", Colors.Green);
                else if (tag.Kind == RightsMessageKind.Refuse) Say(owner + " refused you recruiting rights at " + where + ".", Colors.Red);
                else Say(owner + " withdrew their answer for " + where + "; " + AfterWithdraw(tag) + ".", Colors.Yellow);
            }
            else if (main.StringId == tag.OwnerId)
            {
                var where = tag.IsAllFiefs ? "all your fiefs" : PartnerRights.NameOfSettlement(tag.SettlementId);
                if (tag.Kind == RightsMessageKind.Grant) Say("Recruiting rights at " + where + " granted to " + requester + ".", Colors.Green);
                else if (tag.Kind == RightsMessageKind.Refuse) Say("Recruiting rights at " + where + " refused to " + requester + ".", Colors.Green);
                else Say("Your answer to " + requester + " for " + where + " is withdrawn; " + AfterWithdraw(tag) + ".", Colors.Green);
            }
        }

        private static void ReportUnconfirmed()
        {
            if (_unconfirmedReported) return;
            _unconfirmedReported = true;
            Log.Warn("[" + FeatureId + "] the host returned a recruiting-rights message without confirming it; its chat check isn't running.");
            Say("The host didn't confirm your recruiting-rights message (Scarcity & Steel's chat check isn't running there, "
                + "e.g. another mod version), so nothing was recorded: " + Fallback(false) + ".", Colors.Yellow);
        }

        // ---------------------------------------------------------------- tick

        /// <summary>Every frame on a co-op client: menu refreshes and the owner's pending pop-ups.</summary>
        internal static void Tick()
        {
            try
            {
                var now = DateTime.UtcNow;
                if (_cooldownEnds != DateTime.MinValue && now >= _cooldownEnds)
                {
                    _cooldownEnds = DateTime.MinValue;
                    _refreshMenu = true;
                }

                if (_refreshMenu)
                {
                    _refreshMenu = false;
                    RefreshMenu();
                }

                if (_popupOpen && now - _popupShownAt > PopupWatchdog) _popupOpen = false;
                PendingAsk next;
                lock (Gate)
                {
                    if (Pending.Count == 0 || _popupOpen) return;
                    next = Pending[0];
                }

                if (!CanShowPopup()) return;
                lock (Gate) Pending.Remove(next);
                ShowRequest(next);
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "tick");
            }
        }

        private static bool CanShowPopup()
        {
            if (!Active() || !CampaignState.Started) return false;
            if (!(Game.Current?.GameStateManager?.ActiveState is MapState)) return false;
            if (Mission.Current != null) return false;
            if (Campaign.Current?.ConversationManager?.IsConversationInProgress == true) return false;
            return !InformationManager.IsAnyInquiryActive();
        }

        private static void ShowRequest(PendingAsk ask)
        {
            var main = Hero.MainHero;
            var settlement = Settlement.Find(ask.SettlementId);
            var requester = Hero.Find(ask.RequesterId);
            // Nothing to answer any more (the fief changed hands or the player is gone).
            if (main == null || requester == null || !requester.IsAlive || PartnerRights.LordOf(settlement) != main) return;
            ShowAnswerChoice(requester, settlement, true);
        }

        internal static void RefreshMenu()
        {
            if (!(Game.Current?.GameStateManager?.ActiveState is MapState)) return;
            var context = Campaign.Current?.CurrentMenuContext;
            var id = context?.GameMenu?.StringId;
            if (id != null && Menus.ContainsKey(id)) context.Refresh();
        }

        private static void Say(string text, Color color)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage(text, color));
            }
            catch
            {
                // UI not ready
            }
        }
    }
}
