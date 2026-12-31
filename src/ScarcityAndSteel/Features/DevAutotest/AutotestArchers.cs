using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// What soldiers on foot with a bow or crossbow do in a test battle: once a second, how many of those with arrows left and an
    /// enemy near have done nothing for a while (no shot, no blow, no guard, no step), and what they have in common. It
    /// changes nothing in the battle.
    /// </summary>
    internal sealed class AutotestArchers : MissionLogic
    {
        private const float IdleSeconds = 8f;
        private const float NearMetres = 60f;
        private const float CloseMetres = 8f;

        private sealed class Watch
        {
            public float LastBusy;
        }

        private sealed class Tally
        {
            public int Looks, Near, NearIdle, Close, CloseIdle, Shots;
        }

        private readonly Dictionary<Agent, Watch> _archers = new Dictionary<Agent, Watch>();
        private readonly Dictionary<BattleSideEnum, Tally> _now = new Dictionary<BattleSideEnum, Tally>();
        private readonly Dictionary<BattleSideEnum, Tally> _all = new Dictionary<BattleSideEnum, Tally>();
        private readonly Dictionary<string, int> _signs = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _allSigns = new Dictionary<string, int>();
        private float _next;
        private int _second;

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (agent == null || !agent.IsHuman || agent.IsPlayerControlled || agent.HasMount || agent.Character == null || !agent.Character.IsRanged) return;
            _archers[agent] = new Watch { LastBusy = Mission.CurrentTime };
        }

        public override void OnAgentRemoved(Agent affected, Agent affector, AgentState state, KillingBlow blow)
        {
            if (affected != null) _archers.Remove(affected);
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation, bool hasRigidBody, int forcedMissileIndex)
        {
            if (shooterAgent == null || !_archers.TryGetValue(shooterAgent, out var watch)) return;
            watch.LastBusy = Mission.CurrentTime;
            Of(_now, shooterAgent).Shots++;
            Of(_all, shooterAgent).Shots++;
        }

        public override void OnMissionTick(float dt)
        {
            var now = Mission.CurrentTime;
            if (now < _next || !Mission.IsDeploymentFinished) return;
            _next = now + 1f;
            foreach (var pair in _archers)
            {
                var agent = pair.Key;
                var watch = pair.Value;
                if (!agent.IsActive() || agent.Team == null || !MissionAgents.IsLocalAi(agent) || agent.IsRunningAway) continue;
                var action = agent.GetCurrentActionType(1);
                var busy = action >= Agent.ActionCodeType.DefendFist && action < Agent.ActionCodeType.CombatAllEnd ||
                           action >= Agent.ActionCodeType.StrikeBegin && action <= Agent.ActionCodeType.StrikeEnd || action == Agent.ActionCodeType.EquipUnequip;
                if (busy || agent.Velocity.AsVec2.Length > 0.7f) watch.LastBusy = now;
                if (Arrows(agent) <= 0) continue;
                var enemy = Nearest(agent);
                var here = Of(_now, agent);
                var all = Of(_all, agent);
                here.Looks++;
                all.Looks++;
                if (enemy > NearMetres) continue;
                var idle = now - watch.LastBusy >= IdleSeconds;
                here.Near++;
                all.Near++;
                if (enemy <= CloseMetres)
                {
                    here.Close++;
                    all.Close++;
                }

                if (!idle) continue;
                here.NearIdle++;
                all.NearIdle++;
                if (enemy <= CloseMetres)
                {
                    here.CloseIdle++;
                    all.CloseIdle++;
                }

                var sign = Sign(agent, enemy, now - watch.LastBusy);
                _signs.TryGetValue(sign, out var n);
                _signs[sign] = n + 1;
                _allSigns.TryGetValue(sign, out n);
                _allSigns[sign] = n + 1;
            }

            if (++_second % 30 != 0) return;
            foreach (var pair in _now) Report("archers " + now.ToString("0", CultureInfo.InvariantCulture) + " s, " + pair.Key, pair.Value);
            foreach (var sign in _signs.OrderByDescending(s => s.Value).Take(4)) Log.Info("[autotest]   idle x" + sign.Value + ": " + sign.Key);
            _now.Clear();
            _signs.Clear();
            Formations();
        }

        protected override void OnEndMission()
        {
            foreach (var pair in _all) Report("archers in all, " + pair.Key, pair.Value);
            foreach (var sign in _allSigns.OrderByDescending(s => s.Value).Take(15)) Log.Info("[autotest]   idle in all x" + sign.Value + ": " + sign.Key);
        }

        private void Formations()
        {
            foreach (var team in Mission.Teams)
            foreach (var formation in team.FormationsIncludingSpecialAndEmpty)
            {
                if (formation.CountOfUnits == 0) continue;
                var archers = formation.GetCountOfUnitsWithCondition(a => a != null && _archers.ContainsKey(a));
                if (archers == 0) continue;
                Log.Info("[autotest]   " + team.Side + " " + (int)formation.FormationIndex + ": " + formation.CountOfUnits + " men, " + archers + " archers, detached " + formation.DetachedUnits.Count + ", " + Orders(formation) +
                         ", at " + formation.CachedAveragePosition.x.ToString("0") + "," + formation.CachedAveragePosition.y.ToString("0") + " wide " + formation.Width.ToString("0") + " deep " + formation.Depth.ToString("0"));
            }
        }

        private static string Orders(Formation f) =>
            (f.IsAIControlled ? "AI " : "ordered ") + (f.AI?.ActiveBehavior?.GetType().Name.Replace("Behavior", string.Empty) ?? "none") + "/" + f.GetReadonlyMovementOrderReference().OrderEnum + "/" +
            f.ArrangementOrder.OrderEnum + "/" + f.FiringOrder.OrderEnum + "/" +
            (f.QuerySystem.IsRangedFormation ? "ranged" : f.QuerySystem.IsInfantryFormation ? "foot" : f.QuerySystem.IsCavalryFormation ? "horse" : "horse archers");

        private static string Sign(Agent a, float enemy, float idle)
        {
            var f = a.Formation;
            var hand = a.GetPrimaryWieldedItemIndex();
            var held = hand == EquipmentIndex.None ? "empty hands" : a.Equipment[hand].IsEmpty ? "?" : a.Equipment[hand].CurrentUsageItem?.WeaponClass.ToString();
            var target = a.GetTargetAgent();
            return a.Team.Side + " " + (f == null ? "NO FORMATION" : (int)f.FormationIndex + " " + Orders(f)) + (a.IsDetachedFromFormation ? " DETACHED" : string.Empty) + ", " + held +
                   ", alarm " + ((int)a.AIStateFlags) + ", target " + (target == null ? "none" : a.GetLastTargetVisibilityState().ToString()) + ", scripted " + a.GetScriptedFlags() + ", action " + a.GetCurrentActionType(1) +
                   ", enemy " + (enemy < 8 ? "<8" : enemy < 30 ? "<30" : "<60") + (idle > 60 ? ", for over a minute" : string.Empty) + ", rigid " + (f != null && a.IsFormationFrameEnabled) + ", formation told " + a.GetTargetFormationIndex();
        }

        private static int Arrows(Agent agent)
        {
            var arrows = 0;
            var equipment = agent.Equipment;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
                if (!equipment[slot].IsEmpty && equipment[slot].IsAnyAmmo()) arrows += equipment[slot].Amount;
            return arrows;
        }

        private float Nearest(Agent agent)
        {
            var at = agent.Position.AsVec2;
            var best = float.MaxValue;
            foreach (var other in Mission.Agents)
            {
                if (!other.IsHuman || !other.IsActive() || other.IsRunningAway || other.Team == null || !other.Team.IsEnemyOf(agent.Team)) continue;
                best = Math.Min(best, other.Position.AsVec2.DistanceSquared(at));
            }

            return best == float.MaxValue ? best : (float)Math.Sqrt(best);
        }

        private static Tally Of(Dictionary<BattleSideEnum, Tally> tallies, Agent agent)
        {
            var side = agent.Team?.Side ?? BattleSideEnum.None;
            if (!tallies.TryGetValue(side, out var tally)) tallies[side] = tally = new Tally();
            return tally;
        }

        private static void Report(string who, Tally t) => Log.Info(string.Format(CultureInfo.InvariantCulture,
            "[autotest] {0}: {1} looks with arrows, enemy within {2} m {3}, idle {4} ({5:0}%); within {6} m {7}, idle {8} ({9:0}%); {10} shots.",
            who, t.Looks, NearMetres, t.Near, t.NearIdle, 100.0 * t.NearIdle / Math.Max(1, t.Near), CloseMetres, t.Close, t.CloseIdle, 100.0 * t.CloseIdle / Math.Max(1, t.Close), t.Shots));
    }
}
