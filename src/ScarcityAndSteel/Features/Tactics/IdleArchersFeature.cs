using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Tactics;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Tactics
{
    /// <summary>
    /// AI archers on foot don't stand idle while the enemy is in reach (DECISIONS AT41, <see cref="IdleArchers"/>). Runs on
    /// every machine for its own AI soldiers; nothing is saved.
    /// </summary>
    public sealed class IdleArchersFeature : Feature
    {
        internal const string FeatureId = "tactics.archers";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TacticsArchers;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new IdleArchersLogic());

        public override string Describe() => IdleArchersLogic.LastSummary ?? "no battle yet";
    }

    /// <summary>
    /// Looks at each AI-led archer on foot twice a second, a quarter of them at a time, in field battles after deployment.
    /// <see cref="IdleArchersPatch"/> then keeps the game's formation movement from turning them back.
    /// </summary>
    internal sealed class IdleArchersLogic : MissionLogic
    {
        private const int Slices = 4;
        private const float SliceSeconds = 0.125f;
        private const float Away = 1e6f;

        internal static IdleArchersLogic Current;
        internal static string LastSummary;

        private struct Archer
        {
            public ArcherStance Stance;
            public float LastBusy;
            public Vec2 Facing;
        }

        private readonly MBList<Agent> _nearby = new MBList<Agent>();
        private readonly Stopwatch _clock = new Stopwatch();
        private Archer[] _archers = new Archer[512];
        private bool _battle;
        private bool _failed;
        private float _next;
        private int _slice;
        private int _looks, _turned, _loose, _back, _given, _shots, _shotsTurned, _shotsLoose;

        public override void AfterStart()
        {
            var mission = Mission;
            _battle = mission != null && mission.IsFieldBattle && !mission.IsNavalBattle;
            if (_battle) Current = this;
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (_battle && agent != null) Clear(agent.Index);
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (_battle && affectedAgent != null) Clear(affectedAgent.Index);
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            if (!_battle || shooterAgent == null) return;
            var index = shooterAgent.Index;
            if (index < 0 || index >= _archers.Length) return;
            _archers[index].LastBusy = Mission.CurrentTime;
            _shots++;
            if (_archers[index].Stance == ArcherStance.Turned) _shotsTurned++;
            else if (_archers[index].Stance == ArcherStance.Loose) _shotsLoose++;
        }

        public override void OnMissionTick(float dt)
        {
            if (!_battle || _failed) return;
            var mission = Mission;
            if (mission == null || !mission.IsDeploymentFinished || mission.MissionEnded) return;
            var now = mission.CurrentTime;
            if (now < _next) return;
            _next = now + SliceSeconds;
            _slice = (_slice + 1) % Slices;
            try
            {
                _clock.Start();
                var agents = mission.Agents;
                for (var i = 0; i < agents.Count; i++)
                {
                    var agent = agents[i];
                    if (agent != null && agent.Index % Slices == _slice && agent.IsHuman) Look(mission, agent, now);
                }
            }
            catch (Exception ex)
            {
                // Fail safe: the lines stand as the game has them for the rest of this battle.
                _failed = true;
                BackInLine();
                Log.Error(IdleArchersFeature.FeatureId, ex, "tick");
            }
            finally
            {
                _clock.Stop();
            }
        }

        public override void OnRemoveBehavior()
        {
            if (Current == this) Current = null;
            if (_battle && _looks > 0)
            {
                LastSummary = string.Format(CultureInfo.InvariantCulture,
                    "archers on foot: {0} look(s), {1} times one turned to their target, {2} times one left the line, {3} back in line, {8} times one was given a target; {4} shots, {5} by turned and {6} by loose archers; {7:0.00} ms a check",
                    _looks, _turned, _loose, _back, _shots, _shotsTurned, _shotsLoose, _clock.Elapsed.TotalMilliseconds / Math.Max(1f, _next / SliceSeconds), _given);
                Log.Info("A" + LastSummary.Substring(1) + ".");
            }

            base.OnRemoveBehavior();
        }

        private void Look(Mission mission, Agent agent, float now)
        {
            var index = agent.Index;
            if (index < 0) return;
            if (index >= _archers.Length) Array.Resize(ref _archers, Math.Max(index + 1, _archers.Length * 2));
            var formation = agent.Formation;
            if (!Concerns(agent, formation, out var charging))
            {
                Set(agent, index, formation, ArcherStance.InLine);
                _archers[index].LastBusy = now;
                return;
            }

            _looks++;
            if (IsBusy(agent)) _archers[index].LastBusy = now;
            var stance = _archers[index].Stance;
            var idle = now - _archers[index].LastBusy;
            if (charging)
            {
                // The line goes for the enemy already; only one whose AI has lost sight of every enemy needs a word.
                Set(agent, index, formation, ArcherStance.InLine);
                if (idle >= IdleArchers.TurnSeconds) Target(mission, agent, agent.Position.AsVec2, idle);
                return;
            }

            if (stance == ArcherStance.InLine && idle < IdleArchers.TurnSeconds) return;

            var position = agent.Position.AsVec2;
            var target = Target(mission, agent, position, idle);
            var enemy = target == null ? -1f : target.Position.AsVec2.Distance(position);
            var place = formation.GetOrderPositionOfUnit(agent);
            var next = IdleArchers.Next(stance, idle, enemy, place.IsValid ? place.AsVec2.Distance(position) : 0f);
            if (target != null && enemy > 0.1f) _archers[index].Facing = (target.Position.AsVec2 - position).Normalized();
            Set(agent, index, formation, next);
        }

        /// <summary>An archer or crossbowman on foot with something left to shoot, in a line an AI leads.</summary>
        private static bool Concerns(Agent agent, Formation formation, out bool charging)
        {
            charging = false;
            if (formation == null || agent.HasMount || !MissionAgents.IsLocalAi(agent) || agent.IsMainAgent || agent.IsDetachedFromFormation || agent.IsRetreating() || agent.IsRunningAway) return false;
            if (!formation.IsAIControlled || !HasShots(agent)) return false;
            if (formation.FiringOrder.OrderEnum == FiringOrder.RangedWeaponUsageOrderEnum.HoldYourFire) return false;
            var order = formation.GetReadonlyMovementOrderReference().OrderEnum;
            charging = order == MovementOrder.MovementOrderEnum.Charge || order == MovementOrder.MovementOrderEnum.ChargeToTarget;
            return charging || order == MovementOrder.MovementOrderEnum.Move || order == MovementOrder.MovementOrderEnum.Stop;
        }

        private static bool HasShots(Agent agent)
        {
            var equipment = agent.Equipment;
            var bow = false;
            var shots = false;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
            {
                var weapon = equipment[slot];
                if (weapon.IsEmpty) continue;
                if (weapon.IsAnyAmmo()) shots |= weapon.Amount > 0;
                else if (weapon.CurrentUsageItem != null && weapon.CurrentUsageItem.IsRangedWeapon && !weapon.CurrentUsageItem.IsConsumable)
                {
                    bow = true;
                    shots |= weapon.Ammo > 0;
                }
            }

            return bow && shots;
        }

        private static bool IsBusy(Agent agent)
        {
            var action = agent.GetCurrentActionType(1);
            return action >= Agent.ActionCodeType.DefendFist && action < Agent.ActionCodeType.CombatAllEnd ||
                   action >= Agent.ActionCodeType.StrikeBegin && action <= Agent.ActionCodeType.StrikeEnd ||
                   action == Agent.ActionCodeType.EquipUnequip || agent.Velocity.AsVec2.LengthSquared > IdleArchers.StandingSpeed * IdleArchers.StandingSpeed;
        }

        /// <summary>
        /// The enemy an archer is after. An AI that has none, or has been idle over one far off, is given the nearest: the game
        /// lets an archer keep a target they can't shoot at while others come close.
        /// </summary>
        private Agent Target(Mission mission, Agent agent, Vec2 position, float idle)
        {
            var target = agent.GetTargetAgent();
            if (target != null && (!target.IsActive() || !target.IsEnemyOf(agent))) target = null;
            if (target != null && idle < IdleArchers.SwitchSeconds) return target;
            var nearest = Nearest(mission, agent, position);
            if (nearest == null || nearest == target) return target;
            if (target != null && !IdleArchers.Closer(nearest.Position.AsVec2.Distance(position), target.Position.AsVec2.Distance(position))) return target;
            agent.SetTargetAgent(nearest);
            _given++;
            return nearest;
        }

        /// <summary>The nearest enemy; one who runs away only when there is no other.</summary>
        private Agent Nearest(Mission mission, Agent agent, Vec2 position)
        {
            mission.GetNearbyEnemyAgents(position, IdleArchers.ReachMetres, agent.Team, _nearby);
            Agent nearest = null;
            var best = float.MaxValue;
            for (var i = 0; i < _nearby.Count; i++)
            {
                var other = _nearby[i];
                if (other == null || !other.IsHuman || !other.IsActive()) continue;
                var distance = other.Position.AsVec2.DistanceSquared(position);
                if (other.IsRunningAway) distance += Away;
                if (distance >= best) continue;
                best = distance;
                nearest = other;
            }

            return nearest;
        }

        private void Set(Agent agent, int index, Formation formation, ArcherStance stance)
        {
            var before = _archers[index].Stance;
            if (before == stance && stance != ArcherStance.Loose) return;
            _archers[index].Stance = stance;
            if (stance == ArcherStance.Loose)
            {
                // As under a charge: they go for the enemy themselves and shoot as soon as they can. Set again at every
                // look, because every new order for the formation sets its own values.
                agent.HumanAIComponent?.SetBehaviorValueSet(HumanAIComponent.BehaviorValueSet.Charge);
                if (before != ArcherStance.Loose) _loose++;
                return;
            }

            if (stance == ArcherStance.Turned) _turned++;
            else _back++;
            if (before == ArcherStance.Loose && formation != null && agent.IsActive())
                agent.HumanAIComponent?.RefreshBehaviorValues(formation.GetReadonlyMovementOrderReference().OrderEnum, formation.ArrangementOrder.OrderEnum);
        }

        private void BackInLine()
        {
            var agents = Mission?.Agents;
            if (agents == null) return;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent != null && agent.Index >= 0 && agent.Index < _archers.Length) Set(agent, agent.Index, agent.Formation, ArcherStance.InLine);
            }
        }

        private void Clear(int index)
        {
            if (index < 0 || index >= _archers.Length) return;
            _archers[index] = new Archer { LastBusy = Mission.CurrentTime };
        }

        /// <summary>For the patch, on any thread; reads only.</summary>
        internal ArcherStance StanceOf(Agent agent, out Vec2 facing)
        {
            var archers = _archers;
            var index = agent.Index;
            if (index < 0 || index >= archers.Length)
            {
                facing = Vec2.Zero;
                return ArcherStance.InLine;
            }

            facing = archers[index].Facing;
            return archers[index].Stance;
        }
    }

    /// <summary>After the game's formation movement has set an archer's place and facing: their own facing, or none at all.</summary>
    [HarmonyPatch(typeof(HumanAIComponent), nameof(HumanAIComponent.ParallelUpdateFormationMovement))]
    internal static class IdleArchersPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Agent ___Agent)
        {
            var logic = IdleArchersLogic.Current;
            if (logic == null || ___Agent == null) return;
            var stance = logic.StanceOf(___Agent, out var facing);
            if (stance == ArcherStance.InLine) return;
            if (stance == ArcherStance.Loose) ___Agent.SetFormationFrameDisabled();
            else if (facing.IsNonZero()) ___Agent.SetFormationFrameEnabled(___Agent.GetWorldPosition(), facing, Vec2.Zero, 1f);
        }
    }
}
