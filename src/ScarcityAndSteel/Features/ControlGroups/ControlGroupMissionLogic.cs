using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.ControlGroups;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.ControlGroups
{
    /// <summary>
    /// Puts the local player's own troops into their preset control group as they spawn (initial deployment and
    /// reinforcements), and once more when deployment ends (the order-of-battle screen may have re-sorted them by
    /// class). Only for battles the local player commands (player team, player is the general), only troops of the
    /// local player's own party, and only agents this machine simulates (in co-op every player's client runs its own
    /// troops, so nothing here touches another machine's agents). Moving units uses the same steps as the game's own
    /// "transfer troops" order: an empty target group first takes over the orders and position of the group the troops
    /// leave, then the agents switch formation and both formations are refreshed.
    /// </summary>
    internal sealed class ControlGroupMissionLogic : MissionLogic
    {
        private static Action<Formation, Formation> _copyOrdersFrom;
        private static AccessTools.FieldRef<Formation, WorldPosition> _orderPosition;
        private static bool _bound;

        private readonly List<Agent> _pending = new List<Agent>();
        private readonly HashSet<Formation> _touched = new HashSet<Formation>();
        private ControlGroupPreset _preset;
        private int _moved;

        // Not OnBehaviorInitialize: the game calls that before it asks the modules for their behaviours, so a logic
        // added in OnMissionBehaviorInitialize never gets it. EarlyStart runs for every behaviour after that step.
        public override void EarlyStart()
        {
            base.EarlyStart();
            try
            {
                _preset = PresetStore.Current;
            }
            catch (Exception ex)
            {
                Log.Error("control-groups", ex, "loading presets for a battle");
            }
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (_preset == null || _preset.Count == 0 || agent == null || !agent.IsHuman) return;
            _pending.Add(agent);
        }

        public override void OnMissionTick(float dt)
        {
            if (_pending.Count == 0) return;
            try
            {
                if (!Settings.On(K.ControlGroups) || !IsCommandedBattle())
                {
                    _pending.Clear();
                    return;
                }

                // Wait until the spawn batch has finished (the game positions a formation's units while it spawns).
                var ready = new List<Agent>();
                for (var i = _pending.Count - 1; i >= 0; i--)
                {
                    var agent = _pending[i];
                    if (agent?.Formation != null && agent.Formation.IsSpawning) continue;
                    _pending.RemoveAt(i);
                    if (agent != null) ready.Add(agent);
                }

                if (ready.Count > 0) Apply(ready);
            }
            catch (Exception ex)
            {
                _pending.Clear();
                Log.Error("control-groups", ex, "assigning spawned troops");
            }
        }

        public override void OnDeploymentFinished()
        {
            base.OnDeploymentFinished();
            try
            {
                if (_preset == null || _preset.Count == 0) return;
                if (!Settings.On(K.ControlGroups) || !Settings.On(K.ControlGroupsReapply) || !IsCommandedBattle()) return;
                var agents = new List<Agent>(Mission.Agents);
                Apply(agents);
                Log.Info("Control groups: deployment finished, " + _moved + " troop(s) in preset groups so far.");
            }
            catch (Exception ex)
            {
                Log.Error("control-groups", ex, "re-applying after deployment");
            }
        }

        private bool IsCommandedBattle()
        {
            var mission = Mission;
            if (mission == null || mission.MissionEnded) return false;
            if (!(mission.IsFieldBattle || mission.IsSiegeBattle || mission.IsSallyOutBattle)) return false;
            var team = mission.PlayerTeam;
            return team != null && team.IsPlayerGeneral;
        }

        private void Apply(List<Agent> agents)
        {
            Bind();
            _touched.Clear();
            var mainParty = PartyBase.MainParty;
            if (mainParty == null) return;
            foreach (var agent in agents)
            {
                if (!TryGetTarget(agent, mainParty, out var target)) continue;
                var source = agent.Formation;
                if (target.CountOfUnits == 0) TakeOverOrders(target, source);
                agent.Formation = target;
                _touched.Add(source);
                _touched.Add(target);
                _moved++;
            }

            foreach (var formation in _touched) formation.Team?.TriggerOnFormationsChanged(formation);
            _touched.Clear();
        }

        private bool TryGetTarget(Agent agent, PartyBase mainParty, out Formation target)
        {
            target = null;
            if (agent == null || !agent.IsActive() || !agent.IsHuman) return false;
            if (!MissionAgents.IsLocalAi(agent)) return false;
            var character = agent.Character;
            if (character == null || character.IsHero) return false;
            var origin = agent.Origin;
            if (origin == null || !ReferenceEquals(origin.BattleCombatant, mainParty)) return false;
            if (agent.Banner != null || agent.IsDetachedFromFormation) return false; // banner bearers, siege-engine crews
            var team = agent.Team;
            var current = agent.Formation;
            if (team == null || current == null || !team.IsPlayerTeam || !team.IsPlayerGeneral) return false;
            var currentIndex = (int)current.FormationIndex;
            if (currentIndex < 0 || currentIndex >= ControlGroupPreset.GroupCount) return false; // general / bodyguard
            var wanted = _preset.FormationIndexOf(character.StringId);
            if (wanted < 0 || wanted == currentIndex) return false;
            target = team.GetFormation((FormationClass)wanted);
            return target != null && target != current;
        }

        private static void TakeOverOrders(Formation target, Formation source)
        {
            if (source == null || source.CountOfUnits == 0) return;
            try
            {
                _copyOrdersFrom?.Invoke(target, source);
                if (_orderPosition != null) target.SetPositioning(_orderPosition(source), source.Direction, source.UnitSpacing);
            }
            catch (Exception ex)
            {
                Log.Error("control-groups", ex, "positioning a new control group");
            }
        }

        private static void Bind()
        {
            if (_bound) return;
            _bound = true;
            try
            {
                var copy = AccessTools.Method(typeof(Formation), "CopyOrdersFrom", new[] { typeof(Formation) });
                if (copy != null) _copyOrdersFrom = AccessTools.MethodDelegate<Action<Formation, Formation>>(copy);
                if (AccessTools.Field(typeof(Formation), "_orderPosition") != null)
                    _orderPosition = AccessTools.FieldRefAccess<Formation, WorldPosition>("_orderPosition");
            }
            catch (Exception ex)
            {
                Log.Error("control-groups", ex, "binding Formation members");
            }

            if (_copyOrdersFrom == null || _orderPosition == null)
                Log.Warn("Control groups: Formation.CopyOrdersFrom/_orderPosition not found; a group that was empty keeps its default position.");
        }
    }
}
