using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// What AI defenders of a siege assault do about gates and ladders, four times a second instead of when their formation
    /// happens to get round to it.
    /// <list type="bullet">
    /// <item>Gates: a few men stand at the innermost gate from the start. Enemies who come near it from inside are fought by
    ///   them and by more men called in. A gate opened by an enemy is shut again by the nearest men as soon as its wings have
    ///   stopped moving; one the defenders opened themselves (to sally out) stays open.</item>
    /// <item>Ladders: while a ladder is still going up, the nearest man takes the fork and stands ready, so it is pushed off
    ///   when it touches the wall and nobody is far up it yet. The game sends a man only after that, for the fork first.</item>
    /// </list>
    /// Only soldiers this machine steers, in formations the AI commands; players and their orders are left alone. The game's
    /// own objects are used the way its soldiers use them, so Coop passes everything on.
    /// </summary>
    internal sealed class SiegeWatchMissionLogic : MissionLogic
    {
        private const float Interval = 0.25f;

        /// <summary>Enemies inside the walls this near to a gate's handle raise the alarm (metres).</summary>
        private const double AlarmDistance = 35;

        /// <summary>Guards go for an enemy this near to their post.</summary>
        private const double FightDistance = 14;

        /// <summary>Men are fetched from no further than this.</summary>
        private const double FetchDistance = 70;

        /// <summary>Men sent at once to shut a gate.</summary>
        private const int Closers = 3;

        /// <summary>A man who hasn't got the fork by then gives up; somebody else tries.</summary>
        private const float FetchSeconds = 15f;

        /// <summary>So long a man waits with the fork at a ladder that was pushed off or let down.</summary>
        private const float ReadySeconds = 45f;

        private const int InsideCastle = 1; // the last digit of the navigation faces inside the walls

        internal static int GatesShut { get; private set; }

        internal static int ForksTaken { get; private set; }

        internal static int PushesBegun { get; private set; }

        private sealed class Gate
        {
            public CastleGate Object;
            public readonly List<StandingPoint> Open = new List<StandingPoint>();
            public readonly List<StandingPoint> Close = new List<StandingPoint>();
            public readonly List<Agent> Guards = new List<Agent>();
            public readonly List<Agent> Closing = new List<Agent>();
            public readonly List<Formation> SignedUp = new List<Formation>();
            public bool WasOpen;
            public bool OpenedByDefenders;
            public bool Posted;
            public float ClosingSince;
        }

        private sealed class Ladder
        {
            public SiegeLadder Object;
            public StandingPointWithWeaponRequirement Push;
            public StandingPointWithWeaponRequirement PickUp;
            public ItemObject Fork;
            public SynchedMissionObject Body;
            public Agent Carrier;
            public bool Sped;
            public bool Counted;
            public float Since;
            public float NotBefore;
            public bool Armed;
            public float LastUsed;
        }

        private int _up, _upShut, _upUnmanned; // looks at ladders that stand
        private int _shutBefore, _forksBefore, _pushesBefore;
        private readonly List<Gate> _gates = new List<Gate>();
        private readonly List<Ladder> _ladders = new List<Ladder>();
        private readonly List<Agent> _free = new List<Agent>();
        private readonly List<Agent> _inside = new List<Agent>();
        private bool _found;
        private bool _off;
        private float _next;
        private int _defenders;

        public override void OnMissionTick(float dt)
        {
            if (_off) return;
            try
            {
                if (!Ready()) return;
                if (!_found) Find();
                WhoOpened();
                if (Mission.CurrentTime < _next) return;
                _next = Mission.CurrentTime + Interval;
                var gates = Settings.On(K.SiegeGateGuards);
                var ladders = Settings.On(K.SiegeLadderWatch);
                if (!gates && !ladders) return;
                Look();
                if (_defenders == 0) return;
                if (gates)
                {
                    foreach (var gate in _gates) Watch(gate);
                }

                if (ladders)
                {
                    foreach (var ladder in _ladders) Watch(ladder);
                }
            }
            catch (Exception ex)
            {
                _off = true;
                Log.Error(SiegeWatchFeature.FeatureId, ex, "watching gates and ladders; the game's own reactions stay");
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (affectedAgent == null) return;
            foreach (var gate in _gates)
            {
                gate.Guards.Remove(affectedAgent);
                gate.Closing.Remove(affectedAgent);
            }

            foreach (var ladder in _ladders)
                if (ladder.Carrier == affectedAgent) ladder.Carrier = null;
        }

        protected override void OnEndMission()
        {
            if (_found) Log.Info("[siege.watch] this assault: gates shut again " + (GatesShut - _shutBefore) + ", ladder forks taken early " + (ForksTaken - _forksBefore) + ", ladders pushed " + (PushesBegun - _pushesBefore) +
                                  "; of the time ladders stood, no push possible (men far up) " + Share(_upShut) + ", no man with a fork " + Share(_upUnmanned) + ".");
        }

        private string Share(int part) => (_up == 0 ? 0 : 100 * part / _up) + "%";

        private bool Ready()
            => Mission.IsSiegeBattle && !Mission.IsSallyOutBattle && Mission.IsDeploymentFinished && Mission.Mode == MissionMode.Battle && !Mission.IsMissionEnding &&
               !Mission.MissionEnded && SiegeDefenceMissionLogic.IsAssault(Mission);

        private void Find()
        {
            _found = true;
            _shutBefore = GatesShut;
            _forksBefore = ForksTaken;
            _pushesBefore = PushesBegun;
            Gate inner = null;
            foreach (var each in Mission.ActiveMissionObjects)
            {
                if (each is CastleGate castleGate && castleGate.OwningTeam == CastleGate.DoorOwnership.Defenders)
                {
                    var gate = new Gate { Object = castleGate, WasOpen = castleGate.IsGateOpen, OpenedByDefenders = castleGate.IsGateOpen };
                    foreach (var point in castleGate.StandingPoints)
                        (point.GameEntity.HasTag("open") ? gate.Open : gate.Close).Add(point);
                    if (gate.Close.Count == 0) continue;
                    _gates.Add(gate);
                    if (inner == null || castleGate.GameEntity.HasTag(CastleGate.InnerGateTag)) inner = gate;
                }
                else if (each is SiegeLadder siegeLadder)
                {
                    var ladder = new Ladder
                    {
                        Object = siegeLadder,
                        Push = Field<StandingPointWithWeaponRequirement>(siegeLadder, "_pushingWithForkStandingPoint"),
                        PickUp = Field<StandingPointWithWeaponRequirement>(siegeLadder, "_forkPickUpStandingPoint"),
                        Fork = Field<ItemObject>(siegeLadder, "_forkItem"),
                        Body = Field<SynchedMissionObject>(siegeLadder, "_ladderObject")
                    };
                    if (ladder.Push == null || ladder.PickUp == null || ladder.Fork == null) continue;
                    if (Settings.On(K.SiegeLadderWatch))
                    {
                        var delay = AccessTools.Field(typeof(SiegeLadder), "_forkReappearingDelay");
                        if (delay != null) delay.SetValue(siegeLadder, Math.Min((float)delay.GetValue(siegeLadder), (float)Settings.Double(K.SiegeLadderForkSeconds)));
                        var higher = (float)Settings.Double(K.SiegeLadderPushHeight);
                        siegeLadder.LadderPushTresholdForOneAgent *= higher;
                        siegeLadder.LadderPushTreshold *= higher;
                    }

                    _ladders.Add(ladder);
                }
            }

            if (inner != null) inner.Posted = true;
            Log.Info("[siege.watch] " + _gates.Count + " gate(s), " + _ladders.Count + " ladder(s) to watch.");
        }

        private static T Field<T>(object of, string name) where T : class => AccessTools.Field(of.GetType(), name)?.GetValue(of) as T;

        /// <summary>Every frame, as a soldier holds the handle only for a moment: who opened a gate that was shut.</summary>
        private void WhoOpened()
        {
            foreach (var gate in _gates)
            {
                var open = gate.Object.IsGateOpen;
                if (!open)
                {
                    gate.WasOpen = false;
                    gate.OpenedByDefenders = false;
                }

                foreach (var point in gate.Open)
                {
                    var user = point.UserAgent;
                    if (user?.Team != null) gate.OpenedByDefenders = user.Team.Side == BattleSideEnum.Defender;
                }

                if (open && !gate.WasOpen)
                {
                    gate.WasOpen = true;
                    if (!gate.OpenedByDefenders) Log.Info("[siege.watch] a gate has been opened by the attackers at " + Mission.CurrentTime.ToString("0") + " s.");
                }
            }
        }

        /// <summary>Defenders this machine steers who have nothing special to do, and enemies inside the walls.</summary>
        private void Look()
        {
            _free.Clear();
            _inside.Clear();
            _defenders = 0;
            var agents = Mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null || !agent.IsHuman || !agent.IsActive() || agent.Team == null) continue;
                if (agent.Team.Side == BattleSideEnum.Attacker)
                {
                    if (agent.GetCurrentNavigationFaceId() % 10 == InsideCastle) _inside.Add(agent);
                    continue;
                }

                if (agent.Team.Side != BattleSideEnum.Defender || !MissionAgents.IsLocalAi(agent)) continue;
                _defenders++;
                if (Commanded(agent) && agent.CanBeAssignedForScriptedMovement()) _free.Add(agent);
            }
        }

        /// <summary>In a formation a player commands, soldiers do what the player says.</summary>
        private static bool Commanded(Agent agent) => agent.Formation == null || agent.Formation.IsAIControlled;

        // ---- gates ----

        private void Watch(Gate gate)
        {
            var door = gate.Object;
            var gone = door.IsDestroyed || door.IsDisabled;
            var handle = gate.Close[0].GameEntity.GlobalPosition;
            Agent intruder = null;
            var nearest = AlarmDistance;
            var intruders = 0;
            if (!gone)
            {
                foreach (var enemy in _inside)
                {
                    var way = Way(enemy, handle);
                    if (way < AlarmDistance) intruders++;
                    if (way >= nearest) continue;
                    nearest = way;
                    intruder = enemy;
                }
            }

            var open = !gone && door.IsGateOpen && !gate.OpenedByDefenders;
            var alarm = open || intruder != null;
            var wanted = gone || gate.OpenedByDefenders || !gate.Posted && !alarm ? 0 : SiegeWatchRules.Guards(Settings.Int(K.SiegeGateGuardsCount), _defenders, alarm, intruders);
            gate.Guards.RemoveAll(guard => !Holds(guard, door));
            while (gate.Guards.Count > wanted)
            {
                var last = gate.Guards[gate.Guards.Count - 1];
                gate.Guards.RemoveAt(gate.Guards.Count - 1);
                Release(last);
            }

            while (gate.Guards.Count < wanted)
            {
                var next = TakeNearest(handle, alarm ? FetchDistance : double.MaxValue, true);
                if (next == null) break;
                gate.Guards.Add(next);
            }

            if (open) Shut(gate);
            else if (gate.Closing.Count > 0) Done(gate, !gone && !door.IsGateOpen);

            for (var i = 0; i < gate.Guards.Count; i++)
            {
                var guard = gate.Guards[i];
                if (gate.Closing.Contains(guard)) continue;
                if (intruder != null && nearest <= FightDistance) Send(guard, intruder.Position, Agent.AIScriptedFrameFlags.NeverSlowDown);
                else Send(guard, Post(gate, handle, i), Agent.AIScriptedFrameFlags.None);
            }
        }

        private void Shut(Gate gate)
        {
            if (gate.Closing.Count == 0) gate.ClosingSince = Mission.CurrentTime;
            gate.Closing.RemoveAll(agent => !Holds(agent, gate.Object));
            var handle = gate.Close[0].GameEntity.GlobalPosition;
            while (gate.Closing.Count < Closers)
            {
                Agent next = null;
                var best = FetchDistance;
                foreach (var guard in gate.Guards)
                {
                    var way = Way(guard, handle);
                    if (way >= best || gate.Closing.Contains(guard)) continue;
                    best = way;
                    next = guard;
                }

                if (next == null) next = TakeNearest(handle, FetchDistance, false);
                if (next == null) break;
                gate.Closing.Add(next);
            }

            for (var i = 0; i < gate.Closing.Count; i++)
            {
                var agent = gate.Closing[i];
                if (agent.IsUsingGameObject) continue;
                var point = gate.Close[i % gate.Close.Count];
                var at = point.GameEntity.GlobalPosition;
                // A gate another machine runs (Coop) takes no hand of ours yet; he waits beside it.
                if (!point.IsDeactivated && !point.HasUser && !gate.Object.IsDisabledForAI && agent.CanReachAndUseObject(point, at.DistanceSquared(agent.Position)))
                {
                    var formation = agent.Formation;
                    var joins = formation != null && !gate.Object.IsUsedByFormation(formation);
                    if (Use(agent, gate.Object, point) && joins) gate.SignedUp.Add(formation);
                    continue;
                }

                Send(agent, at, Agent.AIScriptedFrameFlags.NeverSlowDown);
            }
        }

        private void Done(Gate gate, bool shut)
        {
            foreach (var agent in gate.Closing)
            {
                if (agent == null || !agent.IsActive()) continue;
                if (agent.IsUsingGameObject && gate.Close.Contains(agent.CurrentlyUsedGameObject as StandingPoint)) agent.StopUsingGameObject();
                if (!gate.Guards.Contains(agent)) Release(agent);
            }

            gate.Closing.Clear();
            // The gate's own rules for who opens and shuts it count the formations signed up to it.
            foreach (var formation in gate.SignedUp)
                if (gate.Object.IsUsedByFormation(formation)) formation.LeaveDetachment(gate.Object);
            gate.SignedUp.Clear();
            if (!shut) return;
            GatesShut++;
            Log.Info("[siege.watch] the defenders have shut the gate again after " + (Mission.CurrentTime - gate.ClosingSince).ToString("0.0") + " s.");
        }

        /// <summary>Places in rows of four on the inner side of the gate, a few steps from the handle.</summary>
        private Vec3 Post(Gate gate, Vec3 handle, int number)
        {
            var inward = (handle - gate.Object.GameEntity.GlobalPosition).AsVec2;
            if (inward.Normalize() < 0.1f) return handle;
            var side = inward.LeftVec() * ((number % 4 - 1.5f) * 1.3f);
            var at = handle.AsVec2 + inward * (1.5f + number / 4 * 1.5f) + side;
            var place = new WorldPosition(Mission.Scene, UIntPtr.Zero, new Vec3(at, handle.z), false);
            return place.GetNavMesh() == UIntPtr.Zero ? handle : place.GetGroundVec3();
        }

        // ---- ladders ----

        private void Watch(Ladder ladder)
        {
            var state = ladder.Object.State;
            var rising = state == SiegeLadder.LadderState.BeingRaised || state == SiegeLadder.LadderState.BeingRaisedStartFromGround;
            var up = state == SiegeLadder.LadderState.OnWall || state == SiegeLadder.LadderState.FallToWall;
            var pushed = state == SiegeLadder.LadderState.BeingPushedBack || state == SiegeLadder.LadderState.BeingPushedBackStartFromWall;
            if (!pushed)
            {
                ladder.Sped = false;
                ladder.Counted = false;
            }
            else
            {
                Speed(ladder);
                return;
            }

            // Between two attempts he fetches the next fork and waits with it: this ladder comes again within seconds.
            if (rising || up) ladder.LastUsed = Mission.CurrentTime;
            var between = !rising && !up && ladder.LastUsed > 0f && Mission.CurrentTime - ladder.LastUsed < ReadySeconds;
            if (ladder.Object.IsDisabled || ladder.Object.IsDisabledForAI || !rising && !up && !between)
            {
                Dismiss(ladder);
                return;
            }

            if (up)
            {
                _up++;
                if (ladder.Push.IsDeactivated) _upShut++;
                else if ((ladder.Carrier == null || !HasFork(ladder.Carrier, ladder)) && !ladder.Push.HasUser && !ladder.Push.HasAIMovingTo) _upUnmanned++;
            }

            var carrier = ladder.Carrier;
            if (carrier != null && (!carrier.IsActive() || carrier.IsRunningAway || !MissionAgents.IsLocalAi(carrier))) carrier = ladder.Carrier = null;
            if (carrier != null && carrier.InteractingWithAnyGameObject() && !ladder.Armed && !HasFork(carrier, ladder) && Mission.CurrentTime - ladder.Since > FetchSeconds)
            {
                // Stuck on the way or in taking hold of it; somebody else tries.
                carrier.StopUsingGameObject();
                Dismiss(ladder);
                ladder.NotBefore = Mission.CurrentTime + 2f;
                return;
            }

            if (carrier != null && !carrier.InteractingWithAnyGameObject())
            {
                if (!HasFork(carrier, ladder))
                {
                    if (ladder.Armed)
                    {
                        // He has pushed; the next fork lies there in a moment.
                        ladder.Armed = false;
                        ladder.Since = Mission.CurrentTime;
                    }

                    if (!up && ladder.PickUp.IsDeactivated && Mission.CurrentTime - ladder.Since < FetchSeconds)
                    {
                        Send(carrier, ladder.PickUp.GameEntity.GlobalPosition, Agent.AIScriptedFrameFlags.NeverSlowDown);
                        return;
                    }

                    Fetch(ladder, !up);
                    return;
                }

                if (!ladder.Armed)
                {
                    ladder.Armed = true;
                    ForksTaken++;
                }

                if (Free(ladder.Push))
                {
                    if (carrier.GetPrimaryWieldedItemIndex() != EquipmentIndex.ExtraWeaponSlot) carrier.TryToWieldWeaponInSlot(EquipmentIndex.ExtraWeaponSlot, Agent.WeaponWieldActionType.Instant, false);
                    Assign(carrier, ladder, ladder.Push);
                }
                else if (!ladder.Push.HasUser)
                {
                    Send(carrier, ladder.Push.GameEntity.GlobalPosition, Agent.AIScriptedFrameFlags.NeverSlowDown);
                }

                return;
            }

            if (carrier != null || Mission.CurrentTime < ladder.NotBefore || !Free(ladder.PickUp) || ladder.Push.HasUser || ladder.Push.HasAIMovingTo) return;
            var next = TakeNearest(ladder.PickUp.GameEntity.GlobalPosition, FetchDistance / 2, false, agent => agent.Formation != null);
            if (next == null) return;
            ladder.Carrier = next;
            ladder.Since = Mission.CurrentTime;
            ladder.Armed = false;
            Fetch(ladder, !up);
        }

        /// <summary>
        /// Our man goes for the fork. While the ladder is still going up the game stops everyone it sees walking to the fork's
        /// place on every frame (nobody could push yet), so he walks there on an order of ours and takes it once beside it.
        /// </summary>
        private void Fetch(Ladder ladder, bool rising)
        {
            var carrier = ladder.Carrier;
            var point = ladder.PickUp;
            if (point.IsDeactivated || point.IsDisabled || point.HasUser || Mission.CurrentTime - ladder.Since > FetchSeconds)
            {
                Dismiss(ladder);
                ladder.NotBefore = Mission.CurrentTime + 2f;
                return;
            }

            var at = point.GameEntity.GlobalPosition;
            if (carrier.CanReachAndUseObject(point, at.DistanceSquared(carrier.Position)))
            {
                if (!Use(carrier, ladder.Object, point)) Dismiss(ladder);
                return;
            }

            if (!rising && Free(point)) Assign(carrier, ladder, point);
            else Send(carrier, at, Agent.AIScriptedFrameFlags.NeverSlowDown);
        }

        private static void Dismiss(Ladder ladder)
        {
            if (ladder.Carrier != null && ladder.Carrier.IsActive() && !ladder.Carrier.InteractingWithAnyGameObject()) Release(ladder.Carrier);
            ladder.Carrier = null;
        }

        private static bool Free(StandingPoint point) => !point.IsDeactivated && !point.IsDisabled && !point.HasUser && !point.HasAIMovingTo;

        private static bool HasFork(Agent agent, Ladder ladder) => agent.Equipment[EquipmentIndex.ExtraWeaponSlot].Item == ladder.Fork;

        /// <summary>As the game assigns a man to a place at a machine.</summary>
        private static void Assign(Agent agent, Ladder ladder, StandingPoint point)
        {
            var slot = ladder.Object.StandingPoints.IndexOf(point);
            if (slot < 0) return;
            if (agent.IsDetachedFromFormation) agent.TryAttachToFormation();
            agent.DisableScriptedMovement();
            if (agent.Formation != null && !ladder.Object.IsUsedByFormation(agent.Formation)) agent.Formation.JoinDetachment(ladder.Object);
            ladder.Object.AddAgentAtSlotIndex(agent, slot);
        }

        /// <summary>
        /// A man takes hold of something beside him. He leaves his formation's ranks for it first, as the game's own men do: one
        /// who still stands in them can be given a second task by the game meanwhile, is then put back twice, and the game
        /// crashes when the formation next changes its width (DECISIONS SG13).
        /// </summary>
        private static bool Use(Agent agent, UsableMachine machine, StandingPoint point)
        {
            if (agent.InteractingWithAnyGameObject() || agent.Detachment != null && agent.Detachment != machine) return false;
            if (agent.Formation != null && agent.Detachment == null)
            {
                if (!agent.IsDetachableFromFormation) return false;
                if (!machine.IsUsedByFormation(agent.Formation)) agent.Formation.JoinDetachment(machine);
                agent.Formation.DetachUnit(agent, false);
                agent.Detachment = machine;
                agent.SetDetachmentWeight(1f);
            }

            agent.UseGameObject(point);
            return true;
        }

        /// <summary>One man pushes as fast as several would.</summary>
        private static void Speed(Ladder ladder)
        {
            var user = ladder.Push.UserAgent;
            if (user == null || !MissionAgents.IsLocalAi(user)) return;
            if (!ladder.Counted)
            {
                ladder.Counted = true;
                PushesBegun++;
            }

            if (ladder.Sped || ladder.Body == null) return;
            ladder.Sped = true;
            var speed = SiegeWatchRules.PushSpeed(Settings.Double(K.SiegeLadderPushSpeed));
            var skeleton = ladder.Body.GameEntity.Skeleton;
            if (speed <= 1f || skeleton == null) return;
            var progress = skeleton.GetAnimationParameterAtChannel(0);
            ladder.Body.SetAnimationAtChannelSynched(ladder.Object.PushBackAnimation, 0, speed);
            if (progress > 0f) ladder.Body.SetAnimationChannelParameterSynched(0, progress);
        }

        // ---- men ----

        /// <summary>Whether somebody we sent is still fit for it.</summary>
        private static bool Holds(Agent agent, UsableMachine at)
            => agent != null && MissionAgents.IsLocalAi(agent) && !agent.IsRunningAway && Commanded(agent) && (!agent.IsDetachedFromFormation || agent.Detachment == at);

        private static double Way(Agent agent, Vec3 to)
        {
            var from = agent.Position;
            return SiegeWatchRules.Way(from.x - to.x, from.y - to.y, from.z - to.z);
        }

        private Agent TakeNearest(Vec3 place, double within, bool fighters, Func<Agent, bool> fits = null)
        {
            Agent best = null;
            var least = within;
            foreach (var agent in _free)
            {
                if (agent.IsHero || fits != null && !fits(agent)) continue;
                var way = Way(agent, place);
                if (fighters && agent.IsRangedCached) way += 30; // archers belong on the walls
                if (way >= least) continue;
                least = way;
                best = agent;
            }

            if (best != null) _free.Remove(best);
            return best;
        }

        private void Send(Agent agent, Vec3 to, Agent.AIScriptedFrameFlags flags)
        {
            var place = new WorldPosition(Mission.Scene, UIntPtr.Zero, to, false);
            agent.SetScriptedPosition(ref place, false, flags);
        }

        private static void Release(Agent agent)
        {
            if (agent != null && agent.IsActive() && MissionAgents.IsLocalAi(agent)) agent.DisableScriptedMovement();
        }
    }
}
