using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// How AI horse archers fare in a test battle (DECISIONS AT38): once a second how far each rider with a bow is from the
    /// nearest enemy on foot and on horseback, and what each side's riders did and lost. It changes nothing in the battle.
    /// </summary>
    internal sealed class AutotestHorseArchers : MissionLogic
    {
        private sealed class Side
        {
            public int Riders, Looks, NearFoot, NearHorse, Downed, Downs, Shots, Hits, FastShots;
            public double Distance;
        }

        private readonly Dictionary<BattleSideEnum, Side> _sides = new Dictionary<BattleSideEnum, Side>();
        private readonly HashSet<Agent> _riders = new HashSet<Agent>();
        private float _next;
        private int _second;
        private int _lines;

        /// <summary>Every five seconds what each formation of horse archers does, for the first ten minutes of a battle.</summary>
        private void Trace()
        {
            if (_lines > 240) return;
            foreach (var team in Mission.Teams)
            {
                foreach (var formation in team.FormationsIncludingEmpty)
                {
                    if (formation.CountOfUnits < 5 || !formation.QuerySystem.IsRangedCavalryFormation) continue;
                    var at = formation.CachedAveragePosition;
                    string foot = "-", horse = "-";
                    double footWay = double.MaxValue, horseWay = double.MaxValue;
                    foreach (var other in Mission.Teams)
                    {
                        if (!other.IsEnemyOf(team)) continue;
                        foreach (var enemy in other.FormationsIncludingEmpty)
                        {
                            if (enemy.CountOfUnits < 5) continue;
                            var way = enemy.CachedAveragePosition.Distance(at);
                            var text = way.ToString("0", CultureInfo.InvariantCulture) + "m x" + enemy.CountOfUnits + " " + enemy.CachedCurrentVelocity.Length.ToString("0", CultureInfo.InvariantCulture) + "m/s " +
                                       enemy.AI?.ActiveBehavior?.GetType().Name.Replace("Behavior", string.Empty);
                            if (enemy.QuerySystem.IsCavalryFormation || enemy.QuerySystem.IsRangedCavalryFormation)
                            {
                                if (way >= horseWay) continue;
                                horseWay = way;
                                horse = text;
                            }
                            else if (way < footWay)
                            {
                                footWay = way;
                                foot = text;
                            }
                        }
                    }

                    var goal = formation.GetReadonlyMovementOrderReference().OrderEnum;
                    var target = formation.CreateNewOrderWorldPosition(TaleWorlds.Engine.WorldPosition.WorldPositionEnforcedCache.None).AsVec2;
                    _lines++;
                    Log.Info(string.Format(CultureInfo.InvariantCulture, "[autotest] ha {0:0}s {1} x{2} at {3:0},{4:0} {5:0}m/s, {6} {7} to {8:0}m off, wide {9:0} deep {10:0}; foot {11}; horse {12}",
                        Mission.CurrentTime, team.Side == BattleSideEnum.Attacker ? "A" : "D", formation.CountOfUnits, at.x, at.y, formation.CachedCurrentVelocity.Length,
                        formation.AI?.ActiveBehavior?.GetType().Name.Replace("Behavior", string.Empty), goal, target.Distance(at), formation.Width, formation.Depth, foot, horse));
                }
            }
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (agent == null || !agent.IsHuman || agent.IsPlayerControlled || agent.Team == null || !agent.HasMount || agent.Character == null || !agent.Character.IsRanged) return;
            _riders.Add(agent);
            Of(agent).Riders++;
        }

        public override void OnAgentRemoved(Agent affected, Agent affector, AgentState state, KillingBlow blow)
        {
            if (affected == null || !affected.IsHuman || state != AgentState.Killed && state != AgentState.Unconscious) return;
            if (_riders.Remove(affected)) Of(affected).Downed++;
            if (affector != null && _riders.Contains(affector)) Of(affector).Downs++;
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, TaleWorlds.Library.Vec3 position, TaleWorlds.Library.Vec3 velocity, TaleWorlds.Library.Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            if (shooterAgent == null || !_riders.Contains(shooterAgent)) return;
            Of(shooterAgent).Shots++;
            if (shooterAgent.HasMount && shooterAgent.MountAgent.MovementVelocity.Length > 6f) Of(shooterAgent).FastShots++;
        }

        public override void OnMissileHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData)
        {
            if (attacker != null && victim != null && _riders.Contains(attacker) && victim.IsEnemyOf(attacker) && !collisionData.AttackBlockedWithShield) Of(attacker).Hits++;
        }

        public override void OnMissionTick(float dt)
        {
            if (Mission.CurrentTime < _next) return;
            _next = Mission.CurrentTime + 1f;
            if (++_second % 5 == 0) Trace();
            foreach (var rider in _riders)
            {
                if (!rider.IsActive() || rider.Team == null || !rider.HasMount) continue;
                double foot = double.MaxValue, horse = double.MaxValue;
                foreach (var other in Mission.Agents)
                {
                    if (!other.IsHuman || !other.IsActive() || other.Team == null || !other.Team.IsEnemyOf(rider.Team)) continue;
                    var distance = other.Position.AsVec2.Distance(rider.Position.AsVec2);
                    if (other.HasMount) horse = Math.Min(horse, distance);
                    else foot = Math.Min(foot, distance);
                }

                if (foot > 200 && horse > 200) continue;
                var side = Of(rider);
                side.Looks++;
                side.Distance += Math.Min(200, foot);
                if (foot < 15) side.NearFoot++;
                if (horse < 10) side.NearHorse++;
            }
        }

        protected override void OnEndMission()
        {
            foreach (var pair in _sides)
            {
                var side = pair.Value;
                var looks = Math.Max(1, side.Looks);
                Log.Info(string.Format(CultureInfo.InvariantCulture,
                    "[autotest] horse archers, {0}: {1} riders, {2} fell, {3} enemies fell to them; nearest enemy on foot {4:0} m on average, within 15 m {5:0}% of the time, an enemy rider within 10 m {6:0}%; {7} arrows shot ({8} at a gallop), {9} hits past the shields.",
                    pair.Key, side.Riders, side.Downed, side.Downs, side.Distance / looks, 100.0 * side.NearFoot / looks, 100.0 * side.NearHorse / looks, side.Shots, side.FastShots, side.Hits));
            }
        }

        private Side Of(Agent agent)
        {
            var key = agent.Team?.Side ?? BattleSideEnum.None;
            if (!_sides.TryGetValue(key, out var side)) _sides[key] = side = new Side();
            return side;
        }
    }
}
