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
    /// Spears first (DECISIONS AT35, <see cref="SpearRule"/>): soldiers with a polearm and a sidearm fight with the polearm
    /// unless the user's rule allows the sidearm. Runs on every machine for its own AI soldiers; nothing is saved.
    /// </summary>
    public sealed class SpearsFirstFeature : Feature
    {
        internal const string FeatureId = "tactics.spears";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TacticsSpears;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new SpearsFirstLogic());

        public override string Describe()
            => "close " + Settings.Double(K.TacticsSpearsCloseRange).ToString("0.#", CultureInfo.InvariantCulture) + " m, cavalry " +
               Settings.Double(K.TacticsSpearsCavalryRange).ToString("0", CultureInfo.InvariantCulture) + " m, weight " +
               Settings.Double(K.TacticsSpearsWeight).ToString("0.#", CultureInfo.InvariantCulture) + "; " +
               (SpearsFirstLogic.LastSummary ?? "no battle yet");
    }

    /// <summary>
    /// Every half second in a battle or siege, after deployment, each AI soldier this machine runs that carries a polearm
    /// (spear, pike, glaive, lance; not a javelin) and a sidearm (sword, axe, mace, dagger) is checked against the rule:
    /// enemies on foot within the close range against mounted enemies within the cavalry range. While the sidearm is not
    /// allowed the soldier is in polearm mode: the game's weights for choosing weapons favour the polearm (the engine reads
    /// them; <see cref="SpearsFirstStatsPatch"/> keeps them when the game recomputes a soldier's values), and a soldier
    /// holding the sidearm is made to take the polearm back up (at most every few seconds). A soldier holding a bow,
    /// crossbow or throwing weapon is never made to switch. When the sidearm is allowed the game's own weights come back.
    /// In sieges (DECISIONS AT37) soldiers are only weighted, never made to switch, and soldiers working a siege engine, a
    /// stone pile or a ladder (using it or queueing for it) are left to the game everywhere.
    /// The logic counts what soldiers hold and logs a line per battle; <see cref="MeasureOnly"/> (set by the autotest for
    /// every other battle) counts without steering, as the comparison.
    /// </summary>
    internal sealed class SpearsFirstLogic : MissionLogic
    {
        /// <summary>The running battle's logic (one battle at a time), read by the stats patch.</summary>
        internal static SpearsFirstLogic Current;

        /// <summary>Autotest comparison: count, don't steer.</summary>
        internal static bool MeasureOnly;

        internal static string LastSummary;
        internal static int LastPolearmLooks;
        internal static double LastPolearmShare = -1;
        internal static bool LastMeasureOnly;

        /// <summary>Looks are counted once a soldier has been in polearm mode this long.</summary>
        private const float SettleSeconds = 2f;

        private readonly MBList<Agent> _nearby = new MBList<Agent>();
        private readonly List<Agent> _mounted = new List<Agent>();
        private readonly List<Vec2> _mountedAt = new List<Vec2>();
        private readonly HashSet<int> _eligibleSeen = new HashSet<int>();
        private readonly Stopwatch _clock = new Stopwatch();
        private State[] _states = new State[256];
        private float[] _polearmFavour = new float[256];
        private float[] _sidearmFavour = new float[256];
        private bool _battle;
        private bool _siege;
        private bool _failed;
        private float _nextCheck;
        private bool _measureOnly;

        private int _checks;
        private int _polearmLooks;
        private int _polearmInHand;
        private int _sidearmInHandInPolearmMode;
        private int _freeLooks;
        private int _sidearmInHandWhenFree;
        private int _toPolearmMode;
        private int _toFree;
        private int _rewields;

        private sealed class State
        {
            public bool PolearmMode;
            public float ModeSince;
            public float LastAllowedAt = -1f;
            public float LastRewieldAt = -100f;
        }

        public override void AfterStart()
        {
            try
            {
                var mission = Mission;
                _battle = mission != null && (mission.IsFieldBattle || mission.IsSiegeBattle || mission.IsSallyOutBattle);
                _siege = _battle && !mission.IsFieldBattle;
                if (_battle) Current = this;
            }
            catch (Exception ex)
            {
                _battle = false;
                Log.Error(SpearsFirstFeature.FeatureId, ex, "AfterStart");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (!_battle || _failed) return;
            var mission = Mission;
            if (mission == null || !mission.IsDeploymentFinished || mission.MissionEnded) return;
            var now = mission.CurrentTime;
            if (now < _nextCheck) return;
            _nextCheck = now + (float)SpearRule.CheckSeconds;
            try
            {
                _clock.Start();
                Check(mission, now);
            }
            catch (Exception ex)
            {
                // Fail safe: give every soldier the game's own weights back for the rest of this battle.
                _failed = true;
                ReleaseAll();
                Log.Error(SpearsFirstFeature.FeatureId, ex, "tick");
            }
            finally
            {
                _clock.Stop();
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            var index = affectedAgent?.Index ?? -1;
            if (index < 0 || index >= _states.Length) return;
            _states[index] = null;
            _polearmFavour[index] = 0f;
            _sidearmFavour[index] = 0f;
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
                Log.Error(SpearsFirstFeature.FeatureId, ex, "remove");
            }
            finally
            {
                if (Current == this) Current = null;
            }

            base.OnRemoveBehavior();
        }

        /// <summary>For <see cref="SpearsFirstStatsPatch"/>: the weights of a soldier in polearm mode (any thread; reads only).</summary>
        internal void ApplyFavour(Agent agent, AgentDrivenProperties properties)
        {
            var index = agent.Index;
            var polearm = _polearmFavour;
            var sidearm = _sidearmFavour;
            if (index < 0 || index >= polearm.Length || index >= sidearm.Length) return;
            var p = polearm[index];
            var s = sidearm[index];
            if (p <= 0f || s <= 0f) return;
            properties.AiWeaponFavorMultiplierPolearm = p;
            properties.AiWeaponFavorMultiplierMelee = s;
        }

        private void Check(Mission mission, float now)
        {
            _checks++;
            _measureOnly = MeasureOnly;
            var closeRange = (float)Math.Max(0.1, Settings.Double(K.TacticsSpearsCloseRange));
            var cavalryRange = (float)Math.Max(0, Settings.Double(K.TacticsSpearsCavalryRange));
            var weight = Settings.Double(K.TacticsSpearsWeight);
            var hold = Settings.Double(K.TacticsSpearsHoldSeconds);
            CollectMounted(mission);

            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null || !agent.IsHuman || agent.IsMainAgent || !MissionAgents.IsLocalAi(agent)) continue;
                var team = agent.Team;
                if (team == null) continue;
                // Working a siege engine, a stone pile or a ladder: left to the game.
                if (agent.IsUsingGameObject || agent.IsInLadderQueue)
                {
                    Release(agent);
                    continue;
                }

                if (!Classify(agent, out var polearmSlot, out var carriesRanged))
                {
                    Release(agent);
                    continue;
                }

                _eligibleSeen.Add(agent.Index);
                var state = StateOf(agent.Index);
                var position = agent.Position.AsVec2;
                var foot = CountFootEnemies(mission, position, closeRange, team);
                var mounted = foot > 0 ? CountMountedEnemies(position, cavalryRange, team, foot) : 0;
                var ruleAllows = SpearRule.SidearmAllowed(foot, mounted);
                if (ruleAllows) state.LastAllowedAt = now;
                var polearmMode = !SpearRule.AllowedWithHold(ruleAllows, state.LastAllowedAt, now, hold);
                if (polearmMode != state.PolearmMode)
                {
                    state.PolearmMode = polearmMode;
                    state.ModeSince = now;
                    if (polearmMode) _toPolearmMode++;
                    else _toFree++;
                }

                var wielded = agent.GetPrimaryWieldedItemIndex();
                var holdsPolearm = wielded == polearmSlot;
                var holdsSidearm = !holdsPolearm && IsSidearmSlot(agent, wielded);
                Count(state, now, holdsPolearm, holdsSidearm);
                if (_measureOnly)
                {
                    Release(agent);
                    continue;
                }

                if (polearmMode)
                {
                    SetFavour(agent, SpearRule.PolearmFavour(weight, carriesRanged), SpearRule.SidearmFavour(weight));
                    if (holdsSidearm && !_siege && now - state.LastRewieldAt >= SpearRule.RewieldSeconds)
                    {
                        state.LastRewieldAt = now;
                        _rewields++;
                        agent.TryToWieldWeaponInSlot(polearmSlot, Agent.WeaponWieldActionType.WithAnimation, false);
                    }
                }
                else
                {
                    Release(agent);
                }
            }
        }

        private void Count(State state, float now, bool holdsPolearm, bool holdsSidearm)
        {
            if (state.PolearmMode)
            {
                if (now - state.ModeSince < SettleSeconds) return;
                _polearmLooks++;
                if (holdsPolearm) _polearmInHand++;
                else if (holdsSidearm) _sidearmInHandInPolearmMode++;
            }
            else
            {
                _freeLooks++;
                if (holdsSidearm) _sidearmInHandWhenFree++;
            }
        }

        /// <summary>The soldier carries a melee polearm and a sidearm; also whether it carries a ranged weapon.</summary>
        private static bool Classify(Agent agent, out EquipmentIndex polearmSlot, out bool carriesRanged)
        {
            polearmSlot = EquipmentIndex.None;
            carriesRanged = false;
            var sidearm = false;
            var equipment = agent.Equipment;
            if (equipment == null) return false;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
            {
                var weapon = equipment[slot];
                if (weapon.IsEmpty) continue;
                var primary = weapon.Item?.PrimaryWeapon;
                if (primary == null) continue;
                if (IsPolearm(primary))
                {
                    if (polearmSlot == EquipmentIndex.None) polearmSlot = slot;
                }
                else if (IsSidearm(primary)) sidearm = true;
                else if (primary.IsRangedWeapon || primary.IsConsumable) carriesRanged = true;
            }

            return polearmSlot != EquipmentIndex.None && sidearm;
        }

        private static bool IsPolearm(WeaponComponentData weapon)
        {
            var c = weapon.WeaponClass;
            return (c == WeaponClass.OneHandedPolearm || c == WeaponClass.TwoHandedPolearm || c == WeaponClass.LowGripPolearm) &&
                   weapon.IsMeleeWeapon && !weapon.IsConsumable;
        }

        private static bool IsSidearm(WeaponComponentData weapon)
        {
            var c = weapon.WeaponClass;
            return c >= WeaponClass.Dagger && c <= WeaponClass.TwoHandedMace && !weapon.IsConsumable;
        }

        private static bool IsSidearmSlot(Agent agent, EquipmentIndex slot)
        {
            if (slot < EquipmentIndex.WeaponItemBeginSlot || slot >= EquipmentIndex.NumAllWeaponSlots) return false;
            var weapon = agent.Equipment[slot];
            var primary = weapon.IsEmpty ? null : weapon.Item?.PrimaryWeapon;
            return primary != null && IsSidearm(primary);
        }

        private int CountFootEnemies(Mission mission, Vec2 position, float range, Team team)
        {
            mission.GetNearbyEnemyAgents(position, range, team, _nearby);
            var count = 0;
            for (var i = 0; i < _nearby.Count; i++)
            {
                var enemy = _nearby[i];
                if (enemy != null && enemy.IsHuman && enemy.IsActive() && !enemy.HasMount) count++;
            }

            return count;
        }

        /// <summary>
        /// Mounted enemies within range, counting no further than <paramref name="enough"/>. The distance is checked first
        /// (managed arithmetic) and the team only for riders in range: the team check is an engine call, and asking it for
        /// every rider on the field for every spearman in contact cost milliseconds per check at 1000 soldiers (DECISIONS PF3).
        /// </summary>
        private int CountMountedEnemies(Vec2 position, float range, Team team, int enough)
        {
            var rangeSq = range * range;
            var count = 0;
            for (var i = 0; i < _mounted.Count && count < enough; i++)
            {
                if (_mountedAt[i].DistanceSquared(position) >= rangeSq) continue;
                var riderTeam = _mounted[i].Team;
                if (riderTeam == null || ReferenceEquals(riderTeam, team) || !riderTeam.IsEnemyOf(team)) continue;
                count++;
            }

            return count;
        }

        private void CollectMounted(Mission mission)
        {
            _mounted.Clear();
            _mountedAt.Clear();
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent == null || !agent.IsHuman || !agent.IsActive() || !agent.HasMount) continue;
                _mounted.Add(agent);
                _mountedAt.Add(agent.Position.AsVec2);
            }
        }

        private State StateOf(int index)
        {
            if (index >= _states.Length) Grow(index);
            return _states[index] ?? (_states[index] = new State());
        }

        private void Grow(int index)
        {
            var size = Math.Max(index + 1, _states.Length * 2);
            Array.Resize(ref _states, size);
            var polearm = _polearmFavour;
            var sidearm = _sidearmFavour;
            Array.Resize(ref polearm, size);
            Array.Resize(ref sidearm, size);
            _polearmFavour = polearm;
            _sidearmFavour = sidearm;
        }

        private void SetFavour(Agent agent, float polearm, float sidearm)
        {
            var index = agent.Index;
            if (index >= _polearmFavour.Length) Grow(index);
            if (_polearmFavour[index] == polearm && _sidearmFavour[index] == sidearm) return;
            _polearmFavour[index] = polearm;
            _sidearmFavour[index] = sidearm;
            var properties = agent.AgentDrivenProperties;
            if (properties == null) return;
            properties.AiWeaponFavorMultiplierPolearm = polearm;
            properties.AiWeaponFavorMultiplierMelee = sidearm;
            agent.UpdateCustomDrivenProperties();
        }

        /// <summary>The game's own weights back (both 1, set by the game for every soldier).</summary>
        private void Release(Agent agent)
        {
            var index = agent.Index;
            if (index < 0 || index >= _polearmFavour.Length || _polearmFavour[index] <= 0f) return;
            _polearmFavour[index] = 0f;
            _sidearmFavour[index] = 0f;
            if (!agent.IsActive()) return;
            var properties = agent.AgentDrivenProperties;
            if (properties == null) return;
            properties.AiWeaponFavorMultiplierPolearm = 1f;
            properties.AiWeaponFavorMultiplierMelee = 1f;
            agent.UpdateCustomDrivenProperties();
        }

        private void ReleaseAll()
        {
            var mission = Mission;
            if (mission?.Agents == null) return;
            var agents = mission.Agents;
            for (var i = 0; i < agents.Count; i++)
            {
                var agent = agents[i];
                if (agent != null) Release(agent);
            }
        }

        private void Summarise()
        {
            var share = _polearmLooks == 0 ? -1 : (double)_polearmInHand / _polearmLooks;
            var text = "spears first (" + (_measureOnly ? "measuring only" : "steering") + "): " + _eligibleSeen.Count +
                       " soldier(s) with a polearm and a sidearm; in polearm mode " + Percent(_polearmInHand, _polearmLooks) +
                       " of " + _polearmLooks + " look(s) with the polearm in hand, " + Percent(_sidearmInHandInPolearmMode, _polearmLooks) +
                       " the sidearm; with the sidearm allowed " + Percent(_sidearmInHandWhenFree, _freeLooks) + " of " + _freeLooks +
                       " with the sidearm; " + _toPolearmMode + " switch(es) to polearm mode, " + _toFree + " to the sidearm allowed, " +
                       _rewields + " time(s) made to take the polearm up; " + _checks + " check(s), " +
                       (_clock.Elapsed.TotalMilliseconds / Math.Max(1, _checks)).ToString("0.00", CultureInfo.InvariantCulture) + " ms each";
            LastSummary = text;
            LastPolearmLooks = _polearmLooks;
            LastPolearmShare = share;
            LastMeasureOnly = _measureOnly;
            Log.Info("S" + text.Substring(1) + "."); // "Spears first (steering): ..."
        }

        private static string Percent(int part, int whole) =>
            whole == 0 ? "-" : (100.0 * part / whole).ToString("0", CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>
    /// The game sets every soldier's weapon weights to 1 whenever it recomputes the soldier's values (on spawn and when the
    /// soldier changes weapons); for a soldier in polearm mode this puts the spears-first weights back on top.
    /// </summary>
    [HarmonyPatch(typeof(AgentStatCalculateModel), "SetAiRelatedProperties")]
    internal static class SpearsFirstStatsPatch
    {
        private static void Postfix(Agent agent, AgentDrivenProperties agentDrivenProperties)
        {
            var logic = SpearsFirstLogic.Current;
            if (logic == null || agent == null || agentDrivenProperties == null) return;
            try
            {
                logic.ApplyFavour(agent, agentDrivenProperties);
            }
            catch (Exception ex)
            {
                Log.Error(SpearsFirstFeature.FeatureId, ex, "weapon weights");
            }
        }
    }
}
