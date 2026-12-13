using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Troops built off the map (DECISIONS CO33). When one player's game leaves a co-op battle, Coop hands the battle to
    /// another player and fields the reserves with neither a place nor a formation. The game then takes the place from
    /// that side's deployment plan, which the machine that took over never made: its centre is the scene's corner,
    /// (0, 0), outside the battle area ("Agent initial frame is out of walkable area: x:0.00 y:0.00" in the game's log),
    /// and the engine moves a soldier built there to whatever walkable ground it finds, wherever that is. Battle only,
    /// every machine; nothing is saved.
    /// </summary>
    public sealed class StraySpawnFeature : Feature
    {
        internal const string FeatureId = "coop.stray_spawns";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CoopStraySpawns;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new StraySpawnLogic());

        public override string Describe() => StraySpawnLogic.LastSummary ?? "no troops placed off the map yet";
    }

    /// <summary>
    /// Mission.SpawnAgent, before the soldier is built: see <see cref="StraySpawnLogic.BeforeSpawn"/>.
    /// </summary>
    [HarmonyPatch(typeof(Mission), nameof(Mission.SpawnAgent), new[] { typeof(AgentBuildData), typeof(bool), typeof(Equipment), typeof(ItemObject) })]
    internal static class StraySpawnPatch
    {
        private static void Prefix(Mission __instance, AgentBuildData agentBuildData) => StraySpawnLogic.BeforeSpawn(__instance, agentBuildData);
    }

    /// <summary>
    /// Before a soldier is built, when the place the game would give him is within a metre of the scene's corner and
    /// outside the battle area, the build data gets a place on the map instead: his side's reinforcement point for his
    /// troop's formation (the plan's frame), or else where a soldier of his side was last built on the map, or else where
    /// one stands. The base game never builds a soldier there. A soldier found at the corner after he is built (should the
    /// engine leave one there) is moved on the next tick the same way. In a siege, once a minute after deployment, the log
    /// says so when at least four in five of the attackers have moved less than two metres in that minute, counting those
    /// this machine runs and, apart, those another machine runs (whose movement only copies that machine's): a stalled
    /// assault shows in the log.
    /// </summary>
    internal sealed class StraySpawnLogic : MissionLogic
    {
        internal static string LastSummary;

        /// <summary>Soldiers the last battle placed or moved away from the corner (read by the autotest).</summary>
        internal static int LastMoved;

        /// <summary>Siege-watch lines the last battle logged (read by the autotest).</summary>
        internal static int LastStallLines;

        private const float CornerRadius = 1f;
        private const float WatchSeconds = 60f;
        private const float StillMetres = 2f;
        private const int WatchMinimum = 20;

        private static bool _spawnFailed;

        private readonly List<Agent> _pending = new List<Agent>();
        private readonly Dictionary<Team, KeyValuePair<Vec3, Vec2>> _lastBuilt = new Dictionary<Team, KeyValuePair<Vec3, Vec2>>();
        private Vec2[] _watchFrom = new Vec2[256];
        private bool[] _watched = new bool[256];
        private bool _siege;
        private bool _failed;
        private float _nextWatch;
        private int _placed;
        private int _notPlaced;
        private int _placedToLog;
        private int _notPlacedToLog;
        private int _stallLines;

        public override void AfterStart()
        {
            try
            {
                LastMoved = 0;
                LastStallLines = 0;
                _spawnFailed = false;
                _siege = Mission != null && (Mission.IsSiegeBattle || Mission.IsSallyOutBattle);
            }
            catch (Exception ex)
            {
                Log.Error(StraySpawnFeature.FeatureId, ex, "AfterStart");
            }
        }

        /// <summary>
        /// Called by <see cref="StraySpawnPatch"/> as Mission.SpawnAgent starts. The game takes a soldier's place from the
        /// build data or, when there is none and no formation, from the side's plan (the same call is made here first,
        /// which changes nothing); the player's hero has a frame of his own.
        /// </summary>
        internal static void BeforeSpawn(Mission mission, AgentBuildData data)
        {
            if (_spawnFailed || mission == null || data == null) return;
            try
            {
                var team = data.AgentTeam;
                if (team == null || data.AgentCharacter == null) return;
                if (!mission.IsFieldBattle && !mission.IsSiegeBattle && !mission.IsSallyOutBattle) return;
                if (!Settings.On(K.CoopStraySpawns)) return;
                Vec3 requested;
                var initial = data.AgentInitialPosition;
                if (initial.HasValue)
                {
                    requested = initial.Value;
                }
                else
                {
                    if (data.AgentFormation != null || data.AgentCharacter == Game.Current?.PlayerTroop) return;
                    mission.GetFormationSpawnFrame(team, FormationClass.Unset, data.AgentIsReinforcement, out var spawn, out _, true);
                    requested = spawn.GetGroundVec3();
                }

                if (!AtCorner(mission, requested)) return;
                mission.GetMissionBehavior<StraySpawnLogic>()?.Place(mission, data, team);
            }
            catch (Exception ex)
            {
                _spawnFailed = true;
                Log.Error(StraySpawnFeature.FeatureId, ex, "spawn");
            }
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            try
            {
                if (_failed || agent == null || !agent.IsHuman || !Settings.On(K.CoopStraySpawns)) return;
                var mission = Mission;
                if (mission == null) return;
                var position = agent.Position;
                if (AtCorner(mission, position))
                {
                    _pending.Add(agent);
                    return;
                }

                if (agent.Team != null && OnTheMap(mission, position))
                    _lastBuilt[agent.Team] = new KeyValuePair<Vec3, Vec2>(position, agent.LookDirection.AsVec2);
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(StraySpawnFeature.FeatureId, ex, "agent build");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (_failed) return;
            var mission = Mission;
            if (mission == null) return;
            try
            {
                if (_placedToLog > 0 || _notPlacedToLog > 0) LogPlaced();
                if (_pending.Count > 0) MovePending(mission);
                if (_siege && mission.IsDeploymentFinished && !mission.MissionEnded && Settings.On(K.CoopStraySpawns)) Watch(mission);
            }
            catch (Exception ex)
            {
                _failed = true;
                _pending.Clear();
                Log.Error(StraySpawnFeature.FeatureId, ex, "tick");
            }
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                if (_placed > 0 || _notPlaced > 0)
                {
                    LastSummary = "last battle: " + _placed + " soldier(s) given a place on the map instead of its corner" +
                                  (_notPlaced > 0 ? ", " + _notPlaced + " not (no place found)" : "");
                    Log.Info("Troops off the map: " + LastSummary + ".");
                }
            }
            catch (Exception ex)
            {
                Log.Error(StraySpawnFeature.FeatureId, ex, "remove");
            }

            base.OnRemoveBehavior();
        }

        private void Place(Mission mission, AgentBuildData data, Team team)
        {
            if (TryFindPlace(mission, team, data.AgentCharacter.DefaultFormationClass, null, out var place, out var direction))
            {
                data.InitialPosition(in place).InitialDirection(in direction);
                Count(true);
            }
            else
            {
                Count(false);
            }
        }

        private void MovePending(Mission mission)
        {
            for (var i = 0; i < _pending.Count; i++)
            {
                var agent = _pending[i];
                if (agent == null || !agent.IsActive() || !MissionAgents.IsLocalAi(agent) || agent.Team == null || !AtCorner(mission, agent.Position)) continue;
                var formationClass = agent.Formation?.FormationIndex ?? agent.Character?.DefaultFormationClass ?? FormationClass.Infantry;
                if (TryFindPlace(mission, agent.Team, formationClass, agent, out var place, out var direction))
                {
                    agent.TeleportToPosition(place);
                    agent.SetMovementDirection(direction);
                    Count(true);
                }
                else
                {
                    Count(false);
                }
            }

            _pending.Clear();
        }

        private void Count(bool placed)
        {
            if (placed)
            {
                _placed++;
                _placedToLog++;
            }
            else
            {
                _notPlaced++;
                _notPlacedToLog++;
            }

            LastMoved = _placed;
        }

        private void LogPlaced()
        {
            Log.Info("[" + StraySpawnFeature.FeatureId + "] " + _placedToLog + " soldier(s) the game would have put at the map's corner given their " +
                     "side's reinforcement point instead" + (_notPlacedToLog > 0 ? "; " + _notPlacedToLog + " not (no place found)" : "") + ".");
            _placedToLog = 0;
            _notPlacedToLog = 0;
        }

        private bool TryFindPlace(Mission mission, Team team, FormationClass formationClass, Agent ignore, out Vec3 place, out Vec2 direction)
        {
            place = Vec3.Zero;
            direction = Vec2.Forward;
            try
            {
                mission.GetFormationSpawnFrame(team, formationClass, true, out var spawn, out var spawnDirection, true);
                var ground = spawn.GetGroundVec3();
                if (spawn.IsValid && OnTheMap(mission, ground))
                {
                    place = ground;
                    direction = Facing(spawnDirection);
                    return true;
                }
            }
            catch (Exception)
            {
                // No deployment plan for this side (some missions have none): fall back to where its soldiers are.
            }

            if (_lastBuilt.TryGetValue(team, out var last) && OnTheMap(mission, last.Key))
            {
                place = last.Key;
                direction = Facing(last.Value);
                return true;
            }

            var agents = team.ActiveAgents;
            for (var i = 0; i < agents.Count; i++)
            {
                var other = agents[i];
                if (other == null || other == ignore || !other.IsHuman || !other.IsActive() || !OnTheMap(mission, other.Position)) continue;
                place = other.Position;
                direction = Facing(other.LookDirection.AsVec2);
                return true;
            }

            return false;
        }

        private static Vec2 Facing(Vec2 direction) => direction.IsNonZero() ? direction.Normalized() : Vec2.Forward;

        private static bool AtCorner(Mission mission, Vec3 position)
            => Math.Abs(position.x) <= CornerRadius && Math.Abs(position.y) <= CornerRadius && !mission.IsPositionInsideBoundaries(position.AsVec2);

        private static bool OnTheMap(Mission mission, Vec3 position)
            => (Math.Abs(position.x) > CornerRadius || Math.Abs(position.y) > CornerRadius) && mission.IsPositionInsideBoundaries(position.AsVec2);

        /// <summary>Once a minute: soldiers that moved less than two metres since the last look.</summary>
        private void Watch(Mission mission)
        {
            var now = mission.CurrentTime;
            if (now < _nextWatch) return;
            var first = _nextWatch <= 0f;
            _nextWatch = now + WatchSeconds;
            int attackers = 0, attackersStill = 0, defenders = 0, defendersStill = 0, queued = 0, onMachines = 0;
            int otherAttackers = 0, otherAttackersStill = 0, otherDefenders = 0, otherDefendersStill = 0;
            var agents = mission.Agents;
            var maxIndex = 0;
            for (var i = 0; i < agents.Count; i++) maxIndex = Math.Max(maxIndex, agents[i]?.Index ?? 0);
            if (maxIndex >= _watchFrom.Length)
            {
                Array.Resize(ref _watchFrom, maxIndex + 1);
                Array.Resize(ref _watched, maxIndex + 1);
            }

            var seen = new bool[_watched.Length];
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null || !agent.IsHuman || !agent.IsActive() || agent.Team == null) continue;
                var local = MissionAgents.IsLocalAi(agent);
                if (!local && !MissionAgents.IsRemotePuppet(agent)) continue;
                var index = agent.Index;
                if (index < 0 || index >= _watched.Length) continue;
                var position = agent.Position.AsVec2;
                seen[index] = true;
                if (!first && _watched[index])
                {
                    var still = position.DistanceSquared(_watchFrom[index]) < StillMetres * StillMetres;
                    var side = agent.Team.Side;
                    if (local)
                    {
                        if (side == BattleSideEnum.Attacker)
                        {
                            attackers++;
                            if (still) attackersStill++;
                        }
                        else if (side == BattleSideEnum.Defender)
                        {
                            defenders++;
                            if (still) defendersStill++;
                        }

                        if (still && agent.IsInLadderQueue) queued++;
                        if (still && agent.IsUsingGameObject) onMachines++;
                    }
                    else if (side == BattleSideEnum.Attacker)
                    {
                        otherAttackers++;
                        if (still) otherAttackersStill++;
                    }
                    else if (side == BattleSideEnum.Defender)
                    {
                        otherDefenders++;
                        if (still) otherDefendersStill++;
                    }
                }

                _watchFrom[index] = position;
            }

            _watched = seen;
            if (first) return;
            if (!Stalled(attackers, attackersStill) && !Stalled(otherAttackers, otherAttackersStill)) return;
            _stallLines++;
            LastStallLines = _stallLines;
            if (_stallLines > 30) return;
            Log.Info("[" + StraySpawnFeature.FeatureId + "] siege watch: of the soldiers this machine runs, " + attackersStill + " of " +
                     attackers + " attackers and " + defendersStill + " of " + defenders + " defenders moved less than " +
                     StillMetres + " m in the last minute (" + queued + " of them waiting at ladders, " + onMachines +
                     " using engines, piles or ladders)" +
                     (otherAttackers + otherDefenders > 0
                         ? "; of those another machine runs, " + otherAttackersStill + " of " + otherAttackers + " attackers and " +
                           otherDefendersStill + " of " + otherDefenders + " defenders"
                         : "") + ".");
        }

        private static bool Stalled(int count, int still) => count >= WatchMinimum && still * 5 >= count * 4;
    }
}
