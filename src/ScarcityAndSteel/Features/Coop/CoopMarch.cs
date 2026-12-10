using System;
using Helpers;
using ScarcityAndSteel.Core.Coop;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// "March together" on the follower's machine (co-op clients only; nothing saved or sent to the server). The state
    /// lives for this session only: picking the line in Coop's player conversation records the leader; when the
    /// conversation is over each check runs <see cref="MarchRules.Decide"/> and carries out its one action with the calls
    /// the player's own clicks make for their own party (follow click, click on a battle, click on the own party).
    /// Coop sends those orders to the server like any other order of this player. When a march ends, the follow (or
    /// battle) order it gave is taken back as soon as the party may be given orders (the party stops where it is), and
    /// a follow order on another player's party left over from a saved game or an earlier connection is taken back once
    /// per session: the game saves a party's orders, but a march never outlives its session.
    /// </summary>
    internal static class CoopMarch
    {
        private const string FeatureId = CoopMarchFeature.FeatureId;
        private const string SaidToken = "sns_coop_march_said";
        private const string ReplyVariable = "SNS_COOP_MARCH_REPLY";
        private const int Priority = 10000; // Coop's own priority for these lines: ours come after its options

        private enum Phase
        {
            Off,
            Pending, // picked in the conversation; starts when the conversation is over
            Marching,
            Joining,
            Waiting,
            Paused
        }

        private static Hero _leader;
        private static MobileParty _leaderParty;
        private static string _leaderName;
        private static Phase _phase;
        private static bool _ourEngage;
        private static object _triedBattle;
        private static float _sinceCheck;
        private static double _idleSeconds;
        private static double _lastHours = -1;
        private static string _reply;
        private static bool _chatWarned;
        private static Settlement _leaderSettlementSeen;
        private static Release _pendingRelease;
        private static bool _leftoverChecked;
        private static MobileParty _leftoverTarget;

        /// <summary>An order of an ended march still to be taken back (the party was busy when the march ended).</summary>
        private sealed class Release
        {
            public Hero Leader;
            public MobileParty Party;
            public bool Engage;
        }

        internal static bool Active => _phase != Phase.Off;

        internal static string Status
            => _phase == Phase.Off ? "not marching" : _phase.ToString().ToLowerInvariant() + " with " + (_leaderName ?? "?");

        internal static void Reset()
        {
            _leader = null;
            _leaderParty = null;
            _leaderSettlementSeen = null;
            _leaderName = null;
            _phase = Phase.Off;
            _ourEngage = false;
            _triedBattle = null;
            _sinceCheck = 0f;
            _idleSeconds = 0;
            _lastHours = -1;
            _reply = null;
        }

        // ---------------------------------------------------------------- dialogue (Coop's player conversation)

        internal static void AddDialogLines(CampaignGameStarter starter)
        {
            starter.AddPlayerLine("sns_coop_march_offer", CoopDialogState.InitialToken, SaidToken,
                "{=!}" + MarchRules.OfferLine, OfferCondition, OfferConsequence, Priority);
            starter.AddPlayerLine("sns_coop_march_leave", CoopDialogState.InitialToken, SaidToken,
                "{=!}" + MarchRules.LeaveLine, LeaveCondition, LeaveConsequence, Priority);
            // Our short reply, then back to Coop's options (the player leaves with Coop's own "I must leave now.").
            starter.AddDialogLine("sns_coop_march_reply", SaidToken, CoopDialogState.InitialToken,
                "{=!}{" + ReplyVariable + "}", ReplyCondition, null, Priority);
        }

        private static bool OfferCondition()
        {
            var other = ConversationPlayer();
            return other != null && !IsWith(other) && !FollowsUs(other);
        }

        /// <summary>The other player's party already follows ours: two parties following each other would stand still.</summary>
        private static bool FollowsUs(Hero other)
        {
            var party = other?.PartyBelongedTo;
            return party != null && party.DefaultBehavior == AiBehavior.EscortParty && party.TargetParty == MobileParty.MainParty;
        }

        private static bool LeaveCondition()
        {
            var other = ConversationPlayer();
            return other != null && IsWith(other);
        }

        private static void OfferConsequence()
        {
            try
            {
                var other = ConversationPlayer();
                if (other == null) return;

                // Following someone else: the current leader is told, as when the player ends the march.
                if (_phase != Phase.Off) Stop(MarchStopReason.PlayerChoice);
                Reset();
                _pendingRelease = null; // the new march gives its own orders
                EndLeftoverWatch();
                _leader = other;
                _leaderParty = other.PartyBelongedTo;
                _leaderName = other.Name?.ToString();
                _phase = Phase.Pending;
                _reply = MarchRules.OfferReply(_leaderName, CoopChat.ChatBoxHooked);
                TellLeader(other, MarchRules.LeaderNoticeStart(Hero.MainHero?.Name?.ToString()));
                Log.Info("[" + FeatureId + "] march with " + _leaderName + " chosen; it starts when the conversation ends.");
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "march line");
            }
        }

        private static void LeaveConsequence()
        {
            try
            {
                var name = _leaderName;
                Stop(MarchStopReason.PlayerChoice);
                _reply = MarchRules.LeaveReply(name);
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "go my own way line");
            }
        }

        private static bool ReplyCondition()
        {
            if (string.IsNullOrEmpty(_reply)) return false;
            MBTextManager.SetTextVariable(ReplyVariable, _reply, false);
            return true;
        }

        /// <summary>
        /// The other player's hero when this conversation shows Coop's first options to us (we started it), the meeting
        /// is not hostile, we are not at war, and neither party is in an army or (theirs) a siege; otherwise null. A march
        /// with a party in an army or a siege would end at its first check.
        /// </summary>
        private static Hero ConversationPlayer()
        {
            try
            {
                if (!NetworkRole.IsCoopClient || !NetworkRole.HasLocalPlayer || !Settings.On(K.CoopMarch)) return null;
                if (!CoopDialogState.CheckTokensOnce() || !CoopDialogState.ShowsInitialOptions) return null;
                var main = MobileParty.MainParty;
                if (main == null || main.Army != null || main.AttachedTo != null) return null;
                var party = MobileParty.ConversationParty;
                var hero = party?.LeaderHero ?? Hero.OneToOneConversationHero;
                if (hero == null || hero == Hero.MainHero || !hero.IsAlive || !PlayerHeroes.IsHumanPlayer(hero)) return null;
                var heroParty = hero.PartyBelongedTo;
                if (heroParty == null || heroParty == main || (party != null && heroParty != party)) return null;
                if (FactionManager.IsAtWarAgainstFaction(main.MapFaction, heroParty.MapFaction)) return null;
                if (heroParty.Army != null || heroParty.AttachedTo != null) return null;
                if (heroParty.SiegeEvent != null || heroParty.BesiegedSettlement != null || heroParty.MapEvent?.IsSiegeAssault == true) return null;
                return hero;
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("march conversation", ex, FeatureId);
                return null;
            }
        }

        private static bool IsWith(Hero hero) => _phase != Phase.Off && hero != null && hero == _leader;

        /// <summary>
        /// Coop's chat box, before it sends a typed line: "!march stop" (see <see cref="MarchRules.IsStopCommand"/>) ends the
        /// march from anywhere and is not sent. True when the line was ours.
        /// </summary>
        internal static bool TryHandleCommand(object chatVm)
        {
            if (!NetworkRole.IsCoopClient || !NetworkRole.HasLocalPlayer) return false;
            if (!MarchRules.IsStopCommand(CoopChat.WrittenText(chatVm))) return false;
            if (_phase == Phase.Off) Say(MarchRules.NotMarching, Colors.Yellow);
            else Stop(MarchStopReason.PlayerChoice);
            CoopChat.SetWrittenText(chatVm, string.Empty);
            return true;
        }

        // ---------------------------------------------------------------- follower checks

        internal static void Tick(float dt)
        {
            if (_phase == Phase.Off) return;
            _sinceCheck += dt;
            var interval = Settings.Float(K.CoopMarchCheckSeconds);
            if (interval < 0.1f) interval = 0.1f;

            // The leader just went into a settlement: check at once. The game's follow order leads the follower in
            // after the leader, and one right behind could reach the gate before the next regular check.
            var settlement = _phase == Phase.Marching ? _leader?.PartyBelongedTo?.CurrentSettlement : null;
            var entered = settlement != null && !ReferenceEquals(settlement, _leaderSettlementSeen);
            _leaderSettlementSeen = settlement;
            if (_sinceCheck < interval && !entered) return;
            var elapsed = _sinceCheck;
            _sinceCheck = 0f;
            try
            {
                Check(elapsed);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("march check", ex, FeatureId);
            }
        }

        private static void Check(float elapsed)
        {
            var main = MobileParty.MainParty;
            // While the conversation is still open the party is busy, so a pending march only starts after it.
            var facts = Facts(main, elapsed, out var leaderParty, out var nav);
            var decision = MarchRules.Decide(facts);
            switch (decision.Action)
            {
                case MarchAction.Stop:
                    Stop(decision.Reason);
                    return;
                case MarchAction.Escort:
                    main.SetMoveEscortParty(leaderParty, nav, false);
                    _leaderParty = leaderParty;
                    _ourEngage = false;
                    if (_phase == Phase.Pending) Say(MarchRules.Started(_leaderName, CoopChat.ChatBoxHooked), Colors.Green);
                    else if (_phase == Phase.Paused || _phase == Phase.Waiting) Say(MarchRules.Resumed(_leaderName), Colors.Green);
                    _phase = Phase.Marching;
                    return;
                case MarchAction.JoinBattle:
                    _triedBattle = leaderParty.MapEvent;
                    main.SetMoveEngageParty(leaderParty, nav);
                    _leaderParty = leaderParty;
                    _ourEngage = true;
                    _phase = Phase.Joining;
                    Say(MarchRules.Joining(_leaderName), Colors.Yellow);
                    return;
                case MarchAction.WaitOutside:
                    main.SetMoveModeHold();
                    _ourEngage = false;
                    _idleSeconds = 0;
                    if (_phase != Phase.Waiting)
                        Say(MarchRules.Waiting(_leaderName, leaderParty?.CurrentSettlement?.Name?.ToString()), Colors.Yellow);
                    _phase = Phase.Waiting;
                    return;
                case MarchAction.Pause:
                    _ourEngage = false;
                    if (_phase != Phase.Paused && _phase != Phase.Pending) Say(MarchRules.Paused(_leaderName, CoopChat.ChatBoxHooked), Colors.Yellow);
                    if (_phase != Phase.Pending) _phase = Phase.Paused;
                    return;
                default:
                    return;
            }
        }

        private static MarchFacts Facts(MobileParty main, float elapsed, out MobileParty leaderParty, out MobileParty.NavigationType nav)
        {
            nav = MobileParty.NavigationType.Default;
            var leader = _leader;
            leaderParty = leader?.PartyBelongedTo;
            var facts = new MarchFacts
            {
                CoopClient = NetworkRole.IsCoopClient && NetworkRole.HasLocalPlayer,
                FeatureOn = Settings.On(K.CoopMarch),
                JoinBattlesOn = Settings.On(K.CoopMarchJoinBattles),
                JoinDistance = Settings.Float(K.CoopMarchJoinDistance),
                ResumeSeconds = Settings.Float(K.CoopMarchResumeSeconds)
            };
            if (!facts.CoopClient || main == null) return facts;

            facts.LeaderPresent = leader != null && leader.IsAlive && !leader.IsPrisoner && leader != Hero.MainHero
                                  && PlayerHeroes.IsHumanPlayer(leader) && leaderParty != null && leaderParty != main
                                  && leaderParty.IsActive && leaderParty.LeaderHero == leader;
            facts.Busy = Busy(main);
            facts.OwnPartyInArmy = main.Army != null || main.AttachedTo != null;
            if (!facts.LeaderPresent) return facts;

            facts.AtWar = FactionManager.IsAtWarAgainstFaction(main.MapFaction, leaderParty.MapFaction);
            facts.LeaderInArmy = leaderParty.Army != null || leaderParty.AttachedTo != null;
            facts.LeaderInSiege = leaderParty.SiegeEvent != null || leaderParty.BesiegedSettlement != null
                                  || leaderParty.MapEvent?.IsSiegeAssault == true;
            facts.LeaderInSettlement = leaderParty.CurrentSettlement != null;
            facts.LeaderFollowsUs = leaderParty.DefaultBehavior == AiBehavior.EscortParty && leaderParty.TargetParty == main;
            facts.YieldsOnMutualFollow = string.CompareOrdinal(Hero.MainHero?.StringId ?? string.Empty, leader.StringId ?? string.Empty) > 0;

            var behavior = main.DefaultBehavior;
            facts.EscortingLeader = behavior == AiBehavior.EscortParty && main.TargetParty == leaderParty;
            if (!(behavior == AiBehavior.EngageParty && main.TargetParty == leaderParty)) _ourEngage = false;
            facts.OurEngageOrder = _ourEngage;

            var mapEvent = leaderParty.MapEvent;
            facts.LeaderInFieldBattle = mapEvent != null && mapEvent.IsFieldBattle && !leaderParty.IsCurrentlyAtSea && !main.IsCurrentlyAtSea;
            facts.BattleAlreadyTried = mapEvent != null && ReferenceEquals(mapEvent, _triedBattle);
            facts.Distance = main.Position.Distance(leaderParty.Position);
            facts.CanReachLeader = main.IsCurrentlyAtSea == leaderParty.IsCurrentlyAtSea
                                   && NavigationHelper.CanPlayerNavigateToPosition(leaderParty.Position, out nav);

            // A party standing at its move target has finished its order, except an order to follow or go to another
            // party: that one runs on while the other party stands still.
            var onAnotherParty = behavior == AiBehavior.EscortParty || behavior == AiBehavior.EngageParty;
            facts.Idle = !facts.Busy && !facts.EscortingLeader && !_ourEngage
                         && (behavior == AiBehavior.Hold || behavior == AiBehavior.None || (!onAnotherParty && main.ComputeIsWaiting()));
            facts.IdleSeconds = IdleSeconds(facts.Idle, elapsed);
            return facts;
        }

        /// <summary>Counts real seconds idle only while campaign time runs (a paused game never resumes the march).</summary>
        private static double IdleSeconds(bool idle, float elapsed)
        {
            var hours = CampaignTime.Now.ToHours;
            var advanced = _lastHours >= 0 && hours > _lastHours;
            _lastHours = hours;
            if (!idle) _idleSeconds = 0;
            else if (advanced) _idleSeconds += elapsed;
            return _idleSeconds;
        }

        private static bool Busy(MobileParty main)
        {
            if (!main.IsActive || main.MapEvent != null || main.CurrentSettlement != null) return true;
            if (main.SiegeEvent != null || main.BesiegedSettlement != null || main.BesiegerCamp != null) return true;
            if (PlayerEncounter.Current != null || Hero.MainHero == null || Hero.MainHero.IsPrisoner) return true;
            var campaign = Campaign.Current;
            if (campaign == null || campaign.CurrentMenuContext != null) return true;
            if (campaign.ConversationManager?.IsConversationInProgress == true || CoopDialogState.HasActiveState) return true;
            if (Mission.Current != null) return true;
            return !(Game.Current?.GameStateManager?.ActiveState is MapState);
        }

        private static void Stop(MarchStopReason reason)
        {
            if (_phase == Phase.Off) return;
            var leader = _leader;
            var name = _leaderName;
            var party = _leaderParty ?? leader?.PartyBelongedTo;
            var engage = _ourEngage;
            var started = _phase != Phase.Pending;
            Reset();
            Say(MarchRules.Stopped(reason, name), reason == MarchStopReason.PlayerChoice ? Colors.Green : Colors.Yellow);
            if (MarchRules.TellsLeader(reason) && leader != null)
                TellLeader(leader, MarchRules.LeaderNoticeStop(Hero.MainHero?.Name?.ToString()));
            Log.Info("[" + FeatureId + "] march with " + name + " ended (" + reason + (started ? "" : ", before it started") + ").");

            // Take back the march's order (the game keeps a follow order until another one replaces it). Not when the
            // session is gone, nor in an army, which moves the party itself.
            if (reason == MarchStopReason.SessionEnded || reason == MarchStopReason.OwnPartyInArmy) return;
            _pendingRelease = new Release { Leader = leader, Party = party, Engage = engage };
            TryRelease();
        }

        /// <summary>
        /// Takes back the follow order (or the battle order) of an ended march once the party may be given orders: the
        /// party stops where it is, as a click on it does. Only an order on the old leader's party; anything the player
        /// has ordered since stays.
        /// </summary>
        private static void TryRelease()
        {
            var r = _pendingRelease;
            if (r == null) return;
            try
            {
                var main = MobileParty.MainParty;
                if (!NetworkRole.IsCoopClient || !NetworkRole.HasLocalPlayer || main == null || main.Army != null || main.AttachedTo != null)
                {
                    _pendingRelease = null;
                    return;
                }

                if (Busy(main)) return; // retried every frame while no march runs (TickIdle)
                _pendingRelease = null;
                var target = main.TargetParty;
                if (target == null || !(target == r.Party || (r.Leader != null && target.LeaderHero == r.Leader))) return;
                var behavior = main.DefaultBehavior;
                if (behavior != AiBehavior.EscortParty && !(r.Engage && behavior == AiBehavior.EngageParty)) return;
                main.SetMoveModeHold();
                Log.Info("[" + FeatureId + "] the march's order on " + (r.Leader?.Name?.ToString() ?? "the leader") +
                         "'s party was taken back; the party stops where it is.");
            }
            catch (Exception ex)
            {
                _pendingRelease = null;
                CoopChat.ErrorOnce("march order take-back", ex, FeatureId);
            }
        }

        /// <summary>
        /// While no march runs: takes back an ended march's order that had to wait, and once per session a follow order
        /// on another player's party that came back with a saved game or a new connection. Every frame while one of them
        /// waits (a few reads): the first frame the party is free comes before the player can give it an order, so an
        /// order of the player's own is never taken back.
        /// </summary>
        internal static void TickIdle(float dt)
        {
            if (_pendingRelease == null && _leftoverChecked) return;
            if (!NetworkRole.IsCoopClient || !NetworkRole.HasLocalPlayer || Campaign.Current?.GameStarted != true) return;
            TryRelease();
            if (!_leftoverChecked) CheckLeftover();
        }

        /// <summary>
        /// The follow order the party had when it was first free in this session: taken back if it is on another player's
        /// party. Coop knows a hero as a player's only once that player has joined, so an order on a party whose leader
        /// isn't known as a player (yet) is watched until the leader joins or the order changes (the player's own order
        /// then: the watch ends without touching it).
        /// </summary>
        private static void CheckLeftover()
        {
            try
            {
                var main = MobileParty.MainParty;
                if (main == null || Busy(main)) return; // once the party is on the map and free
                if (!Settings.On(K.CoopMarch) || main.Army != null || main.AttachedTo != null || main.DefaultBehavior != AiBehavior.EscortParty)
                {
                    EndLeftoverWatch();
                    return;
                }

                var target = main.TargetParty;
                if (_leftoverTarget == null)
                {
                    _leftoverTarget = target;
                }
                else if (target != _leftoverTarget)
                {
                    EndLeftoverWatch();
                    return;
                }

                var hero = target?.LeaderHero;
                if (hero == null || hero == Hero.MainHero)
                {
                    EndLeftoverWatch();
                    return;
                }

                if (!PlayerHeroes.IsHumanPlayer(hero)) return;
                EndLeftoverWatch();
                main.SetMoveModeHold();
                var name = hero.Name?.ToString();
                Say(MarchRules.LeftoverReleased(name), Colors.Yellow);
                Log.Info("[" + FeatureId + "] the party still followed " + name + "'s party from an earlier session; it stops where it is.");
            }
            catch (Exception ex)
            {
                EndLeftoverWatch();
                CoopChat.ErrorOnce("march leftover order", ex, FeatureId);
            }
        }

        private static void EndLeftoverWatch()
        {
            _leftoverChecked = true;
            _leftoverTarget = null;
        }

        /// <summary>Called when the game ends or the campaign starts again: the march never outlives the session.</summary>
        internal static void EndSession()
        {
            if (_phase != Phase.Off) Log.Info("[" + FeatureId + "] march with " + _leaderName + " ended with the game.");
            Reset();
            _pendingRelease = null;
            _leftoverChecked = false;
            _leftoverTarget = null;
            CoopDialogState.Reset();
        }

        private static void TellLeader(Hero leader, string text)
        {
            try
            {
                var controller = CoopChat.ControllerOf(leader);
                if (CoopChat.ClientReady && CoopChat.TrySendDirect(controller, text)) return;
                if (_chatWarned) return;
                _chatWarned = true;
                Log.Warn("[" + FeatureId + "] could not send the march notice to the other player over Coop's chat (chat not ready" +
                         (string.IsNullOrEmpty(controller) ? ", player not found" : "") + "); they are not told.");
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("march notice", ex, FeatureId);
            }
        }

        private static void Say(string text, Color color)
        {
            try
            {
                InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: " + text, color));
            }
            catch
            {
                // UI not ready
            }
        }
    }
}
