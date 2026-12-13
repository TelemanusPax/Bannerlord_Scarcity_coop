using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Hand-thrown stone check of the siege smoke test (DECISIONS SG8). Six soldiers of the player's side are built in a
    /// ring a metre across near their side's reinforcement point. A stone from the scene's stone piles is put into the
    /// game's table of missiles in flight (launched high above the battle, thrown by a defender), and the game's own
    /// splash damage (Mission.MissileAreaDamageCallback, which the engine calls when such a stone lands) is called for it
    /// landing on the head of one of the six: the game lists the men in reach, the mod's hook cuts the list, and the game
    /// hurts the men left on it. Stones launched to land among the soldiers made no splash in the first runs (the engine's
    /// missile for a siege engine's shot behaves differently from a thrown stone), hence the direct call. Two mission
    /// seconds later the splash must have been cut and at most siege.hand_stones.max_hurt - 1 of the five others may be
    /// hurt (the man under the stone takes the direct hit, which the splash leaves to the game and this test doesn't
    /// deal). Survivors are taken out of the battle (faded out). The soldiers belong to no party, so the campaign's battle
    /// records never count them.
    /// </summary>
    internal sealed class AutotestHandStone
    {
        private const int Men = 6;
        private const float RingRadius = 0.5f;
        private const float HeadHeight = 1.7f;
        private const float StoneSpeed = 14f;
        private const float StoneDamage = 100f;
        private const float SplashRadius = 1.2f;
        private const float LaunchHeight = 150f;
        private const float CheckMissionSeconds = 2f;

        private static readonly MethodInfo Splash = AccessTools.Method(typeof(Mission), "MissileAreaDamageCallback");

        private readonly string _tag;
        private readonly List<Agent> _men = new List<Agent>();
        private Agent _target;
        private float _checkAt = -1f;
        private int _inReach;
        private int _splashesBefore;
        private int _trimmedBefore;
        private int _sparedBefore;

        public AutotestHandStone(string tag)
        {
            _tag = tag;
        }

        public string Note { get; private set; }

        public void Throw(Mission mission)
        {
            var logic = HandStoneLogic.Current;
            if (logic == null || logic.Mission != mission || Splash == null)
            {
                Note = "hand-stone test FAILED (" + (Splash == null ? "the game's splash damage method was not found" : "no hand-stone logic in the mission") + ")";
                Log.Warn(_tag + Note + ".");
                return;
            }

            var stone = FindPileStone(mission);
            var team = mission.PlayerTeam;
            var thrower = FirstSoldier(mission.PlayerEnemyTeam, false);
            var model = FirstSoldier(team, true);
            if (stone == null || team == null || thrower == null || model == null)
            {
                Note = "hand-stone test skipped (" + (stone == null ? "no stone pile with stones in this scene" : "no soldier to copy or to throw") + ")";
                Log.Info(_tag + Note + ".");
                return;
            }

            mission.GetFormationSpawnFrame(team, FormationClass.Infantry, true, out var spawn, out var facing, true);
            var centre = spawn.GetGroundVec3();
            var direction = facing.IsNonZero() ? facing.Normalized() : Vec2.Forward;
            if (!spawn.IsValid || !mission.IsPositionInsideBoundaries(centre.AsVec2))
            {
                Note = "hand-stone test skipped (no reinforcement point on the map for the player's side)";
                Log.Info(_tag + Note + ".");
                return;
            }

            for (var i = 0; i < Men; i++)
            {
                var angle = i * 2f * MathF.PI / Men;
                var at = centre + new Vec3(MathF.Cos(angle) * RingRadius, MathF.Sin(angle) * RingRadius, 0f);
                var data = new AgentBuildData(new SimpleAgentOrigin(model.Character))
                    .Team(team)
                    .Controller(AgentControllerType.AI)
                    .InitialPosition(in at)
                    .InitialDirection(in direction)
                    .ClothingColor1(team.Color)
                    .ClothingColor2(team.Color2)
                    .NoHorses(true);
                var agent = mission.SpawnAgent(data);
                if (agent != null) _men.Add(agent);
            }

            if (_men.Count < 2)
            {
                Note = "hand-stone test FAILED (its soldiers could not be built)";
                Log.Warn(_tag + Note + ".");
                FadeOutMen();
                return;
            }

            _target = _men[0];
            foreach (var man in _men)
                if (man != _target && man.Position.AsVec2.DistanceSquared(_target.Position.AsVec2) <= SplashRadius * SplashRadius) _inReach++;

            // The stone in the game's missile table, far above the battle.
            var up = new Vec3(0f, 0f, 1f);
            var down = new Vec3(0f, 0f, -1f);
            var missile = mission.AddCustomMissile(thrower, new MissionWeapon(stone, null, null, 1), centre + new Vec3(0f, 0f, LaunchHeight), up,
                new Mat3(new Vec3(1f, 0f, 0f), up, new Vec3(0f, -1f, 0f)), 1f, 1f, false, null);
            var head = _target.Position + new Vec3(0f, 0f, HeadHeight);
            var collision = AttackCollisionData.GetAttackCollisionDataForDebugPurpose(false, false, false, true, false, true, false, true, false, false,
                false, false, CombatCollisionResult.StrikeAgent, missile.Index, (int)StrikeType.Thrust, (int)DamageTypes.Blunt, 0, BoneBodyPartType.Head, 0,
                Agent.UsageDirection.AttackDown, 0, CombatHitResultFlags.NormalHit, 1f, 0f, 0f, 0f, StoneDamage, StoneSpeed, 0f, 0f, up, down, head,
                down * StoneSpeed, head + new Vec3(0f, 0f, 4f), Vec3.Zero, up);
            var blow = new Blow(thrower.Index) { GlobalPosition = head };
            _splashesBefore = logic.Splashes;
            _trimmedBefore = logic.Trimmed;
            _sparedBefore = logic.Spared;
            try
            {
                Splash.Invoke(mission, new object[] { collision, blow, _target, thrower, false });
            }
            catch (TargetInvocationException ex)
            {
                Note = "hand-stone test inconclusive (the game's splash damage threw " + (ex.InnerException?.GetType().Name ?? "an exception") + ": " +
                       (ex.InnerException?.Message ?? ex.Message) + ")";
                Log.Warn(_tag + Note + ".");
                FadeOutMen();
                return;
            }

            _checkAt = mission.CurrentTime + CheckMissionSeconds;
            Note = "hand-stone test not checked (the battle ended first)";
            Log.Info(_tag + "hand-stone test: " + _men.Count + " " + (model.Character.Name?.ToString() ?? "soldiers") + " in a ring at " +
                     Position(centre) + ", " + _inReach + " of the others within " + SplashRadius.ToString("0.0", CultureInfo.InvariantCulture) +
                     " m of the one under the stone; the game's splash damage called for a " + stone.Name + " (" + stone.StringId +
                     ") landing on his head, thrown by a " + (thrower.Character?.Name?.ToString() ?? "defender") + ".");
        }

        public void Tick(Mission mission)
        {
            if (_checkAt < 0f || mission.CurrentTime < _checkAt) return;
            _checkAt = -1f;
            var logic = HandStoneLogic.Current;
            if (logic == null || logic.Mission != mission)
            {
                Note = "hand-stone test inconclusive (the hand-stone logic was gone before the check)";
                Log.Info(_tag + Note + ".");
                return;
            }

            var hurt = 0;
            var down = 0;
            foreach (var man in _men)
            {
                if (man == null || man == _target) continue;
                if (!man.IsActive()) down++;
                else if (man.Health < man.HealthLimit - 0.01f) hurt++;
            }

            var splashes = logic.Splashes - _splashesBefore;
            var trimmed = logic.Trimmed - _trimmedBefore;
            var spared = logic.Spared - _sparedBefore;
            var cap = Settings.Int(K.SiegeHandStonesMaxHurt);
            var allowed = Math.Max(0, cap - 1);
            string verdict;
            if (splashes == 0) verdict = "FAILED (the hook saw no splash)";
            else if (_inReach > allowed && trimmed == 0) verdict = "FAILED (the splash was not cut)";
            else if (hurt + down > allowed) verdict = "FAILED (more men hurt than allowed)";
            else verdict = "PASS";
            Note = "hand stones " + verdict + " (the game's splash for a pile stone landing on one of " + Men + " men in a ring: " + _inReach +
                   " others in reach, " + spared + " spared by the cut, " + (hurt + down) + " hurt (" + down + " down); at most " +
                   allowed.ToString(CultureInfo.InvariantCulture) + " besides the man under the stone, " + cap.ToString(CultureInfo.InvariantCulture) +
                   " in all)";
            if (verdict.StartsWith("FAILED", StringComparison.Ordinal)) Log.Warn(_tag + Note + ".");
            else Log.Info(_tag + Note + ".");
            FadeOutMen();
        }

        private void FadeOutMen()
        {
            foreach (var man in _men)
            {
                try
                {
                    if (man != null && man.IsActive()) man.FadeOut(true, true);
                }
                catch (Exception ex)
                {
                    Log.Error("dev.autotest", ex, "removing the hand-stone test soldiers");
                    break;
                }
            }

            _men.Clear();
        }

        private static ItemObject FindPileStone(Mission mission)
        {
            var objects = MBObjectManager.Instance;
            if (objects == null) return null;
            foreach (var missionObject in mission.MissionObjects)
            {
                if (!(missionObject is StonePile pile) || string.IsNullOrEmpty(pile.GivenItemID)) continue;
                var given = objects.GetObject<ItemObject>(pile.GivenItemID);
                var weapon = given?.PrimaryWeapon;
                if (weapon != null && (weapon.WeaponFlags & WeaponFlags.Burning) == 0) return given;
            }

            return null;
        }

        private static Agent FirstSoldier(Team team, bool preferOnFoot)
        {
            if (team == null) return null;
            Agent found = null;
            foreach (var agent in team.ActiveAgents)
            {
                if (agent == null || !agent.IsHuman || !agent.IsActive() || agent.IsMainAgent || agent.IsHero || agent.Character == null) continue;
                if (found == null || (preferOnFoot && found.HasMount && !agent.HasMount)) found = agent;
                if (!preferOnFoot || !found.HasMount) break;
            }

            return found;
        }

        private static string Position(Vec3 at) =>
            at.x.ToString("0.0", CultureInfo.InvariantCulture) + ", " + at.y.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
