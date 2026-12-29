using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_newborns (with -Battles, single-player): the crash of 2026-12-29 (DECISIONS CO47). During the fight
    /// horsemen are built, and they, their horses or both die or are taken off the field in the same step or a few steps
    /// later, the way Coop catches up on soldiers it held back. With the guard switched off
    /// (-Set 'coop.newborn_guard.enabled=false') the engine crashes at the first "horse removed in the same step".
    /// Not in here: taking one half of a living pair away. Coop doesn't do it, and the engine has another crash for it
    /// (a missile that hits the one who is left).
    /// </summary>
    internal sealed class AutotestNewborns : MissionLogic
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_newborns");

        private const int Total = 1500;
        private const int PerTick = 3;
        private const int Room = 1960;
        private const float StartSeconds = 8f;
        private const int KeptTicks = 180;

        private static readonly KeyValuePair<string, Action<AutotestNewborns, Agent, Agent>>[] Kinds =
        {
            Kind("rider killed, horse removed in the same step", (t, rider, horse) => { Kill(rider); Remove(horse, false); }),
            Kind("rider killed, horse removed one tick later", (t, rider, horse) => { Kill(rider); t.Later(1, () => Remove(horse, false)); }),
            Kind("rider killed, horse removed three ticks later", (t, rider, horse) => { Kill(rider); t.Later(3, () => Remove(horse, false)); }),
            Kind("rider killed, horse kept a while", (t, rider, horse) => { Kill(rider); t.Later(KeptTicks, () => Remove(horse, false)); }),
            Kind("rider and horse removed in the same step", (t, rider, horse) => Remove(rider, true)),
            Kind("rider and horse removed one tick later", (t, rider, horse) => t.Later(1, () => Remove(rider, true))),
            Kind("rider and horse killed in the same step", (t, rider, horse) => { Kill(rider); Kill(horse); }),
            Kind("horse killed in the same step, rider removed later", (t, rider, horse) => { Kill(horse); t.Later(KeptTicks, () => Remove(rider, true)); }),
        };

        private readonly List<KeyValuePair<int, Action>> _later = new List<KeyValuePair<int, Action>>();
        private List<CharacterObject> _riders;
        private float _startAt = -1f;
        private int _tick;
        private int _kind = -1;
        private int _built;
        private bool _done;

        public override void OnMissionTick(float dt)
        {
            if (_done) return;
            var mission = Mission;
            if (mission == null || mission.Mode != MissionMode.Battle || mission.PlayerTeam == null || !mission.PlayerTeam.ActiveAgents.Any()) return;
            try
            {
                if (_startAt < 0f) _startAt = mission.CurrentTime + StartSeconds;
                if (mission.CurrentTime < _startAt) return;
                if (_riders == null)
                {
                    _riders = CharacterObject.All.Where(c => !c.IsHero && c.Occupation == Occupation.Soldier && c.IsMounted && c.Equipment != null && c.Equipment.Horse.Item != null).ToList();
                    Log.Info("[autotest] newborns: " + _riders.Count + " kinds of horsemen; the guard is " +
                             (Settings.On(Core.Settings.K.CoopNewbornGuard) ? "on." : "OFF: the engine will crash."));
                }

                _tick++;
                for (var i = _later.Count - 1; i >= 0; i--)
                {
                    if (_later[i].Key > _tick) continue;
                    var act = _later[i].Value;
                    _later.RemoveAt(i);
                    act();
                }

                for (var i = 0; i < PerTick && _built < Total && mission.AllAgents.Count < Room; i++) Build(mission);
                if (_built < Total || _later.Count > 0) return;
                _done = true;
                Log.Info("[autotest] newborns: " + _built + " horsemen, " + Kinds.Length + " ways to go. PASS");
            }
            catch (Exception ex)
            {
                _done = true;
                Log.Error("dev.autotest", ex, "newborns");
            }
        }

        private static KeyValuePair<string, Action<AutotestNewborns, Agent, Agent>> Kind(string name, Action<AutotestNewborns, Agent, Agent> act) =>
            new KeyValuePair<string, Action<AutotestNewborns, Agent, Agent>>(name, act);

        private void Later(int ticks, Action act) => _later.Add(new KeyValuePair<int, Action>(_tick + ticks, act));

        private void Build(Mission mission)
        {
            var near = mission.PlayerTeam.ActiveAgents[MBRandom.RandomInt(mission.PlayerTeam.ActiveAgents.Count)];
            var troop = _riders[MBRandom.RandomInt(_riders.Count)];
            var at = near.Position;
            var direction = Vec2.Forward;
            var rider = mission.SpawnAgent(new AgentBuildData(new SimpleAgentOrigin(troop))
                .Team(mission.PlayerTeam)
                .Controller(AgentControllerType.None)
                .InitialPosition(in at)
                .InitialDirection(in direction)
                .Equipment(troop.Equipment.Clone(false))
                .ClothingColor1(mission.PlayerTeam.Color)
                .ClothingColor2(mission.PlayerTeam.Color2));
            rider.FadeIn();
            rider.SetIsAIPaused(false);
            var horse = rider.MountAgent;
            var kind = _built++ * Kinds.Length / Total;
            if (kind != _kind)
            {
                _kind = kind;
                Log.Info("[autotest] newborns: from number " + _built + ": " + Kinds[kind].Key + ".");
            }

            if (horse != null) Kinds[kind].Value(this, rider, horse);
            else Remove(rider, false);
        }

        private static void Remove(Agent agent, bool withHorse)
        {
            if (agent.IsActive()) agent.FadeOut(true, withHorse && agent.MountAgent != null && agent.MountAgent.IsActive());
        }

        private static void Kill(Agent agent)
        {
            var mission = agent.Mission;
            var killer = mission.PlayerEnemyTeam?.ActiveAgents.FirstOrDefault(a => a.IsHuman) ?? mission.PlayerTeam.ActiveAgents[0];
            var blow = new Blow(killer.Index) { InflictedDamage = (int)Math.Ceiling(agent.Health) + 1, VictimBodyPart = BoneBodyPartType.Chest };
            blow.WeaponRecord.AffectorWeaponSlotOrMissileIndex = -1;
            var collision = default(AttackCollisionData);
            agent.RegisterBlow(blow, in collision);
        }
    }
}
