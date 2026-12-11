using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Tactics
{
    /// <summary>
    /// Keeps the soldiers this machine simulates battle-ready in field battles. While a battle deploys the game leaves
    /// every AI soldier unalerted with the AI paused; when deployment ends it wakes everyone in a formation (alerts them,
    /// un-pauses their AI, refreshes their picture of the enemy and their behaviour values). Soldiers who miss that wake
    /// stay AI-controlled but unalerted: they keep their place in the formation, and their shields up in a shield wall,
    /// but never throw, charge or swing, even under Charge, and let the enemy cut them down. That is what a player saw in
    /// a co-op battle; Coop's own code knows the failure ("NPCs don't move") from several of its spawn paths.
    /// From a moment after the local deployment ends, this logic repeats the game's wake, step by step, for any soldier in
    /// a formation who is unalerted or AI-paused: every few moments (tactics.troop_wake_seconds) and at once for the
    /// formations the player orders to charge. It logs the wakes (with the soldiers' state before), the state of the
    /// ordered men on the first Charge orders, and a line per battle. Field battles only (the game's own test: open-field
    /// and caravan battles, sally-outs); hideouts, dialogue fights, sieges and naval battles keep soldiers unalerted on
    /// purpose and are left alone. Only soldiers with an AI controller: Coop puppets (another machine's soldiers) and the
    /// player's own character (even when something hands it to the AI, as the autotest does) are never touched. Once
    /// deployment is over, no game or Coop code lowers a soldier's alert or pauses the AI
    /// in a field battle (a panic raises the alert; banner bearers and Coop's own troops are paused only while deploying),
    /// so the wake never works against either.
    /// </summary>
    internal sealed class TroopReadinessLogic : MissionLogic
    {
        /// <summary>Wait after the local deployment ends: the game's own wake and Coop's deferred deployment work run first.</summary>
        private const float GraceSeconds = 1f;

        private const int MaxWakeLines = 6;
        private const int MaxChargeLines = 3;

        private readonly Action<Agent> _visit;
        private readonly List<Formation> _wokenIn = new List<Formation>();
        private readonly StringBuilder _before = new StringBuilder();
        private bool _field;
        private float _deployedAt = -1f;
        private float _nextCheck;
        private OrderController _orders;
        private int _checks;
        private int _woken;
        private int _wokenUnalerted;
        private int _wokenPaused;
        private int _wokenNow;
        private int _unalertedNow;
        private int _pausedNow;
        private int _wakeLines;
        private int _chargeLines;

        public TroopReadinessLogic()
        {
            _visit = Visit;
        }

        public override void AfterStart()
        {
            try
            {
                var mission = Mission;
                _field = mission != null && mission.IsFieldBattle && !mission.IsNavalBattle;
            }
            catch (Exception ex)
            {
                _field = false;
                Log.Error(TroopReadinessFeature.FeatureId, ex, "AfterStart");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (!_field) return;
            var mission = Mission;
            if (mission == null) return;
            try
            {
                var now = mission.CurrentTime;
                if (_deployedAt < 0f)
                {
                    // Set by the game when the local deployment ends; its wake of every soldier follows in the same frame.
                    if (!mission.IsDeploymentFinished) return;
                    _deployedAt = now;
                    _nextCheck = now + GraceSeconds;
                    return;
                }

                if (_orders == null) Subscribe(mission);
                if (now < _nextCheck) return;
                _nextCheck = now + (float)TroopReadiness.CheckInterval(Settings.Double(K.TacticsTroopWakeSeconds));
                if (!Settings.On(K.TacticsTroopWake) || mission.MissionEnded || mission.IsMissionEnding) return;

                Begin();
                var teams = mission.Teams;
                for (var t = 0; t < teams.Count; t++)
                {
                    var formations = teams[t].FormationsIncludingSpecialAndEmpty;
                    for (var f = 0; f < formations.Count; f++)
                    {
                        var formation = formations[f];
                        if (formation != null && formation.CountOfUnits > 0) formation.ApplyActionOnEachUnit(_visit);
                    }
                }

                End(mission, "regular check");
            }
            catch (Exception ex)
            {
                // Fail safe: leave the soldiers to the game for the rest of this battle.
                _field = false;
                Log.Error(TroopReadinessFeature.FeatureId, ex, "tick");
            }
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                Unsubscribe();
                if (_field && _checks > 0)
                {
                    Log.Info("Troop readiness: " + _checks + " check(s) after deployment; " + (_woken == 0
                        ? "every soldier was battle-ready each time."
                        : "woke " + _woken + " soldier(s) this battle (" + _wokenUnalerted + " unalerted, " + _wokenPaused + " with the AI paused)."));
                }
            }
            catch (Exception ex)
            {
                Log.Error(TroopReadinessFeature.FeatureId, ex, "remove");
            }

            base.OnRemoveBehavior();
        }

        private void Subscribe(Mission mission)
        {
            var orders = mission.PlayerTeam?.PlayerOrderController;
            if (orders == null) return;
            orders.OnOrderIssued += OnOrderIssued;
            _orders = orders;
        }

        private void Unsubscribe()
        {
            if (_orders == null) return;
            _orders.OnOrderIssued -= OnOrderIssued;
            _orders = null;
        }

        /// <summary>F1 F3 (or a charge at a target): the ordered men must be awake now, not at the next check.</summary>
        private void OnOrderIssued(OrderType orderType, MBReadOnlyList<Formation> appliedFormations, OrderController orderController,
            object[] delegateParams)
        {
            try
            {
                if (orderType != OrderType.Charge && orderType != OrderType.ChargeWithTarget) return;
                var mission = Mission;
                if (!_field || mission == null || appliedFormations == null || _deployedAt < 0f) return;
                if (mission.CurrentTime < _deployedAt + GraceSeconds || !Settings.On(K.TacticsTroopWake)) return;

                var state = _chargeLines < MaxChargeLines ? DescribeOrdered(mission, appliedFormations) : null;
                Begin();
                for (var i = 0; i < appliedFormations.Count; i++)
                {
                    var formation = appliedFormations[i];
                    if (formation != null && formation.CountOfUnits > 0) formation.ApplyActionOnEachUnit(_visit);
                }

                End(mission, "Charge order");
                if (state == null) return;
                _chargeLines++;
                Log.Info("Troop readiness: " + orderType + " ordered for " + state + (_wokenNow > 0 ? "; woke " + _wokenNow + " of them" : string.Empty) + ".");
            }
            catch (Exception ex)
            {
                Log.Error(TroopReadinessFeature.FeatureId, ex, "charge order");
            }
        }

        private void Begin()
        {
            _wokenNow = 0;
            _unalertedNow = 0;
            _pausedNow = 0;
            _wokenIn.Clear();
            _before.Clear();
        }

        /// <summary>One of this machine's AI soldiers: AI-controlled, active, and not the player's own character.</summary>
        private static bool IsOwnAiSoldier(Agent agent) => MissionAgents.IsLocalAi(agent) && !agent.IsMainAgent;

        private void Visit(Agent agent)
        {
            if (!IsOwnAiSoldier(agent) || agent.IsRunningAway) return;
            var flags = (int)agent.AIStateFlags;
            if (!TroopReadiness.NeedsWake(flags)) return;

            var unalerted = !TroopReadiness.IsAlerted(flags);
            var paused = TroopReadiness.IsPaused(flags);
            if (unalerted) _unalertedNow++;
            if (paused) _pausedNow++;
            _wokenNow++;
            if (_wokenNow <= 3)
            {
                if (_before.Length > 0) _before.Append(", ");
                _before.Append(agent.Character?.StringId ?? "?").Append(' ').Append(AlarmName(flags & TroopReadiness.AlarmStateMask))
                    .Append(paused ? " paused" : string.Empty);
            }

            var formation = agent.Formation;
            if (formation != null && !_wokenIn.Contains(formation)) _wokenIn.Add(formation);
            Wake(agent);
        }

        /// <summary>The game's own wake at the end of deployment (DeploymentMissionController.FinishDeployment), step by step.</summary>
        private static void Wake(Agent agent)
        {
            agent.SetAlarmState(Agent.AIStateFlag.Alarmed);
            agent.SetIsAIPaused(false);
            if ((agent.GetAgentFlags() & AgentFlag.CanWieldWeapon) != 0) agent.ResetEnemyCaches();
            agent.HumanAIComponent?.SyncBehaviorParamsIfNecessary();
        }

        private void End(Mission mission, string reason)
        {
            _checks++;
            if (_wokenNow == 0) return;
            _woken += _wokenNow;
            _wokenUnalerted += _unalertedNow;
            _wokenPaused += _pausedNow;
            if (_wakeLines >= MaxWakeLines) return;
            _wakeLines++;
            var where = new StringBuilder();
            foreach (var formation in _wokenIn)
            {
                if (where.Length > 0) where.Append(", ");
                where.Append(formation.Team?.Side.ToString() ?? "?").Append(formation.Team != null && formation.Team.IsPlayerTeam ? " (player) " : " ")
                    .Append(FormationName(formation));
            }

            Log.Info("Troop readiness: woke " + _wokenNow + " soldier(s) (" + _unalertedNow + " unalerted, " + _pausedNow + " with the AI paused) in " +
                     (where.Length > 0 ? where.ToString() : "no formation") + ", " + Seconds(mission.CurrentTime - _deployedAt) +
                     " s after deployment (" + reason + "); before: " + _before + (_wokenNow > 3 ? " and " + (_wokenNow - 3) + " more" : string.Empty) +
                     (_wakeLines == MaxWakeLines ? ". Further wakes are only counted in the battle's last line" : string.Empty) + ".");
        }

        /// <summary>"Infantry (4 AI soldier(s): 4 alerted, 0 paused)", per ordered formation, before any wake.</summary>
        private static string DescribeOrdered(Mission mission, MBReadOnlyList<Formation> formations)
        {
            var text = new StringBuilder();
            for (var i = 0; i < formations.Count; i++)
            {
                var formation = formations[i];
                if (formation == null) continue;
                int ai = 0, alerted = 0, paused = 0, other = 0;
                formation.ApplyActionOnEachUnit(agent =>
                {
                    if (!IsOwnAiSoldier(agent))
                    {
                        if (agent != null && agent.IsActive()) other++;
                        return;
                    }

                    ai++;
                    var flags = (int)agent.AIStateFlags;
                    if (TroopReadiness.IsAlerted(flags)) alerted++;
                    if (TroopReadiness.IsPaused(flags)) paused++;
                });
                if (text.Length > 0) text.Append(", ");
                text.Append(FormationName(formation)).Append(" (").Append(ai).Append(" AI soldier(s): ").Append(alerted).Append(" alerted, ")
                    .Append(paused).Append(" paused").Append(other > 0 ? ", " + other + " other" : string.Empty)
                    .Append(formation.IsAIControlled ? ", AI-led" : string.Empty).Append(')');
            }

            if (!mission.AllowAiTicking) text.Append("; the mission's AI ticking is OFF");
            return text.Length > 0 ? text.ToString() : "no formation";
        }

        /// <summary>The formation's name; slots 8 and 9 have two names each in the game's enum, which print wrongly.</summary>
        private static string FormationName(Formation formation)
        {
            switch ((int)formation.FormationIndex)
            {
                case 8:
                    return "General";
                case 9:
                    return "Bodyguard";
                default:
                    return formation.FormationIndex.ToString();
            }
        }

        private static string AlarmName(int alarm)
        {
            switch (alarm)
            {
                case 0:
                    return "unalerted";
                case 1:
                    return "cautious";
                case 2:
                    return "patrolling";
                default:
                    return "alerted";
            }
        }

        private static string Seconds(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
