using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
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
    /// Veteran infantry keep together (DECISIONS AT36, <see cref="VeteranCohesion"/>). Runs on every machine for its own AI
    /// soldiers; nothing is saved.
    /// </summary>
    public sealed class VeteranCohesionFeature : Feature
    {
        internal const string FeatureId = "tactics.cohesion";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TacticsCohesion;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new VeteranCohesionLogic());

        public override string Describe()
            => (CohesionSpeedPatch.Installed ? "" : "speed hook NOT installed; ") + "tier " + Settings.Int(K.TacticsCohesionMinTier) +
               "+, " + Settings.Int(K.TacticsCohesionAllies) + " allies within " +
               Settings.Double(K.TacticsCohesionRadius).ToString("0.#", CultureInfo.InvariantCulture) + " m, speed x" +
               Settings.Double(K.TacticsCohesionSlowSpeed).ToString("0.##", CultureInfo.InvariantCulture) + "; " +
               (VeteranCohesionLogic.LastSummary ?? "no battle yet");
    }

    /// <summary>
    /// Every half second in a field battle (and in sieges only with tactics.cohesion.sieges, DECISIONS AT37), after
    /// deployment, each veteran AI foot soldier this machine runs in an
    /// infantry formation is checked against its formation's soldiers around it: with too few of them near and ahead of
    /// the others in the direction it runs, not fighting, it is held to a share of its speed (<see cref="CohesionSpeedPatch"/>
    /// keeps the limit when the game's formation movement sets its own); otherwise it runs freely. The logic counts how
    /// often veterans were alone, isolated (<see cref="VeteranCohesion.IsIsolated"/>) and leading alone, and how fast
    /// veterans still leading alone a look later moved, and logs a line per battle; <see cref="MeasureOnly"/> (set by the
    /// autotest for every other battle) counts without steering, as the comparison.
    /// </summary>
    internal sealed class VeteranCohesionLogic : MissionLogic
    {
        internal static VeteranCohesionLogic Current;
        internal static bool MeasureOnly;
        internal static string LastSummary;
        internal static int LastMovingLooks;
        internal static double LastAloneShare = -1;
        internal static bool LastMeasureOnly;

        private readonly MBList<Agent> _nearby = new MBList<Agent>();
        // Each check reads every soldier's position once, by formation; a veteran's look around is then a pass over its own
        // formation's positions (DECISIONS PF2) instead of a 20 m proximity search and a position read per ally.
        private readonly Dictionary<Formation, FormationPositions> _formations = new Dictionary<Formation, FormationPositions>();
        private int _stamp;
        private readonly HashSet<int> _veteransSeen = new HashSet<int>();
        private readonly Stopwatch _clock = new Stopwatch();
        private float[] _caps = new float[256];
        private int[] _tiers = new int[256];
        private bool[] _wasLeading = new bool[256];
        private bool _battle;
        private bool _failed;
        private bool _measureOnly;
        private float _nextCheck;

        private int _checks;
        private int _movingLooks;
        private int _aloneLooks;
        private int _isolatedLooks;
        private int _leadingLooks;
        private int _stillLeadingLooks;
        private double _stillLeadingSpeedShare;
        private int _slowed;
        private int _released;

        public override void AfterStart()
        {
            try
            {
                var mission = Mission;
                // Siege assaults and sally-outs move as the game has them unless the user asks (a battle against the
                // besiegers' camp is a field battle).
                _battle = mission != null && (mission.IsFieldBattle ||
                                              ((mission.IsSiegeBattle || mission.IsSallyOutBattle) && Settings.On(K.TacticsCohesionSieges)));
                if (_battle) Current = this;
            }
            catch (Exception ex)
            {
                _battle = false;
                Log.Error(VeteranCohesionFeature.FeatureId, ex, "AfterStart");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (!_battle || _failed) return;
            var mission = Mission;
            if (mission == null || !mission.IsDeploymentFinished || mission.MissionEnded) return;
            var now = mission.CurrentTime;
            if (now < _nextCheck) return;
            _nextCheck = now + (float)VeteranCohesion.CheckSeconds;
            try
            {
                _clock.Start();
                Check(mission);
            }
            catch (Exception ex)
            {
                // Fail safe: every soldier runs freely for the rest of this battle.
                _failed = true;
                ReleaseAll();
                Log.Error(VeteranCohesionFeature.FeatureId, ex, "tick");
            }
            finally
            {
                _clock.Stop();
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            var index = affectedAgent?.Index ?? -1;
            if (index < 0 || index >= _caps.Length) return;
            _caps[index] = 0f;
            _tiers[index] = 0;
            _wasLeading[index] = false;
        }

        public override void OnRemoveBehavior()
        {
            try
            {
                if (_battle && _checks > 0) Summarise();
                ReleaseAll();
            }
            catch (Exception ex)
            {
                Log.Error(VeteranCohesionFeature.FeatureId, ex, "remove");
            }
            finally
            {
                if (Current == this) Current = null;
                _formations.Clear();
            }

            base.OnRemoveBehavior();
        }

        /// <summary>For <see cref="CohesionSpeedPatch"/> (any thread; reads only): the share a soldier is held to, 0 for none.</summary>
        internal float CapFor(Agent agent)
        {
            var caps = _caps;
            var index = agent.Index;
            return index >= 0 && index < caps.Length ? caps[index] : 0f;
        }

        private void Check(Mission mission)
        {
            _checks++;
            _measureOnly = MeasureOnly;
            var minTier = Settings.Int(K.TacticsCohesionMinTier);
            var radius = (float)Math.Max(0.5, Settings.Double(K.TacticsCohesionRadius));
            var alliesNeeded = Math.Max(1, Settings.Int(K.TacticsCohesionAllies));
            var share = (float)VeteranCohesion.ClampSpeed(Settings.Double(K.TacticsCohesionSlowSpeed));
            GatherFormations(mission, alliesNeeded);
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null || !agent.IsHuman || agent.IsMainAgent || agent.HasMount || !MissionAgents.IsLocalAi(agent))
                {
                    if (agent != null) Forget(agent);
                    continue;
                }

                var formation = agent.Formation;
                var team = agent.Team;
                if (formation == null || team == null || TierOf(agent) < minTier || !formation.QuerySystem.IsInfantryFormation ||
                    !VeteranCohesion.FormationLargeEnough(formation.CountOfUnits, alliesNeeded))
                {
                    Forget(agent);
                    continue;
                }

                _veteransSeen.Add(agent.Index);
                var velocity = agent.Velocity.AsVec2;
                var around = LookAround(agent, formation, radius, out var position);
                var offset = position - formation.CachedAveragePosition;
                var groupOffset = around.Group > 0
                    ? new Vec2(position.x - around.SumX / around.Group, position.y - around.SumY / around.Group)
                    : Vec2.Zero;
                var fighting = AnyEnemyWithin(mission, position, (float)VeteranCohesion.FightingRange, team);
                var moving = velocity.LengthSquared >= VeteranCohesion.MovingSpeed * VeteranCohesion.MovingSpeed;
                var leading = VeteranCohesion.ShouldSlow(around.Near, alliesNeeded, around.Group > 0, groupOffset.x, groupOffset.y,
                    offset.x, offset.y, velocity.x, velocity.y, radius, fighting);
                if (moving)
                {
                    _movingLooks++;
                    if (around.Near < alliesNeeded) _aloneLooks++;
                    if (VeteranCohesion.IsIsolated(around.WithinIsolated, alliesNeeded)) _isolatedLooks++;
                    if (leading) _leadingLooks++;
                }

                // How fast a veteran still leading alone half a second later moves, as a share of its full speed: held when
                // steering, free when only counting.
                var index = agent.Index;
                if (index >= _wasLeading.Length) Grow(index);
                if (leading && _wasLeading[index])
                {
                    var full = agent.GetMaximumForwardUnlimitedSpeed();
                    if (full > 0.1f)
                    {
                        _stillLeadingLooks++;
                        _stillLeadingSpeedShare += Math.Min(1.5, velocity.Length / full);
                    }
                }

                _wasLeading[index] = leading;
                if (leading && !_measureOnly) Hold(agent, share);
                else Release(agent);
            }
        }

        private int TierOf(Agent agent)
        {
            var index = agent.Index;
            if (index >= _tiers.Length) Grow(index);
            var tier = _tiers[index];
            if (tier == 0)
            {
                // Stored plus one, so 0 means "not looked up yet" (the game's battle tiers run 0-7; heroes are 7).
                tier = (agent.Character?.GetBattleTier() ?? 0) + 1;
                _tiers[index] = tier;
            }

            return tier - 1;
        }

        /// <summary>The positions of a formation's soldiers, read once per check.</summary>
        private sealed class FormationPositions
        {
            public float[] X = new float[64];
            public float[] Y = new float[64];
            public Agent[] Agents = new Agent[64];
            public int Count;
            public int Stamp;
            public bool Wanted;

            public void Add(Agent agent, Vec2 position)
            {
                if (Count == X.Length)
                {
                    Array.Resize(ref X, Count * 2);
                    Array.Resize(ref Y, Count * 2);
                    Array.Resize(ref Agents, Count * 2);
                }

                X[Count] = position.x;
                Y[Count] = position.y;
                Agents[Count] = agent;
                Count++;
            }

            public int IndexOf(Agent agent)
            {
                for (var i = 0; i < Count; i++)
                {
                    if (ReferenceEquals(Agents[i], agent)) return i;
                }

                return -1;
            }
        }

        /// <summary>Reads the position of every soldier in an infantry formation a veteran could be checked in.</summary>
        private void GatherFormations(Mission mission, int alliesNeeded)
        {
            _stamp++;
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null || !agent.IsHuman || !agent.IsActive()) continue;
                var formation = agent.Formation;
                if (formation == null) continue;
                if (!_formations.TryGetValue(formation, out var positions))
                {
                    positions = new FormationPositions();
                    _formations[formation] = positions;
                }

                if (positions.Stamp != _stamp)
                {
                    positions.Stamp = _stamp;
                    positions.Count = 0;
                    positions.Wanted = formation.QuerySystem.IsInfantryFormation &&
                                       VeteranCohesion.FormationLargeEnough(formation.CountOfUnits, alliesNeeded);
                }

                if (positions.Wanted) positions.Add(agent, agent.Position.AsVec2);
            }
        }

        /// <summary>
        /// One look at the soldiers of the veteran's own formation within <see cref="VeteranCohesion.GroupRadii"/> radii: how
        /// many are within the radius and within <see cref="VeteranCohesion.IsolatedRadii"/> radii, and where their centre is.
        /// </summary>
        private VeteranCohesion.Around LookAround(Agent agent, Formation formation, float radius, out Vec2 position)
        {
            if (!_formations.TryGetValue(formation, out var positions) || positions.Stamp != _stamp || !positions.Wanted)
            {
                position = agent.Position.AsVec2;
                return default(VeteranCohesion.Around);
            }

            var self = positions.IndexOf(agent);
            position = self >= 0 ? new Vec2(positions.X[self], positions.Y[self]) : agent.Position.AsVec2;
            return VeteranCohesion.CountAround(positions.X, positions.Y, positions.Count, self, position.x, position.y, radius);
        }

        private bool AnyEnemyWithin(Mission mission, Vec2 position, float range, Team team)
        {
            mission.GetNearbyEnemyAgents(position, range, team, _nearby);
            for (var i = 0; i < _nearby.Count; i++)
            {
                var enemy = _nearby[i];
                if (enemy != null && enemy.IsHuman && enemy.IsActive()) return true;
            }

            return false;
        }

        private void Hold(Agent agent, float share)
        {
            var index = agent.Index;
            if (index >= _caps.Length) Grow(index);
            if (_caps[index] == share) return;
            if (_caps[index] <= 0f) _slowed++;
            _caps[index] = share;
            agent.SetMaximumSpeedLimit(share, true);
        }

        private void Release(Agent agent)
        {
            var index = agent.Index;
            if (index < 0 || index >= _caps.Length || _caps[index] <= 0f) return;
            _caps[index] = 0f;
            _released++;
            // No limit until the game's formation movement next sets its own (a walking formation's pace, say).
            if (agent.IsActive()) agent.SetMaximumSpeedLimit(-1f, false);
        }

        /// <summary>Not a veteran this logic looks after (now): free, and not counted as running ahead.</summary>
        private void Forget(Agent agent)
        {
            Release(agent);
            var index = agent.Index;
            if (index >= 0 && index < _wasLeading.Length) _wasLeading[index] = false;
        }

        private void ReleaseAll()
        {
            var agents = Mission?.Agents;
            if (agents == null) return;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent != null) Release(agent);
            }
        }

        private void Grow(int index)
        {
            var size = Math.Max(index + 1, _caps.Length * 2);
            var caps = _caps;
            Array.Resize(ref caps, size);
            _caps = caps;
            Array.Resize(ref _tiers, size);
            Array.Resize(ref _wasLeading, size);
        }

        private void Summarise()
        {
            var radius = Math.Max(0.5, Settings.Double(K.TacticsCohesionRadius));
            var allies = Math.Max(1, Settings.Int(K.TacticsCohesionAllies));
            var share = _movingLooks == 0 ? -1 : (double)_aloneLooks / _movingLooks;
            var text = "veteran cohesion (" + (_measureOnly ? "measuring only" : "steering") + "): " + _veteransSeen.Count +
                       " veteran foot soldier(s) in infantry formations; of " + _movingLooks + " look(s) while moving: alone (fewer than " +
                       allies + " of their formation within " + Metres(radius) + ") " + Percent(_aloneLooks, _movingLooks) +
                       ", isolated (within " + Metres(radius * VeteranCohesion.IsolatedRadii) + ") " + Percent(_isolatedLooks, _movingLooks) +
                       ", leading alone " + Percent(_leadingLooks, _movingLooks) + "; still leading alone half a second later at " +
                       (_stillLeadingLooks == 0 ? "-" : (100 * _stillLeadingSpeedShare / _stillLeadingLooks).ToString("0", CultureInfo.InvariantCulture) + "%") +
                       " of full speed (" + _stillLeadingLooks + " look(s)); slowed " + _slowed + " time(s), released " + _released + "; " +
                       _checks + " check(s), " +
                       (_clock.Elapsed.TotalMilliseconds / Math.Max(1, _checks)).ToString("0.00", CultureInfo.InvariantCulture) + " ms each" +
                       (CohesionSpeedPatch.Installed ? "" : "; speed hook NOT installed");
            LastSummary = text;
            LastMovingLooks = _movingLooks;
            LastAloneShare = share;
            LastMeasureOnly = _measureOnly;
            Log.Info("V" + text.Substring(1) + "."); // "Veteran cohesion (steering): ..."
        }

        private static string Metres(double metres) => metres.ToString("0.#", CultureInfo.InvariantCulture) + " m";

        private static string Percent(int part, int whole)
            => whole <= 0 ? "-" : (100.0 * part / whole).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>
    /// The game's formation movement (HumanAIComponent.ParallelUpdateFormationMovement, run on worker threads) sets every
    /// soldier's speed limit each time it runs: a charging formation's soldiers get none. This replaces that one call with
    /// <see cref="AdjustSpeedLimit"/>, which keeps a slowed veteran's limit and otherwise passes the game's values through.
    /// The game's method is patched rather than HumanAIComponent.AdjustSpeedLimit itself: that one is small enough for the
    /// runtime to copy into its callers, where a patch would not be seen.
    /// </summary>
    [HarmonyPatch(typeof(HumanAIComponent), nameof(HumanAIComponent.ParallelUpdateFormationMovement))]
    internal static class CohesionSpeedPatch
    {
        internal static bool Installed { get; private set; }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var original = AccessTools.Method(typeof(HumanAIComponent), nameof(HumanAIComponent.AdjustSpeedLimit),
                new[] { typeof(Agent), typeof(float), typeof(bool) });
            var replacement = AccessTools.Method(typeof(CohesionSpeedPatch), nameof(AdjustSpeedLimit));
            var replaced = 0;
            foreach (var instruction in instructions)
            {
                if (original != null && instruction.Calls(original))
                {
                    replaced++;
                    yield return new CodeInstruction(OpCodes.Call, replacement)
                    {
                        labels = instruction.labels,
                        blocks = instruction.blocks
                    };
                    continue;
                }

                yield return instruction;
            }

            Installed = replaced > 0;
            if (replaced == 0)
                Log.Warn("[" + VeteranCohesionFeature.FeatureId + "] the game's formation movement no longer calls AdjustSpeedLimit; " +
                         "veterans can't be slowed while their formation charges.");
        }

        /// <summary>Stands in for the game's call: same arguments, the instance first.</summary>
        internal static void AdjustSpeedLimit(HumanAIComponent component, Agent agent, float desiredSpeed, bool limitIsMultiplier)
        {
            var logic = VeteranCohesionLogic.Current;
            if (logic != null && agent != null)
            {
                var cap = logic.CapFor(agent);
                if (cap > 0f) VeteranCohesion.Limit(cap, ref desiredSpeed, ref limitIsMultiplier);
            }

            if (agent != null && HorseArcherOrders.Gallops(agent))
            {
                desiredSpeed = 1f;
                limitIsMultiplier = true;
            }

            component.AdjustSpeedLimit(agent, desiredSpeed, limitIsMultiplier);
        }
    }
}
