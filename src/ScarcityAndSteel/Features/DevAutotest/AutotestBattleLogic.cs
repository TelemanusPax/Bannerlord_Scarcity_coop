using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Counts what happens in a battle-smoke-test mission: agents built per side (including reinforcements), and men
    /// killed, knocked out (wounded) or routed per side, plus horses. Added only to the missions the battle smoke test
    /// starts itself; it changes nothing in the mission. For the squad test it also counts what the watched men do: melee
    /// hits they make, javelins they throw, hits they take and changes of their alert state.
    /// </summary>
    internal sealed class AutotestBattleLogic : MissionLogic
    {
        public readonly SideStats Attackers = new SideStats();
        public readonly SideStats Defenders = new SideStats();

        public int Horses { get; private set; }

        public int HorsesKilled { get; private set; }

        /// <summary>The result the mission reported when the battle was decided, or null.</summary>
        public MissionResult Result { get; private set; }

        /// <summary>Agents the squad test follows.</summary>
        public readonly HashSet<Agent> Watched = new HashSet<Agent>();

        /// <summary>Changes of a watched agent's alert state the engine reported (at most 20).</summary>
        public readonly List<string> WatchedAlarmChanges = new List<string>();

        public int WatchedMeleeHits { get; private set; }

        public int WatchedThrows { get; private set; }

        public int WatchedHitsTaken { get; private set; }

        /// <summary>
        /// Soldiers who spawned with arrows, bolts or throwing weapons. Arrow logistics is gone (1.4.0, DECISIONS AT31),
        /// so every stack must be full, as in the base game; checked on the first tick after the spawn, once every
        /// logic's own spawn hook has run. The game loads each crossbow at spawn with a bolt from its quiver
        /// (MissionEquipment.CheckLoadedAmmos), so a loaded bolt counts as in the quiver.
        /// </summary>
        public int AmmoCarriers { get; private set; }

        /// <summary>Those of <see cref="AmmoCarriers"/> with a stack short of full, and the first of them.</summary>
        public int AmmoShort { get; private set; }

        public string AmmoShortExample { get; private set; }

        private readonly List<Agent> _ammoPending = new List<Agent>();

        public SideStats For(BattleSideEnum side) =>
            side == BattleSideEnum.Attacker ? Attackers : side == BattleSideEnum.Defender ? Defenders : null;

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            try
            {
                if (agent == null) return;
                if (agent.IsMount)
                {
                    Horses++;
                    return;
                }

                if (!agent.IsHuman) return;
                var side = For(agent.Team?.Side ?? BattleSideEnum.None);
                if (side != null) side.Spawned++;
                _ammoPending.Add(agent);
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "counting a spawned agent");
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (_ammoPending.Count == 0) return;
            try
            {
                foreach (var agent in _ammoPending) CheckAmmo(agent);
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "checking spawned soldiers' ammunition");
            }

            _ammoPending.Clear();
        }

        private void CheckAmmo(Agent agent)
        {
            if (agent == null || !agent.IsActive()) return;
            var equipment = agent.Equipment;
            if (equipment == null) return;
            // What the launchers hold: a loaded crossbow's bolt came out of its quiver.
            var loaded = new Dictionary<ItemObject, int>();
            for (var slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
            {
                var weapon = equipment[slot];
                if (weapon.IsEmpty) continue;
                var ammo = weapon.AmmoWeapon;
                if (ammo.IsEmpty || ammo.Item == null || ammo.Amount <= 0) continue;
                loaded.TryGetValue(ammo.Item, out var count);
                loaded[ammo.Item] = count + ammo.Amount;
            }

            var carries = false;
            string shortStack = null;
            for (var slot = EquipmentIndex.Weapon0; slot <= EquipmentIndex.Weapon3; slot++)
            {
                var weapon = equipment[slot];
                if (weapon.IsEmpty || !weapon.IsAnyConsumable()) continue;
                int max = weapon.ModifiedMaxAmount;
                if (max <= 0) continue;
                carries = true;
                int amount = weapon.Amount;
                if (amount < max && weapon.Item != null && loaded.TryGetValue(weapon.Item, out var inLauncher) && inLauncher > 0)
                {
                    var back = Math.Min(inLauncher, max - amount);
                    amount += back;
                    loaded[weapon.Item] = inLauncher - back;
                }

                if (amount < max && shortStack == null)
                    shortStack = (agent.Character?.StringId ?? "?") + " " + amount + "/" + max + " " + (weapon.Item?.StringId ?? "?");
            }

            if (!carries) return;
            AmmoCarriers++;
            if (shortStack == null) return;
            AmmoShort++;
            if (AmmoShortExample == null) AmmoShortExample = shortStack;
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            try
            {
                if (affectedAgent == null) return;
                if (affectedAgent.IsMount)
                {
                    if (agentState == AgentState.Killed) HorsesKilled++;
                    return;
                }

                if (!affectedAgent.IsHuman) return;
                var side = For(affectedAgent.Team?.Side ?? BattleSideEnum.None);
                if (side == null) return;
                switch (agentState)
                {
                    case AgentState.Killed:
                        side.Killed++;
                        break;
                    case AgentState.Unconscious:
                        side.Wounded++;
                        break;
                    case AgentState.Routed:
                        side.Routed++;
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "counting a removed agent");
            }
        }

        public override void OnMissionResultReady(MissionResult missionResult)
        {
            Result = missionResult;
        }

        public override void OnMeleeHit(Agent attacker, Agent victim, bool isCanceled, AttackCollisionData collisionData)
        {
            if (attacker != null && Watched.Count > 0 && Watched.Contains(attacker)) WatchedMeleeHits++;
        }

        public override void OnAgentShootMissile(Agent shooterAgent, EquipmentIndex weaponIndex, Vec3 position, Vec3 velocity, Mat3 orientation,
            bool hasRigidBody, int forcedMissileIndex)
        {
            if (shooterAgent != null && Watched.Count > 0 && Watched.Contains(shooterAgent)) WatchedThrows++;
        }

        public override void OnAgentHit(Agent affectedAgent, Agent affectorAgent, in MissionWeapon affectorWeapon, in Blow blow,
            in AttackCollisionData attackCollisionData)
        {
            if (affectedAgent != null && Watched.Count > 0 && Watched.Contains(affectedAgent)) WatchedHitsTaken++;
        }

        /// <summary>The alert state's name (3 is both Alarmed and AlarmStateMask in the game's enum).</summary>
        private static string AlarmName(Agent.AIStateFlag flag)
        {
            switch ((int)flag & (int)Agent.AIStateFlag.AlarmStateMask)
            {
                case 0:
                    return "None";
                case 1:
                    return "Cautious";
                case 2:
                    return "PatrollingCautious";
                default:
                    return "Alarmed";
            }
        }

        public override void OnAgentAlarmedStateChanged(Agent agent, Agent.AIStateFlag flag)
        {
            try
            {
                if (agent == null || Watched.Count == 0 || !Watched.Contains(agent) || WatchedAlarmChanges.Count >= 20) return;
                var time = Mission?.CurrentTime ?? 0f;
                WatchedAlarmChanges.Add((agent.Character?.StringId ?? "?") + " to " + AlarmName(flag) + " at " + time.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "noting an alert change");
            }
        }

        internal sealed class SideStats
        {
            public int Spawned;
            public int Killed;
            public int Wounded;
            public int Routed;

            public override string ToString() =>
                Spawned + " agents spawned; " + Killed + " killed, " + Wounded + " wounded, " + Routed + " routed";
        }
    }
}
