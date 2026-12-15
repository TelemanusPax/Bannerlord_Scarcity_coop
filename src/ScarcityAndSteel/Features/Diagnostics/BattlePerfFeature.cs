using System;
using System.Diagnostics;
using System.Globalization;
using HarmonyLib;
using ScarcityAndSteel.Core.Diagnostics;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Rts;
using ScarcityAndSteel.Infrastructure;
using ScarcityAndSteel.Rts;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Diagnostics
{
    /// <summary>
    /// Battle performance log (DECISIONS PF1, LAG.md): one "[perf]" line per battle in the mod's log with the frame rate
    /// and its spread, the soldiers on the field, how long the game's own battle simulation took each frame, and in co-op
    /// how often the soldiers run by the other machine moved on this one, and where the camera was: the frame rate depends
    /// a lot on how many soldiers are close to the view, so two battles are only comparable from similar views. With the
    /// profile setting on, every part of the mod that runs in the battle is timed as well (<see cref="PerfProfiler"/>).
    /// Local only: nothing is sent or synced.
    /// </summary>
    public sealed class BattlePerfFeature : Feature
    {
        public override string Id => "general.perf";

        public override string ToggleKey => K.GeneralPerfLog;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new BattlePerfLogic());

        public override string Describe() => BattlePerfLogic.LastReport ?? "no battle measured yet";
    }

    /// <summary>Measures one mission; see <see cref="BattlePerfFeature"/>.</summary>
    internal sealed class BattlePerfLogic : MissionLogic
    {
        private const int TrackedPuppetCount = 24;
        private const double PauseMs = 2000;
        private const float NearCameraMetres = 30f;
        private static readonly double MsPerTick = 1000.0 / Stopwatch.Frequency;
        private static BattlePerfLogic _current;

        // Frames before the first casualty (the armies closing in) and from it on (the fighting), kept apart: the fighting is
        // the heavy part, and a short battle may have little of it.
        private readonly FrameHistogram _approachFrames = new FrameHistogram();
        private readonly FrameHistogram _approachTicks = new FrameHistogram();
        private readonly FrameHistogram _fightFrames = new FrameHistogram();
        private readonly FrameHistogram _fightTicks = new FrameHistogram();
        private readonly FrameHistogram _puppetIntervals = new FrameHistogram();
        private readonly Agent[] _puppets = new Agent[TrackedPuppetCount];
        private readonly Vec3[] _puppetPositions = new Vec3[TrackedPuppetCount];
        private readonly long[] _puppetMoved = new long[TrackedPuppetCount];
        private bool _active;
        private bool _profile;
        private bool _reported;
        private bool _wasMeasuring;
        private long _lastFrame;
        private long _fightStart;
        private long _missionTickTicks;
        private long _lastSample;
        private long _lastPuppetPick;
        private int _pauses;
        private int _samples;
        private long _humanSum;
        private int _peakHumans;
        private int _peakMounts;
        private long _puppetSum;
        private int _peakPuppets;
        private int _battleSize;
        private int _waves;
        private float _proximityRadius = -1f;
        private int _proximityReads;
        // Where the camera was, sampled with the soldiers once a second; [0] before the first casualty, [1] from it on.
        private readonly int[] _viewSamples = new int[2];
        private readonly long[] _nearCameraSum = new long[2];
        private readonly int[] _freeCameraSamples = new int[2];

        /// <summary>The last battle's "[perf]" line (also in the log), for the autotest and the console.</summary>
        public static string LastReport { get; private set; }

        internal static void ClearLastReport() => LastReport = null;

        /// <summary>Real seconds since the battle in progress had its first casualty, or -1 (for the autotest).</summary>
        internal static double SecondsFighting
        {
            get
            {
                var current = _current;
                return current == null || current._fightStart == 0 ? -1 : (Stopwatch.GetTimestamp() - current._fightStart) * MsPerTick / 1000.0;
            }
        }

        // EarlyStart, not OnBehaviorInitialize: a logic added from a module's OnMissionBehaviorInitialize never gets the
        // latter (MissionLogicStartTests).
        public override void EarlyStart()
        {
            base.EarlyStart();
            _active = Settings.On(K.GeneralPerfLog) || DevFlags.Autotest;
            if (!_active) return;
            _profile = Settings.On(K.GeneralPerfProfile) || DevFlags.Has("/sns_autotest_profile");
            _current = this;
            try
            {
                _battleSize = BannerlordConfig.GetRealBattleSize();
                _waves = BannerlordConfig.GetReinforcementWaveCount();
            }
            catch
            {
                _battleSize = -1;
            }

            if (_profile) PerfProfiler.Start();
        }

        /// <summary>Called by <see cref="MissionTickTimerPatch"/> with the time the game's mission tick took.</summary>
        internal static void AddMissionTick(long ticks)
        {
            var current = _current;
            if (current != null) current._missionTickTicks += ticks;
        }

        public override void OnMissionTick(float dt)
        {
            if (!_active) return;
            var now = Stopwatch.GetTimestamp();
            var mission = Mission;
            // Battle frames only: not paused (dt 0), not in fast-forward, not during deployment or a cut scene.
            var measuring = dt > 0f && !mission.IsFastForward && mission.Mode == MissionMode.Battle;
            if (measuring && _wasMeasuring && _lastFrame != 0)
            {
                var ms = (now - _lastFrame) * MsPerTick;
                if (ms < PauseMs)
                {
                    var fighting = _fightStart != 0;
                    (fighting ? _fightFrames : _approachFrames).Add(ms);
                    (fighting ? _fightTicks : _approachTicks).Add(_missionTickTicks * MsPerTick);
                }
                else
                {
                    _pauses++;
                }
            }

            _missionTickTicks = 0;
            _lastFrame = now;
            _wasMeasuring = measuring;
            if (_profile) PerfProfiler.Measuring = measuring;
            if (!measuring) return;
            if (now - _lastSample >= Stopwatch.Frequency)
            {
                _lastSample = now;
                SampleAgents(mission);
                // Read once a second until the engine gives a value (it can answer 0 early in a battle).
                if (_proximityRadius <= 0f && _proximityReads++ < 60) _proximityRadius = ProximityMapRadius(mission);
            }

            if (_peakPuppets > 0) TrackPuppets(mission, now);
        }

        /// <summary>
        /// The widest nearby-soldier search the game answers from its proximity map; a wider one makes it loop over every
        /// soldier on the field (AgentProximityMap.BeginSearch). Logged so the mod's own search radii can be checked.
        /// </summary>
        private static float ProximityMapRadius(Mission mission)
        {
            try
            {
                var method = AccessTools.Method(typeof(Mission), "ProximityMapMaxSearchRadius");
                return method == null ? 0f : (float)method.Invoke(mission, null);
            }
            catch (Exception ex)
            {
                Log.Warn("[perf] could not read the proximity map's search radius: " + ex.GetBaseException().Message);
                return 0f;
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (!_active || _fightStart != 0 || affectedAgent == null || !affectedAgent.IsHuman) return;
            if (agentState != AgentState.Killed && agentState != AgentState.Unconscious) return;
            _fightStart = Stopwatch.GetTimestamp();
            // The profile covers the fighting.
            if (_profile) PerfProfiler.ResetCounters();
        }

        protected override void OnEndMission()
        {
            base.OnEndMission();
            Report();
        }

        public override void OnRemoveBehavior()
        {
            Report();
            if (_current == this) _current = null;
            base.OnRemoveBehavior();
        }

        private void SampleAgents(Mission mission)
        {
            var agents = mission.Agents;
            var camera = mission.GetCameraFrame().origin;
            const float nearSquared = NearCameraMetres * NearCameraMetres;
            int humans = 0, mounts = 0, puppets = 0, nearCamera = 0;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent.IsHuman)
                {
                    humans++;
                    // Coop's puppets: soldiers the other machine runs, moved here by Coop (DEV_GUIDE section 5).
                    if (agent.Controller == AgentControllerType.None) puppets++;
                    if (agent.Position.DistanceSquared(camera) <= nearSquared) nearCamera++;
                }
                else if (agent.IsMount)
                {
                    mounts++;
                }
            }

            var phase = _fightStart != 0 ? 1 : 0;
            _viewSamples[phase]++;
            _nearCameraSum[phase] += nearCamera;
            if (RtsBridge.FreeCameraOn(mission)) _freeCameraSamples[phase]++;
            _samples++;
            _humanSum += humans;
            _puppetSum += puppets;
            if (humans > _peakHumans) _peakHumans = humans;
            if (mounts > _peakMounts) _peakMounts = mounts;
            if (puppets > _peakPuppets) _peakPuppets = puppets;
        }

        /// <summary>
        /// How often the soldiers run by the other machine change position here: a few of them are watched each frame and
        /// the time between two position changes is recorded (standing soldiers, over a second, are left out). Far
        /// longer than a frame means jerky troops even at a good frame rate.
        /// </summary>
        private void TrackPuppets(Mission mission, long now)
        {
            if (now - _lastPuppetPick >= 5 * Stopwatch.Frequency)
            {
                _lastPuppetPick = now;
                PickPuppets(mission, now);
            }

            for (var i = 0; i < TrackedPuppetCount; i++)
            {
                var agent = _puppets[i];
                if (agent == null) continue;
                if (!agent.IsActive())
                {
                    _puppets[i] = null;
                    continue;
                }

                var position = agent.Position;
                if (position.x == _puppetPositions[i].x && position.y == _puppetPositions[i].y && position.z == _puppetPositions[i].z) continue;
                var ms = (now - _puppetMoved[i]) * MsPerTick;
                if (_puppetMoved[i] != 0 && ms <= 1000) _puppetIntervals.Add(ms);
                _puppetPositions[i] = position;
                _puppetMoved[i] = now;
            }
        }

        private void PickPuppets(Mission mission, long now)
        {
            var slot = 0;
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count && slot < TrackedPuppetCount; i++)
            {
                var agent = agents[i];
                if (!agent.IsHuman || agent.Controller != AgentControllerType.None) continue;
                if (_puppets[slot] != agent)
                {
                    _puppets[slot] = agent;
                    _puppetPositions[slot] = agent.Position;
                    _puppetMoved[slot] = 0;
                }

                slot++;
            }

            for (; slot < TrackedPuppetCount; slot++) _puppets[slot] = null;
        }

        private void Report()
        {
            if (!_active || _reported) return;
            _reported = true;
            if (_profile) PerfProfiler.Measuring = false;
            var fought = _fightFrames.Frames >= 30;
            var frames = fought ? _fightFrames : _approachFrames;
            var ticks = fought ? _fightTicks : _approachTicks;
            if (frames.Frames < 30 || _peakHumans < 10)
            {
                if (_profile) PerfProfiler.Stop();
                return;
            }

            var mission = Mission;
            var kind = mission == null ? "mission" : mission.IsSiegeBattle ? "siege" : mission.IsSallyOutBattle ? "sally-out" : mission.IsFieldBattle ? "field battle" : "mission";
            var text = "[perf] " + kind + " on " + (mission?.SceneName ?? "?") + " (" + NetworkRole.Name + ", battle-size option " + _battleSize +
                       ", reinforcement waves " + _waves + "): " + (fought ? "fighting (from the first casualty): " : "no fighting measured; ") +
                       frames.Describe() + "; the game's mission tick (main thread) " + FrameHistogram.F1(ticks.AverageMs) +
                       " ms a frame on average, median " + FrameHistogram.F1(ticks.Percentile(0.5)) + " ms, 95% " +
                       FrameHistogram.F1(ticks.Percentile(0.95)) + " ms (" + Share(ticks.TotalMs, frames.TotalMs) + " of the frame time)" +
                       (fought && _approachFrames.Frames > 0
                           ? "; before it, " + FrameHistogram.F1(_approachFrames.AverageFps) + " fps on average (median frame " +
                             FrameHistogram.F1(_approachFrames.Percentile(0.5)) + " ms, mission tick " + FrameHistogram.F1(_approachTicks.AverageMs) +
                             " ms, " + _approachFrames.Frames + " frames)"
                           : string.Empty) +
                       "; soldiers on the field " + Avg(_humanSum) + " on average, " + _peakHumans + " at most (horses " + _peakMounts + " at most)" +
                       DescribeView(fought ? 1 : 0);
            if (_peakPuppets > 0)
            {
                text += "; co-op: soldiers run by the other machine " + Avg(_puppetSum) + " on average, " + _peakPuppets + " at most; their positions changed every " +
                        FrameHistogram.F1(_puppetIntervals.Percentile(0.5)) + " ms (median; 95% " + FrameHistogram.F1(_puppetIntervals.Percentile(0.95)) + " ms, " +
                        _puppetIntervals.Frames + " moves seen)";
            }

            if (_proximityRadius <= 0f) text += "; the proximity map's search radius was not readable";
            else
                text += "; nearby-soldier searches up to " + _proximityRadius.ToString("0.#", CultureInfo.InvariantCulture) + " m use the game's proximity map";
            if (_pauses > 0) text += "; " + _pauses + " pause(s) over 2 s left out";
            if (_profile)
            {
                text += "; " + ProfileReport.Describe(PerfProfiler.Snapshot(), frames.Frames, 10);
                PerfProfiler.Stop();
            }

            LastReport = text;
            Log.Info(text + ".");
        }

        private string Avg(long sum) => _samples == 0 ? "0" : ((double)sum / _samples).ToString("0", CultureInfo.InvariantCulture);

        private string DescribeView(int phase)
        {
            var samples = _viewSamples[phase];
            if (samples == 0) return string.Empty;
            var near = ((double)_nearCameraSum[phase] / samples).ToString("0", CultureInfo.InvariantCulture);
            return "; view: " + near + " soldiers within " + NearCameraMetres.ToString("0", CultureInfo.InvariantCulture) + " m of the camera on average" +
                   (RtsHost.Started && RtsHost.CameraOn ? ", the RTS free camera on " + Share(_freeCameraSamples[phase], samples) + " of the time" : string.Empty);
        }

        private static string Share(double part, double whole) =>
            whole <= 0 ? "0%" : (part * 100.0 / whole).ToString("0", CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>
    /// Times the game's mission tick (<c>MissionState.TickMissionAux</c>: the mission's simulation, AI and mission
    /// behaviours on the main thread) for the battle performance log. Observes only (no skipping prefix: DEV_GUIDE
    /// section 4, check-coop.ps1).
    /// </summary>
    [HarmonyPatch(typeof(MissionState), "TickMissionAux")]
    internal static class MissionTickTimerPatch
    {
        private static void Prefix(out long __state) => __state = Stopwatch.GetTimestamp();

        private static void Postfix(long __state) => BattlePerfLogic.AddMissionTick(Stopwatch.GetTimestamp() - __state);
    }
}
