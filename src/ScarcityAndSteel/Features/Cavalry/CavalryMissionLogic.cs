using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Cavalry;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Cavalry AI for one battle: full gallop, lance switch, cycle charge (spread targets, push through crowds),
    /// Follow Me, and charge fear. Added to every mission on every machine; it only ever steers agents this machine
    /// simulates (<see cref="MissionAgents.IsLocalAi"/>), so in Coop each machine steers its own riders and the game's
    /// movement replication shows the result to the other players. Works from formation movement orders only, so it
    /// coexists with the team AI and the player's orders: a charge order enables the cycle, any other order ends it.
    /// Runs on the main thread at the AI tick interval (default 10 Hz). The per-tick path does not allocate.
    /// Nothing is saved; all state lives for one battle.
    /// </summary>
    internal sealed class CavalryMissionLogic : MissionLogic
    {
        private const float ReissueDistanceSq = 1f;
        private const float ReissueInterval = 1f;
        private const float FollowReassignInterval = 2f;
        private const int FaceKey = 1 << 24;
        private const int MaxSpreadEnemies = 400;

        private readonly List<FormationSession> _sessions = new List<FormationSession>();
        private readonly List<FearEntry> _fear = new List<FearEntry>();
        private readonly List<Agent> _riders = new List<Agent>(128);
        private readonly List<Agent> _enemies = new List<Agent>(256);
        private readonly Action<Agent> _collectRider;
        private readonly Action<Agent> _collectEnemy;

        private RiderRecord[] _records = new RiderRecord[512];
        private int _recordCount;

        // Scratch buffers for slot and target assignment (grown on demand, never shrunk).
        private V2[] _riderPos = new V2[64];
        private V2[] _enemyPos = new V2[256];
        private int[] _batch = new int[64];
        private int[] _result = new int[64];
        private int[] _load = new int[256];
        private float[] _keys = new float[64];
        private int[] _order = new int[64];
        private float[] _lateral = new float[64];
        private float[] _depth = new float[64];
        private int[] _fileOut = new int[64];
        private int[] _rankOut = new int[64];

        // Every rider's position and team, read once per update when a threat check needs them (DECISIONS PF3).
        private float[] _threatX = new float[256];
        private float[] _threatY = new float[256];
        private int[] _threatTeam = new int[256];
        private bool[] _threatEnemy = new bool[8];
        private Team[] _threatTeams = new Team[8];
        private int _threatCount;
        private int _threatTeamCount;
        private int _threatStamp = -1;
        private Team _threatAsking;

        private CavalryTuning _t;
        private float _nextTick;
        private int _tick;
        private int _steered;
        private bool _steering;
        private bool _fearLive;

        public CavalryMissionLogic()
        {
            _collectRider = CollectRider;
            _collectEnemy = CollectEnemy;
        }

        /// <summary>A battle with this logic is running (for the status line).</summary>
        internal static bool Running { get; private set; }

        /// <summary>Riders currently steered (scripted, target-locked or at full speed).</summary>
        internal static int SteeredRiders { get; private set; }

        /// <summary>Men currently panicking from a charge.</summary>
        internal static int PanickedMen { get; private set; }

        private struct Steer
        {
            public bool Script;
            public Vec2 Pos;
            public Agent.AIScriptedFrameFlags Flags;
            public bool Face;
            public float Facing;
            public Agent Lock;
            public bool FullSpeed;
        }

        // Not OnBehaviorInitialize: the game calls that before it asks the modules for their behaviours, so a logic
        // added in OnMissionBehaviorInitialize never gets it. EarlyStart runs for every behaviour after that step.
        public override void EarlyStart()
        {
            base.EarlyStart();
            try
            {
                CavalrySpeedFlags.Begin();
                _t = CavalryTuning.Read();
                Running = true;
                SteeredRiders = 0;
                PanickedMen = 0;
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Ai, ex, "init");
            }
        }

        public override void OnEndMissionInternal()
        {
            try
            {
                ReleaseAll(true);
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Ai, ex, "end mission");
            }

            base.OnEndMissionInternal();
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                // The mission is being torn down: forget everything without calling into agents.
                ReleaseAll(false);
                CavalrySpeedFlags.End();
                CavalryAgents.ClearCaches();
                Running = false;
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Ai, ex, "remove");
            }

            base.OnRemoveBehavior();
        }

        public override void OnMissionTick(float dt)
        {
            var mission = Mission;
            if (mission == null) return;
            var now = mission.CurrentTime;
            if (now < _nextTick) return;

            try
            {
                var battle = mission.IsFieldBattle || mission.IsSallyOutBattle || mission.IsSiegeBattle;
                if (!battle && !_steering && _fear.Count == 0)
                {
                    _nextTick = now + 1f;
                    return;
                }

                _t = CavalryTuning.Read();
                _nextTick = now + Clamp(_t.TickInterval, 0.05f, 0.5f);
                _tick++;
                Tick(mission, now, battle);
            }
            catch (Exception ex)
            {
                // Fail safe: hand every agent back to the game and back off.
                _nextTick = now + 5f;
                Log.Error(CavalryIds.Ai, ex, "tick");
                try
                {
                    ReleaseAll(true);
                }
                catch (Exception inner)
                {
                    Log.Error(CavalryIds.Ai, inner, "release after error");
                }
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            try
            {
                if (affectedAgent == null) return;
                var i = affectedAgent.Index;
                if (i >= 0 && i < _records.Length && ReferenceEquals(_records[i].Agent, affectedAgent)) _records[i] = default(RiderRecord);
                CavalrySpeedFlags.Set(affectedAgent, false);
                for (var k = _fear.Count - 1; k >= 0; k--)
                {
                    if (ReferenceEquals(_fear[k].Agent, affectedAgent)) _fear.RemoveAt(k);
                }
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Ai, ex, "agent removed");
            }
        }

        /// <summary>
        /// Charge fear. In Coop the blow is registered (and this fires) on the machine that simulates the victim, which
        /// is also the only machine allowed to roll the dice and move him.
        /// </summary>
        public override void OnAgentHit(Agent affectedAgent, Agent affectorAgent, in MissionWeapon affectorWeapon, in Blow blow,
            in AttackCollisionData attackCollisionData)
        {
            try
            {
                if (!_fearLive) return;
                if ((blow.BlowFlag & (BlowFlags.KnockBack | BlowFlags.KnockDown)) == 0) return;
                if (!attackCollisionData.IsHorseCharge) return;
                TryPanic(affectedAgent, affectorAgent, blow.Direction.AsVec2, (blow.BlowFlag & BlowFlags.KnockDown) != 0);
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Fear, ex, "hit");
            }
        }

        private void Tick(Mission mission, float now, bool battle)
        {
            var live = battle && !mission.MissionEnded && !mission.IsMissionEnding && mission.Mode != MissionMode.Deployment &&
                       !mission.IsTeleportingAgents;

            if (live && _t.AnySteering)
            {
                // Scripted movement (cycle charge, push, Follow Me) only where there is room to manoeuvre.
                var open = mission.IsFieldBattle || mission.IsSallyOutBattle;
                _steered = 0;
                var teams = mission.Teams;
                var taomLeads = TaomBattles.SmartCavalry;
                for (var ti = 0; ti < teams.Count; ti++)
                {
                    var ownCharges = !taomLeads || teams[ti] != mission.PlayerTeam;
                    var formations = teams[ti].FormationsIncludingSpecialAndEmpty;
                    for (var fi = 0; fi < formations.Count; fi++)
                    {
                        var f = formations[fi];
                        if (f != null && f.CountOfUnits > 0 && f.HasAnyMountedUnit) TickFormation(mission, f, now, open, ownCharges);
                    }
                }

                SweepUnseen();
                for (var i = 0; i < _sessions.Count; i++)
                {
                    var s = _sessions[i];
                    if (s.SeenTick != _tick && (s.Machine.Phase != CyclePhase.Off || s.Following)) s.Stop();
                }

                _steering = true;
                SteeredRiders = _steered;
            }
            else if (_steering)
            {
                ReleaseRiders(true);
            }

            TickFear(mission, now, live && _t.Fear);
        }

        /// <param name="ownCharges">False where TAOM leads this formation's charges: then only its lances and Follow Me are ours.</param>
        private void TickFormation(Mission mission, Formation f, float now, bool open, bool ownCharges)
        {
            var s = GetSession(f);
            s.SeenTick = _tick;

            _riders.Clear();
            f.ApplyActionOnEachUnit(_collectRider);
            var n = _riders.Count;
            if (n == 0)
            {
                if (s.Machine.Phase != CyclePhase.Off || s.Following) s.Stop();
                return;
            }

            var lancers = 0;
            for (var k = 0; k < n; k++)
            {
                var a = _riders[k];
                ref var r = ref Bind(a, s);
                r.CanCycle = CavalryAgents.FindCouchableSlot(a) != EquipmentIndex.None;
                if (r.CanCycle) lancers++;
                if (_t.Lance) TryCouchLance(a, ref r, now);
            }

            ref readonly var order = ref f.GetReadonlyMovementOrderReference();
            var kind = order.OrderEnum;

            if (open && _t.Follow && kind == MovementOrder.MovementOrderEnum.Follow)
            {
                var leader = order._targetAgent;
                if (IsMountedPlayer(leader))
                {
                    if (s.Machine.Phase != CyclePhase.Off) s.Machine.Reset();
                    s.PendingTarget = null;
                    s.Gallop = false;
                    TickFollow(mission, s, leader, now);
                    return;
                }
            }

            s.Following = false;
            s.Leader = null;

            var isCharge = ownCharges && (kind == MovementOrder.MovementOrderEnum.Charge || kind == MovementOrder.MovementOrderEnum.ChargeToTarget);
            var orderTarget = kind == MovementOrder.MovementOrderEnum.ChargeToTarget ? order.TargetFormation : null;
            UpdateGallopGate(s, f, isCharge, orderTarget);

            var desired = isCharge && _t.AnyChargeSession ? PickTarget(mission, s, f, kind, orderTarget) : null;
            var cycleOn = open && _t.Cycle && lancers >= Math.Max(1, _t.MinLancers);
            TickCharge(mission, s, f, desired, cycleOn, open, now);
        }

        // ---------------------------------------------------------------- charge: gallop, cycle, spread, push

        private void UpdateGallopGate(FormationSession s, Formation f, bool isCharge, Formation orderTarget)
        {
            if (!isCharge || !_t.Gallop)
            {
                s.Gallop = false;
                return;
            }

            var enemy = orderTarget ?? f.CachedClosestEnemyFormation?.Formation;
            if (enemy == null || enemy.CountOfUnits <= 0)
            {
                s.Gallop = false;
                return;
            }

            var gap = GallopGate.FrontGap(f.CachedAveragePosition.Distance(enemy.CachedAveragePosition), f.Depth, enemy.Depth);
            s.Gallop = GallopGate.Update(s.Gallop, gap, _t.GallopDistance, _t.GallopHysteresis);
        }

        private void TickCharge(Mission mission, FormationSession s, Formation f, Formation desired, bool cycleOn, bool open, float now)
        {
            var m = s.Machine;

            // Target changes take effect at once while nothing is under way, otherwise at the next re-charge.
            if (desired == null)
            {
                s.PendingTarget = null;
            }
            else if (!ReferenceEquals(desired, s.Target))
            {
                var idle = m.Phase == CyclePhase.Off || m.Phase == CyclePhase.Threatened;
                if (idle || !IsValidTarget(s.Target, f) || (m.Phase == CyclePhase.Charging && s.Passed == 0))
                {
                    if (!idle) Restart(s);
                    s.Target = desired;
                    s.PendingTarget = null;
                }
                else
                {
                    s.PendingTarget = desired;
                }
            }
            else
            {
                s.PendingTarget = null;
            }

            var target = desired != null ? s.Target : null;
            var eligible = IsValidTarget(target, f);
            var observation = new CycleObservation
            {
                Eligible = eligible,
                Threat = eligible && IsThreatened(mission, s, f),
                Participants = s.Participants,
                Passed = s.Passed,
                Ready = s.Ready,
            };

            switch (m.Update(now, in observation, in _t.Machine))
            {
                case CycleEvent.Started:
                    BeginCharge(s, f, target, false);
                    break;
                case CycleEvent.Recharge:
                    if (s.PendingTarget != null && IsValidTarget(s.PendingTarget, f))
                    {
                        s.Target = s.PendingTarget;
                        target = s.Target;
                    }

                    s.PendingTarget = null;
                    BeginCharge(s, f, target, true);
                    break;
                case CycleEvent.Released:
                    ReleaseSessionRiders(s);
                    break;
            }

            var phase = m.Phase;
            var active = phase == CyclePhase.Charging || phase == CyclePhase.Regrouping;
            var enemyCentre = Vec2.Zero;
            var halfDepth = 0f;
            if (active)
            {
                enemyCentre = target.CachedAveragePosition;
                var depth = Math.Max(0f, target.Depth);
                halfDepth = depth * 0.5f;
                var reform = CavalryGeometry.ReformPoint(CavalryAgents.ToV2(enemyCentre), CavalryAgents.ToV2(s.Axis), depth, _t.ReformDistance);
                s.Reform = CavalryAgents.ClampInside(mission, CavalryAgents.ToVec2(reform), enemyCentre, _t.BoundaryMargin);
                if (s.AssignSlots) AssignReformSlots(s, enemyCentre);
                if (s.AssignTargets) AssignSpreadTargets(s, target);
            }

            var participants = 0;
            var passed = 0;
            var ready = 0;
            var facing = new Vec2(-s.Axis.x, -s.Axis.y).RotationInRadians;
            for (var k = 0; k < _riders.Count; k++)
            {
                var a = _riders[k];
                ref var r = ref _records[a.Index];
                r.Following = false;
                var steer = default(Steer);

                if (!active)
                {
                    // Vanilla charge or another order: only the gallop gate applies.
                    r.Phase = RiderPhase.Free;
                    r.Assigned = null;
                    steer.FullSpeed = s.Gallop;
                    Apply(a, ref r, in steer, now);
                    continue;
                }

                var pos = a.Position.AsVec2;
                var along = (pos - enemyCentre).DotProduct(s.Axis);
                var cycles = cycleOn && r.CanCycle;
                var slot = Vec2.Zero;
                var slotDistance = float.MaxValue;
                if (cycles)
                {
                    if (r.SlotStamp != s.SlotStamp) FallbackSlot(ref r, s, pos, enemyCentre);
                    slot = SlotPosition(mission, s, r.File, r.Rank, enemyCentre);
                    slotDistance = pos.Distance(slot);
                }

                var riderObservation = new RiderObservation
                {
                    CanCycle = r.CanCycle,
                    Clashed = r.Phase == RiderPhase.Charging && CavalryAgents.AnyEnemyWithin(mission, a, _t.ClashRadius),
                    Along = along,
                    EnemyHalfDepth = halfDepth,
                    DistanceToSlot = slotDistance,
                };
                r.Phase = RiderCycle.Next(r.Phase, phase, cycleOn, in riderObservation, _t.ClearMargin, _t.ArriveRadius);

                switch (r.Phase)
                {
                    case RiderPhase.Charging:
                    {
                        if (r.Assigned != null && !r.Assigned.IsActive()) r.Assigned = null;
                        steer.Lock = r.Assigned;
                        // First charge: the formation's gate. Later charges start from the re-form line: each rider's own gap.
                        steer.FullSpeed = s.Gallop || (_t.Gallop && m.Cycle > 1 && -along - halfDepth <= _t.GallopDistance);
                        if (cycles) participants++;
                        break;
                    }

                    case RiderPhase.RidingThrough:
                    case RiderPhase.Regrouping:
                    {
                        r.Assigned = null;
                        participants++;
                        passed++;
                        var spur = r.Phase == RiderPhase.RidingThrough || slotDistance > _t.SlowRadius;
                        var destination = slot;
                        var flags = Agent.AIScriptedFrameFlags.None;
                        if (_t.Push && open && Pushing(mission, a, ref r, pos, s.Axis, now))
                        {
                            destination = r.PushPoint;
                            flags |= Agent.AIScriptedFrameFlags.NoAttack;
                            spur = true;
                        }

                        if (spur) flags |= Agent.AIScriptedFrameFlags.NeverSlowDown;
                        steer.Script = true;
                        steer.Pos = destination;
                        steer.Flags = flags;
                        steer.FullSpeed = spur;
                        break;
                    }

                    case RiderPhase.Ready:
                        r.Assigned = null;
                        participants++;
                        passed++;
                        ready++;
                        steer.Script = true;
                        steer.Pos = slot;
                        steer.Face = true;
                        steer.Facing = facing;
                        break;

                    default:
                        // Engaged: melee as vanilla (no couchable lance, or cycling off).
                        r.Assigned = null;
                        steer.FullSpeed = s.Gallop;
                        break;
                }

                Apply(a, ref r, in steer, now);
            }

            s.Participants = participants;
            s.Passed = passed;
            s.Ready = ready;
        }

        private void BeginCharge(FormationSession s, Formation f, Formation target, bool fromReform)
        {
            var enemy = target.CachedAveragePosition;
            var from = fromReform ? s.Reform : f.CachedAveragePosition;
            var axis = enemy - from;
            if (axis.LengthSquared < 4f) axis = fromReform ? new Vec2(-s.Axis.x, -s.Axis.y) : f.Direction;
            if (axis.LengthSquared < 1e-6f) axis = new Vec2(0f, 1f);
            axis.Normalize();
            s.Axis = axis;
            s.AssignSlots = true;
            s.AssignTargets = _t.Spread;
            for (var k = 0; k < _riders.Count; k++)
            {
                ref var r = ref _records[_riders[k].Index];
                r.Assigned = null;
                r.PushUntil = 0f;
                if (fromReform) r.Phase = RiderCycle.OnRecharge(r.Phase);
            }
        }

        /// <summary>Every rider of the session goes back to vanilla; the rider pass that follows applies it.</summary>
        private void ReleaseSessionRiders(FormationSession s)
        {
            for (var k = 0; k < _riders.Count; k++)
            {
                ref var r = ref _records[_riders[k].Index];
                r.Phase = RiderPhase.Free;
                r.Assigned = null;
                r.PushUntil = 0f;
            }

            s.Participants = 0;
            s.Passed = 0;
            s.Ready = 0;
        }

        private void Restart(FormationSession s)
        {
            ReleaseSessionRiders(s);
            s.Machine.Reset();
        }

        private bool IsThreatened(Mission mission, FormationSession s, Formation f)
        {
            var need = Math.Max(1, _t.ThreatCount);
            var team = f.Team;
            if (!PrepareThreats(mission, team)) return false;
            if (CountThreats(f.CachedAveragePosition, need) >= need) return true;
            return s.Machine.Phase == CyclePhase.Regrouping && CountThreats(s.Reform, need) >= need;
        }

        private int CountThreats(Vec2 point, int need)
            => ThreatCount.CountWithin(_threatX, _threatY, _threatTeam, _threatCount, _threatEnemy, point.x, point.y, _t.ThreatRadius, need);

        /// <summary>
        /// Reads every rider's position and team once per update, then marks which teams are enemies of
        /// <paramref name="team"/>. Same answer as a nearby-soldier search for mounted enemies, without walking the field
        /// once per check (the game's proximity map only covers 15 m; the threat distance is 35 m).
        /// </summary>
        private bool PrepareThreats(Mission mission, Team team)
        {
            if (team == null) return false;
            if (_threatStamp != _tick)
            {
                _threatStamp = _tick;
                _threatAsking = null;
                _threatCount = 0;
                var teams = mission.Teams;
                _threatTeamCount = Math.Min(teams.Count, _threatTeams.Length);
                for (var i = 0; i < _threatTeamCount; i++) _threatTeams[i] = teams[i];
                var agents = mission.Agents;
                for (var i = 0; i < agents.Count; i++)
                {
                    var a = agents[i];
                    if (a == null || !a.HasMount || !a.IsActive()) continue;
                    var index = TeamIndex(a.Team);
                    if (index < 0) continue;
                    if (_threatCount == _threatX.Length)
                    {
                        Array.Resize(ref _threatX, _threatCount * 2);
                        Array.Resize(ref _threatY, _threatCount * 2);
                        Array.Resize(ref _threatTeam, _threatCount * 2);
                    }

                    var p = a.Position;
                    _threatX[_threatCount] = p.x;
                    _threatY[_threatCount] = p.y;
                    _threatTeam[_threatCount] = index;
                    _threatCount++;
                }
            }

            if (!ReferenceEquals(_threatAsking, team))
            {
                _threatAsking = team;
                for (var i = 0; i < _threatTeamCount; i++)
                {
                    var other = _threatTeams[i];
                    _threatEnemy[i] = other != null && !ReferenceEquals(other, team) && other.IsEnemyOf(team);
                }
            }

            return true;
        }

        private int TeamIndex(Team team)
        {
            if (team == null) return -1;
            for (var i = 0; i < _threatTeamCount; i++)
            {
                if (ReferenceEquals(_threatTeams[i], team)) return i;
            }

            return -1;
        }

        private bool Pushing(Mission mission, Agent a, ref RiderRecord r, Vec2 pos, Vec2 axis, float now)
        {
            if (now < r.PushUntil) return true;
            var speed = CavalryAgents.GroundSpeed(a);
            if (speed >= _t.PushSpeed) return false;
            var need = Math.Max(1, _t.PushCount);
            var crowd = CavalryAgents.CountEnemies(mission, a.Team, pos, _t.PushRadius, false, need);
            if (!PushThrough.HemmedIn(speed, crowd, _t.PushSpeed, need)) return false;
            r.PushUntil = now + _t.PushDuration;
            r.PushPoint = CavalryAgents.ClampInside(mission, pos + axis * _t.PushDistance, pos, _t.BoundaryMargin);
            return true;
        }

        private void AssignReformSlots(FormationSession s, Vec2 enemyCentre)
        {
            s.AssignSlots = false;
            s.SlotStamp++;
            var n = _riders.Count;
            EnsureRiderBuffers(n);
            var axis = CavalryAgents.ToV2(s.Axis);
            var origin = CavalryAgents.ToV2(enemyCentre);
            var count = 0;
            for (var k = 0; k < n; k++)
            {
                var a = _riders[k];
                if (!_records[a.Index].CanCycle) continue;
                var p = CavalryAgents.Pos(a);
                _batch[count] = k;
                _lateral[count] = CavalryGeometry.Lateral(p, origin, axis);
                // Riders furthest ahead go deepest into the line, so later arrivals do not have to cross them.
                _depth[count] = CavalryGeometry.Along(p, origin, axis);
                count++;
            }

            s.Files = CavalryGeometry.Files(count, _t.MaxFiles);
            s.Ranks = Math.Max(1, (count + s.Files - 1) / s.Files);
            if (count == 0) return;
            SlotAssignment.Assign(_lateral, _depth, count, s.Files, _fileOut, _rankOut, _keys, _order);
            for (var i = 0; i < count; i++)
            {
                ref var r = ref _records[_riders[_batch[i]].Index];
                r.File = _fileOut[i];
                r.Rank = _rankOut[i];
                r.SlotStamp = s.SlotStamp;
            }
        }

        /// <summary>A rider who joined mid-cycle: the file nearest his lateral offset, one rank behind the others.</summary>
        private void FallbackSlot(ref RiderRecord r, FormationSession s, Vec2 pos, Vec2 enemyCentre)
        {
            var files = Math.Max(1, s.Files);
            var lateral = CavalryGeometry.Lateral(CavalryAgents.ToV2(pos), CavalryAgents.ToV2(enemyCentre), CavalryAgents.ToV2(s.Axis));
            var file = (int)Math.Round(lateral / Math.Max(0.5f, _t.FileSpacing) + (files - 1) * 0.5f);
            r.File = file < 0 ? 0 : file >= files ? files - 1 : file;
            r.Rank = s.Ranks;
            r.SlotStamp = s.SlotStamp;
        }

        private Vec2 SlotPosition(Mission mission, FormationSession s, int file, int rank, Vec2 inward)
        {
            var p = CavalryGeometry.ReformSlot(CavalryAgents.ToV2(s.Reform), CavalryAgents.ToV2(s.Axis), file, rank, s.Files, _t.FileSpacing,
                _t.RankSpacing);
            return CavalryAgents.ClampInside(mission, CavalryAgents.ToVec2(p), inward, _t.BoundaryMargin);
        }

        private void AssignSpreadTargets(FormationSession s, Formation target)
        {
            s.AssignTargets = false;
            _enemies.Clear();
            target.ApplyActionOnEachUnit(_collectEnemy);
            var enemyCount = Math.Min(_enemies.Count, MaxSpreadEnemies);
            var n = _riders.Count;
            EnsureRiderBuffers(n);
            if (_enemyPos.Length < enemyCount) _enemyPos = new V2[Math.Max(enemyCount, _enemyPos.Length * 2)];
            if (_load.Length < enemyCount) _load = new int[Math.Max(enemyCount, _load.Length * 2)];
            for (var j = 0; j < enemyCount; j++)
            {
                _enemyPos[j] = CavalryAgents.Pos(_enemies[j]);
                _load[j] = 0;
            }

            var riderCount = 0;
            for (var k = 0; k < n; k++)
            {
                var a = _riders[k];
                ref var r = ref _records[a.Index];
                r.Assigned = null;
                if (r.Phase != RiderPhase.Free && r.Phase != RiderPhase.Charging) continue;
                _batch[riderCount] = k;
                _riderPos[riderCount] = CavalryAgents.Pos(a);
                riderCount++;
            }

            if (riderCount > 0 && enemyCount > 0)
            {
                TargetSpread.Assign(_riderPos, riderCount, _enemyPos, enemyCount, CavalryAgents.ToV2(s.Axis), Math.Max(1, _t.PerTarget),
                    _t.DepthWeight, _t.MaxLateral, _result, _load, _keys, _order);
                for (var i = 0; i < riderCount; i++)
                {
                    var j = _result[i];
                    if (j >= 0) _records[_riders[_batch[i]].Index].Assigned = _enemies[j];
                }
            }

            _enemies.Clear();
        }

        private Formation PickTarget(Mission mission, FormationSession s, Formation f, MovementOrder.MovementOrderEnum kind, Formation orderTarget)
        {
            // Right-click on a formation: only an enemy formation on foot starts a cycle; cavalry is fought as vanilla.
            if (kind == MovementOrder.MovementOrderEnum.ChargeToTarget) return IsValidTarget(orderTarget, f) ? orderTarget : null;

            // Plain charge: keep the formation we are cycling through while it stands, else the nearest one on foot.
            if (IsValidTarget(s.Target, f)) return s.Target;
            return NearestEnemyFootFormation(mission, f);
        }

        private static bool IsValidTarget(Formation target, Formation own)
        {
            return target != null && target.CountOfUnits > 0 && target.Team != null && own.Team != null && target.Team.IsEnemyOf(own.Team) &&
                   CavalryAgents.IsFootFormation(target);
        }

        private static Formation NearestEnemyFootFormation(Mission mission, Formation f)
        {
            var own = f.CachedAveragePosition;
            Formation best = null;
            var bestDistance = float.MaxValue;
            var teams = mission.Teams;
            for (var ti = 0; ti < teams.Count; ti++)
            {
                var team = teams[ti];
                if (f.Team == null || !team.IsEnemyOf(f.Team)) continue;
                var formations = team.FormationsIncludingSpecialAndEmpty;
                for (var fi = 0; fi < formations.Count; fi++)
                {
                    var candidate = formations[fi];
                    if (!CavalryAgents.IsFootFormation(candidate)) continue;
                    var d = own.DistanceSquared(candidate.CachedAveragePosition);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = candidate;
                    }
                }
            }

            return best;
        }

        // ---------------------------------------------------------------- lance switch

        private void TryCouchLance(Agent a, ref RiderRecord r, float now)
        {
            if (now < r.NextLanceTry || CavalryAgents.GroundSpeed(a) <= _t.LanceSpeed) return;
            var wielded = a.WieldedWeapon;
            if (CavalryAgents.IsCouchable(wielded)) return;
            if (!wielded.IsEmpty && IsMissileWeapon(wielded) && !HoldsFire(a)) return;
            r.NextLanceTry = now + _t.LanceCooldown;
            var slot = CavalryAgents.FindCouchableSlot(a);
            if (slot == EquipmentIndex.None) return;
            a.TryToWieldWeaponInSlot(slot, Agent.WeaponWieldActionType.WithAnimation, false);
        }

        /// <summary>Bows, crossbows and throwing weapons (anything with a consumable or ranged usage).</summary>
        private static bool IsMissileWeapon(MissionWeapon weapon)
        {
            var usage = weapon.CurrentUsageItem;
            if (usage != null && (usage.IsRangedWeapon || usage.IsConsumable || usage.IsAmmo)) return true;
            return weapon.IsAnyConsumable();
        }

        private static bool HoldsFire(Agent a)
        {
            var f = a.Formation;
            return f != null && f.FiringOrder.OrderEnum == FiringOrder.RangedWeaponUsageOrderEnum.HoldYourFire;
        }

        // ---------------------------------------------------------------- Follow Me

        private static bool IsMountedPlayer(Agent leader)
        {
            return leader != null && leader.IsActive() && leader.IsHuman && leader.HasMount && (leader.IsPlayerControlled || leader == Agent.Main);
        }

        private void TickFollow(Mission mission, FormationSession s, Agent leader, float now)
        {
            var velocity = (leader.MountAgent ?? leader).GetCurrentVelocity();
            var speed = velocity.Length;
            var moving = FollowMe.LeaderMoving(speed, _t.FollowMovingSpeed);
            var leaderPos = leader.Position.AsVec2;

            Vec2 direction;
            if (moving)
            {
                direction = velocity * (1f / speed);
            }
            else if (s.Following && s.FollowDirection.LengthSquared > 0.5f)
            {
                direction = s.FollowDirection;
            }
            else
            {
                direction = leader.LookDirection.AsVec2;
                if (direction.LengthSquared < 1e-6f) direction = new Vec2(0f, 1f);
                direction.Normalize();
            }

            var n = _riders.Count;
            if (!s.Following || !ReferenceEquals(s.Leader, leader) || n != s.FollowCount || now >= s.FollowNextAssign)
            {
                AssignFollowSlots(s, leaderPos, direction);
                s.FollowCount = n;
                s.FollowNextAssign = now + FollowReassignInterval;
            }

            s.Following = true;
            s.Leader = leader;
            s.FollowDirection = direction;

            var lead = moving ? velocity * _t.FollowLead : Vec2.Zero;
            var facing = direction.RotationInRadians;
            var leaderV2 = CavalryAgents.ToV2(leaderPos);
            var directionV2 = CavalryAgents.ToV2(direction);
            var leadV2 = CavalryAgents.ToV2(lead);
            for (var k = 0; k < n; k++)
            {
                var a = _riders[k];
                ref var r = ref _records[a.Index];
                r.Phase = RiderPhase.Free;
                r.Assigned = null;
                r.Following = true;
                if (r.SlotStamp != s.SlotStamp)
                {
                    r.File = s.Files / 2;
                    r.Rank = s.Ranks;
                    r.SlotStamp = s.SlotStamp;
                }

                var slotV2 = CavalryGeometry.FollowSlot(leaderV2, directionV2, leadV2, r.File, r.Rank, s.Files, _t.FollowFileSpacing,
                    _t.FollowRankSpacing, _t.FollowBack);
                var slot = CavalryAgents.ClampInside(mission, CavalryAgents.ToVec2(slotV2), leaderPos, _t.BoundaryMargin);
                var distance = a.Position.AsVec2.Distance(slot);

                var steer = default(Steer);
                steer.Script = true;
                steer.Pos = slot;
                steer.Flags = FollowMe.Spur(distance, _t.FollowSlowRadius) ? Agent.AIScriptedFrameFlags.NeverSlowDown : Agent.AIScriptedFrameFlags.None;
                // Halted behind a stopped leader: face his way.
                steer.Face = !moving;
                steer.Facing = facing;
                steer.FullSpeed = FollowMe.FullSpeed(moving, distance, _t.FollowSlowRadius);
                Apply(a, ref r, in steer, now);
            }
        }

        private void AssignFollowSlots(FormationSession s, Vec2 leaderPos, Vec2 direction)
        {
            var n = _riders.Count;
            EnsureRiderBuffers(n);
            var origin = CavalryAgents.ToV2(leaderPos);
            var axis = CavalryAgents.ToV2(direction);
            for (var k = 0; k < n; k++)
            {
                var p = CavalryAgents.Pos(_riders[k]);
                _lateral[k] = CavalryGeometry.Lateral(p, origin, axis);
                // Nearest behind the leader take the first rank.
                _depth[k] = -CavalryGeometry.Along(p, origin, axis);
            }

            s.Files = CavalryGeometry.Files(n, _t.FollowMaxFiles);
            s.Ranks = Math.Max(1, (n + s.Files - 1) / s.Files);
            s.SlotStamp++;
            SlotAssignment.Assign(_lateral, _depth, n, s.Files, _fileOut, _rankOut, _keys, _order);
            for (var k = 0; k < n; k++)
            {
                ref var r = ref _records[_riders[k].Index];
                r.File = _fileOut[k];
                r.Rank = _rankOut[k];
                r.SlotStamp = s.SlotStamp;
            }
        }

        // ---------------------------------------------------------------- charge fear

        private void TryPanic(Agent victim, Agent affector, Vec2 blowDirection, bool knockedDown)
        {
            if (!MissionAgents.IsLocalAi(victim)) return;
            if (!ChargeFear.CanPanic(victim.IsHuman, victim.HasMount, victim.IsHero, victim.IsPlayerControlled || victim == Agent.Main)) return;
            if (victim.IsRunningAway || victim.Character == null) return;
            for (var i = 0; i < _fear.Count; i++)
            {
                if (ReferenceEquals(_fear[i].Agent, victim)) return;
            }

            var mission = Mission;
            if (mission == null) return;
            var pos = victim.Position.AsVec2;
            var horse = affector == null ? null : affector.IsMount ? affector : affector.MountAgent;
            var from = horse != null ? horse.Position.AsVec2 : pos - blowDirection;

            var toHorse = from - pos;
            var looking = victim.LookDirection.AsVec2;
            var dot = 0f;
            if (toHorse.LengthSquared > 1e-6f && looking.LengthSquared > 1e-6f)
            {
                toHorse.Normalize();
                looking.Normalize();
                dot = looking.DotProduct(toHorse);
            }

            var chance = ChargeFear.Chance(victim.Character.GetBattleTier(), ChargeFear.SideOf(dot), IsBraced(victim.Formation), knockedDown,
                in _t.FearChances);
            if (chance <= 0f || MBRandom.RandomFloat >= chance) return;

            var start = mission.CurrentTime + (knockedDown ? Math.Max(0f, _t.FearKnockdownDelay) : 0f);
            var duration = ChargeFear.Duration(MBRandom.RandomFloat, _t.FearMin, _t.FearMax);
            _fear.Add(new FearEntry { Agent = victim, From = from, Start = start, Until = start + duration });
            PanickedMen = _fear.Count;
        }

        /// <summary>Shield wall, square or circle: the arrangements made to receive a charge.</summary>
        private static bool IsBraced(Formation f)
        {
            if (f == null) return false;
            var arrangement = f.ArrangementOrder.OrderEnum;
            return arrangement == ArrangementOrder.ArrangementOrderEnum.ShieldWall || arrangement == ArrangementOrder.ArrangementOrderEnum.Square ||
                   arrangement == ArrangementOrder.ArrangementOrderEnum.Circle;
        }

        private void TickFear(Mission mission, float now, bool on)
        {
            _fearLive = on;
            if (_fear.Count == 0) return;
            if (!on)
            {
                ReleaseFear(true);
                return;
            }

            for (var i = _fear.Count - 1; i >= 0; i--)
            {
                var e = _fear[i];
                var a = e.Agent;
                var keep = a != null && a.IsActive() && !a.HasMount && !a.IsRunningAway && a.Controller == AgentControllerType.AI && now < e.Until;
                if (!keep)
                {
                    // Over (back to his ranks), or the game took him over (rout, death): drop our scripted run.
                    if (e.Running && a != null && a.IsActive()) a.DisableScriptedMovement();
                    _fear.RemoveAt(i);
                    continue;
                }

                if (e.Running || now < e.Start) continue;

                var pos = a.Position.AsVec2;
                var away = pos - e.From;
                if (away.LengthSquared < 1e-4f)
                {
                    var look = a.LookDirection.AsVec2;
                    away = new Vec2(-look.x, -look.y);
                }

                if (away.LengthSquared < 1e-6f) away = new Vec2(0f, 1f);
                away.Normalize();
                var destination = CavalryAgents.ClampInside(mission, pos + away * _t.FearDistance, pos, _t.BoundaryMargin);
                var wp = a.GetWorldPosition();
                wp.SetVec2(destination);
                a.SetScriptedPosition(ref wp, false, Agent.AIScriptedFrameFlags.NoAttack);
                e.Running = true;
                _fear[i] = e;
            }

            PanickedMen = _fear.Count;
        }

        // ---------------------------------------------------------------- rider records

        private FormationSession GetSession(Formation f)
        {
            for (var i = 0; i < _sessions.Count; i++)
            {
                if (ReferenceEquals(_sessions[i].Formation, f)) return _sessions[i];
            }

            var s = new FormationSession(f);
            _sessions.Add(s);
            return s;
        }

        private void CollectRider(Agent agent)
        {
            if (agent != null && agent.IsHuman && agent.HasMount && !agent.IsRunningAway && MissionAgents.IsLocalAi(agent)) _riders.Add(agent);
        }

        private void CollectEnemy(Agent agent)
        {
            if (agent != null && agent.IsHuman && agent.IsActive()) _enemies.Add(agent);
        }

        private ref RiderRecord Bind(Agent a, FormationSession s)
        {
            var i = a.Index;
            if (i >= _records.Length) Array.Resize(ref _records, Math.Max(i + 1, _records.Length * 2));
            if (i >= _recordCount) _recordCount = i + 1;
            ref var r = ref _records[i];
            if (!ReferenceEquals(r.Agent, a))
            {
                if (r.Agent != null) Release(ref r, r.Agent.IsActive());
                r = default(RiderRecord);
                r.Agent = a;
                r.LastFlags = -1;
            }

            if (!ReferenceEquals(r.Session, s))
            {
                // Moved to another formation: start afresh there.
                Release(ref r, true);
                r.Session = s;
                r.SlotStamp = 0;
            }

            r.SeenTick = _tick;
            return ref r;
        }

        /// <summary>Applies what a rider should do, issuing only the changes.</summary>
        private void Apply(Agent a, ref RiderRecord r, in Steer d, float now)
        {
            if (d.Lock != null)
            {
                if (!r.TargetLocked || !ReferenceEquals(r.Target, d.Lock))
                {
                    a.SetAutomaticTargetSelection(false);
                    a.SetTargetAgent(d.Lock);
                    r.TargetLocked = true;
                    r.Target = d.Lock;
                }
            }
            else if (r.TargetLocked)
            {
                a.SetAutomaticTargetSelection(true);
                r.TargetLocked = false;
                r.Target = null;
            }

            if (d.Script)
            {
                var key = (int)d.Flags | (d.Face ? FaceKey : 0);
                if (!r.Scripted || r.LastFlags != key || r.LastPos.DistanceSquared(d.Pos) > ReissueDistanceSq || now >= r.ReissueAt)
                {
                    var wp = a.GetWorldPosition();
                    wp.SetVec2(d.Pos);
                    if (d.Face) a.SetScriptedPositionAndDirection(ref wp, d.Facing, false, d.Flags);
                    else a.SetScriptedPosition(ref wp, false, d.Flags);
                    r.Scripted = true;
                    r.LastPos = d.Pos;
                    r.LastFlags = key;
                    r.ReissueAt = now + ReissueInterval;
                }
            }
            else if (r.Scripted)
            {
                a.DisableScriptedMovement();
                r.Scripted = false;
                r.LastFlags = -1;
            }

            CavalrySpeedFlags.Set(a, d.FullSpeed);
            r.FullSpeed = d.FullSpeed;
            if (r.Scripted || r.TargetLocked || r.FullSpeed) _steered++;
        }

        private static void Release(ref RiderRecord r, bool touchAgent)
        {
            var a = r.Agent;
            if (touchAgent && a != null)
            {
                if (r.Scripted) a.DisableScriptedMovement();
                if (r.TargetLocked) a.SetAutomaticTargetSelection(true);
            }

            if (a != null && r.FullSpeed) CavalrySpeedFlags.Set(a, false);
            r.Scripted = false;
            r.TargetLocked = false;
            r.Target = null;
            r.Assigned = null;
            r.FullSpeed = false;
            r.Following = false;
            r.Phase = RiderPhase.Free;
            r.PushUntil = 0f;
            r.LastFlags = -1;
        }

        /// <summary>Riders not seen in any formation this tick (dismounted, fled, transferred, now a puppet): hand back.</summary>
        private void SweepUnseen()
        {
            for (var i = 0; i < _recordCount; i++)
            {
                ref var r = ref _records[i];
                if (r.Agent == null || r.SeenTick == _tick) continue;
                Release(ref r, r.Agent.IsActive());
                r = default(RiderRecord);
            }
        }

        private void ReleaseRiders(bool touchAgents)
        {
            for (var i = 0; i < _recordCount; i++)
            {
                ref var r = ref _records[i];
                if (r.Agent == null) continue;
                Release(ref r, touchAgents && r.Agent.IsActive());
                r = default(RiderRecord);
            }

            _recordCount = 0;
            for (var i = 0; i < _sessions.Count; i++) _sessions[i].Stop();
            _steering = false;
            SteeredRiders = 0;
        }

        private void ReleaseFear(bool touchAgents)
        {
            for (var i = 0; i < _fear.Count; i++)
            {
                var e = _fear[i];
                if (touchAgents && e.Running && e.Agent != null && e.Agent.IsActive()) e.Agent.DisableScriptedMovement();
            }

            _fear.Clear();
            PanickedMen = 0;
        }

        private void ReleaseAll(bool touchAgents)
        {
            ReleaseRiders(touchAgents);
            ReleaseFear(touchAgents);
            _fearLive = false;
        }

        private void EnsureRiderBuffers(int n)
        {
            if (_riderPos.Length >= n) return;
            var size = Math.Max(n, _riderPos.Length * 2);
            _riderPos = new V2[size];
            _batch = new int[size];
            _result = new int[size];
            _keys = new float[size];
            _order = new int[size];
            _lateral = new float[size];
            _depth = new float[size];
            _fileOut = new int[size];
            _rankOut = new int[size];
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
