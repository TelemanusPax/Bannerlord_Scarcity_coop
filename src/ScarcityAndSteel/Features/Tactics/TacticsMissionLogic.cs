using System;
using System.Collections.Generic;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Tactics
{
    /// <summary>
    /// Adds <see cref="TemplateTactic"/> to every AI team of a field battle and keeps the battle numbers the plans
    /// react to: soldiers that entered the battle and soldiers lost (killed, knocked out or fled) per side.
    /// </summary>
    internal sealed class TacticsMissionLogic : MissionLogic
    {
        private sealed class PuppetCheck
        {
            public float Until;
            public bool HasPuppets;
        }

        private readonly int[] _entered = new int[2];
        private readonly int[] _lost = new int[2];
        private readonly HashSet<Team> _attached = new HashSet<Team>();
        private readonly Dictionary<Team, PuppetCheck> _puppetChecks = new Dictionary<Team, PuppetCheck>();
        private bool _fieldBattle;
        private float _nextAttach;

        public override void AfterStart()
        {
            try
            {
                // TAOM's culture doctrine, when it is switched on, and the battles TAOM stages have their own plans.
                _fieldBattle = Mission.MissionTeamAIType == Mission.MissionTeamAITypeEnum.FieldBattle && !TaomBattles.CultureDoctrine &&
                               !TaomBattles.Staged;
                AttachToTeams();
            }
            catch (Exception ex)
            {
                _fieldBattle = false;
                Log.Error(TacticsFeature.FeatureId, ex, "AfterStart");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (!_fieldBattle || Mission.CurrentTime < _nextAttach) return;
            _nextAttach = Mission.CurrentTime + 2f;
            AttachToTeams(); // teams that received their AI late
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (agent == null || !agent.IsHuman || agent.Team == null) return;
            var i = SideIndex(agent.Team.Side);
            if (i >= 0) _entered[i]++;
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (affectedAgent == null || !affectedAgent.IsHuman || affectedAgent.Team == null) return;
            if (agentState != AgentState.Killed && agentState != AgentState.Unconscious && agentState != AgentState.Routed) return;
            var i = SideIndex(affectedAgent.Team.Side);
            if (i >= 0) _lost[i]++;
        }

        /// <summary>Share (0..1) of the soldiers of <paramref name="side"/> that entered the battle and are now out.</summary>
        public double LossFraction(BattleSideEnum side)
        {
            var i = SideIndex(side);
            if (i < 0 || _entered[i] <= 0) return 0;
            return Math.Min(1.0, (double)_lost[i] / _entered[i]);
        }

        /// <summary>Own soldiers still fighting divided by enemy soldiers still fighting.</summary>
        public double ActiveRatio(BattleSideEnum ownSide)
        {
            var own = SideIndex(ownSide);
            if (own < 0) return 1;
            var enemy = 1 - own;
            var ownActive = Math.Max(0, _entered[own] - _lost[own]);
            var enemyActive = Math.Max(0, _entered[enemy] - _lost[enemy]);
            if (enemyActive == 0) return ownActive > 0 ? 10 : 1;
            return (double)ownActive / enemyActive;
        }

        /// <summary>
        /// True if the team has Coop puppets (agents another machine simulates). This machine then leaves the team to
        /// the vanilla tactics, so two machines never steer the same soldiers. Rechecked every 5 seconds.
        /// </summary>
        public bool HasRemotePuppets(Team team)
        {
            if (team == null || !NetworkRole.CoopActive) return false;
            var now = Mission.CurrentTime;
            if (_puppetChecks.TryGetValue(team, out var check) && now < check.Until) return check.HasPuppets;
            var found = false;
            var agents = team.ActiveAgents;
            for (var i = 0; agents != null && i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent != null && agent.IsHuman && MissionAgents.IsRemotePuppet(agent))
                {
                    found = true;
                    break;
                }
            }

            _puppetChecks[team] = new PuppetCheck { Until = now + 5f, HasPuppets = found };
            return found;
        }

        public static BattleSideEnum Opposite(BattleSideEnum side)
        {
            return side == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker;
        }

        private void AttachToTeams()
        {
            if (!_fieldBattle) return;
            try
            {
                foreach (var team in Mission.Teams)
                {
                    if (team == null || !team.HasTeamAi || _attached.Contains(team) || SideIndex(team.Side) < 0) continue;
                    team.AddTacticOption(new TemplateTactic(team, this));
                    _attached.Add(team);
                }
            }
            catch (Exception ex)
            {
                _fieldBattle = false;
                Log.Error(TacticsFeature.FeatureId, ex, "adding the template tactic");
            }
        }

        private static int SideIndex(BattleSideEnum side)
        {
            switch (side)
            {
                case BattleSideEnum.Defender:
                    return 0;
                case BattleSideEnum.Attacker:
                    return 1;
                default:
                    return -1;
            }
        }
    }
}
