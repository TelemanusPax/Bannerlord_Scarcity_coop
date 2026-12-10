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
    /// Coop sends those orders to the server like any other order of this player.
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
        private static string _leaderName;
        private static Phase _phase;
        private static bool _ourEngage;
        private static object _triedBattle;
        private static float _sinceCheck;
        private static double _idleSeconds;
        private static double _lastHours = -1;
        private static string _reply;
        private static bool _chatWarned;

        internal static bool Active => _phase != Phase.Off;

        internal static string Status
            => _phase == Phase.Off ? "not marching" : _phase.ToString().ToLowerInvariant() + " with " + (_leaderName ?? "?");

        internal static void Reset()
        {
            _leader = null;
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
                Reset();
                _leader = other;
                _leaderName = other.Name?.ToString();
                _phase = Phase.Pending;
                _reply = MarchRules.OfferReply(_leaderName);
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
        /// is not hostile, we are not at war, and our party is not in an army; otherwise null.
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
            if (_sinceCheck < interval) return;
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
                    _ourEngage = false;
                    if (_phase == Phase.Pending) Say(MarchRules.Started(_leaderName), Colors.Green);
                    else if (_phase == Phase.Paused || _phase == Phase.Waiting) Say(MarchRules.Resumed(_leaderName), Colors.Green);
                    _phase = Phase.Marching;
                    return;
                case MarchAction.JoinBattle:
                    _triedBattle = leaderParty.MapEvent;
                    main.SetMoveEngageParty(leaderParty, nav);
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
                    if (_phase != Phase.Paused && _phase != Phase.Pending) Say(MarchRules.Paused(_leaderName), Colors.Yellow);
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

            facts.Idle = !facts.Busy && !facts.EscortingLeader && !_ourEngage
                         && (behavior == AiBehavior.Hold || behavior == AiBehavior.None || main.ComputeIsWaiting());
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
            var started = _phase != Phase.Pending;
            Reset();
            Say(MarchRules.Stopped(reason, name), reason == MarchStopReason.PlayerChoice ? Colors.Green : Colors.Yellow);
            if (MarchRules.TellsLeader(reason) && leader != null)
                TellLeader(leader, MarchRules.LeaderNoticeStop(Hero.MainHero?.Name?.ToString()));
            Log.Info("[" + FeatureId + "] march with " + name + " ended (" + reason + (started ? "" : ", before it started") + ").");
        }

        /// <summary>Called when the game ends or the campaign starts again: the march never outlives the session.</summary>
        internal static void EndSession()
        {
            if (_phase != Phase.Off) Log.Info("[" + FeatureId + "] march with " + _leaderName + " ended with the game.");
            Reset();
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
