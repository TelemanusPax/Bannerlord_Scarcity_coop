using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Source.Missions.Handlers;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// Battle side of the siege defence, on every machine and for every agent (puppets included, so health bars and
    /// health-based decisions agree everywhere). In a siege assault (the walls, or the lord's hall after them) each
    /// regular defender is built with siege.defender.health_mult x his health limit and health. Defending heroes keep
    /// their health: theirs is written back to the campaign (vanilla when they leave the battle, Coop after every
    /// blow), so <see cref="SiegeDefenceDamageModel"/> divides the damage they take instead.
    /// Deterministic: the result depends only on the mission type, the agent's team and the settings in force.
    /// </summary>
    internal sealed class SiegeDefenceMissionLogic : MissionLogic
    {
        private static SiegeDefenceMissionLogic _current;
        private bool _lordsHall;
        private bool _announced;

        // Not OnBehaviorInitialize: the game calls that before it asks the modules for their behaviours, so a logic
        // added in OnMissionBehaviorInitialize never gets it. EarlyStart runs for every behaviour after that step.
        public override void EarlyStart()
        {
            base.EarlyStart();
            _current = this;
            try
            {
                // The lord's hall fight (single-player, and in co-op since Coop v0.1.9, whose controller is made from the
                // game's) runs without team AI, so Mission.IsSiegeBattle is false there: recognise it by its controller.
                _lordsHall = Mission.GetMissionBehavior<LordsHallFightMissionController>() != null;
            }
            catch (Exception ex)
            {
                Log.Error(SiegeDefenceFeature.FeatureId, ex, "mission start");
            }
        }

        public override void OnRemoveBehavior()
        {
            if (_current == this) _current = null;
            base.OnRemoveBehavior();
        }

        /// <summary>
        /// True while <paramref name="mission"/> is a siege assault: the walls, or the lord's hall after them. Not in the
        /// battles TAOM stages itself, whose defenders have the strength it gave them.
        /// </summary>
        internal static bool IsAssault(Mission mission)
        {
            if (mission == null || TaomBattles.Staged) return false;
            if (mission.IsSiegeBattle) return true;
            var current = _current;
            return current != null && current._lordsHall && current.Mission == mission;
        }

        /// <summary>The besieged side of the assault (mounts count with their rider), or None.</summary>
        internal static BattleSideEnum SideOf(Agent agent)
        {
            if (agent == null) return BattleSideEnum.None;
            if (agent.IsMount && agent.RiderAgent != null) agent = agent.RiderAgent;
            var team = agent.Team;
            return team == null ? BattleSideEnum.None : team.Side;
        }

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            try
            {
                if (agent == null || !agent.IsHuman || !Settings.On(K.SiegeDefence)) return;
                if (!IsAssault(Mission) || SideOf(agent) != BattleSideEnum.Defender) return;
                Announce();
                if (agent.IsHero) return;

                var mult = Settings.Double(K.SiegeDefenderHealthMult);
                if (SiegeBalance.Multiplier(mult) <= 1) return;
                // Raise the limit first: Health is clamped to HealthLimit.
                agent.BaseHealthLimit = SiegeBalance.ScaledHealth(agent.BaseHealthLimit, mult);
                agent.HealthLimit = SiegeBalance.ScaledHealth(agent.HealthLimit, mult);
                agent.Health = SiegeBalance.ScaledHealth(agent.Health, mult);
            }
            catch (Exception ex)
            {
                Log.Error(SiegeDefenceFeature.FeatureId, ex, "OnAgentBuild");
            }
        }

        private void Announce()
        {
            if (_announced) return;
            _announced = true;
            if (!NetworkRole.HasLocalPlayer || !Settings.On(K.SiegeDefenceNotify)) return;
            var health = SiegeBalance.Multiplier(Settings.Double(K.SiegeDefenderHealthMult));
            var damage = SiegeBalance.Multiplier(Settings.Double(K.SiegeDefenderDamageMult));
            if (health <= 1 && damage <= 1) return;
            InformationManager.DisplayMessage(new InformationMessage(
                "Siege assault: the defenders fight with " + Times(health) + " health and deal " + Times(damage) +
                " damage to the attackers.", Colors.Yellow));
        }

        internal static string Times(double value)
            => Math.Round(value, 2).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "x";
    }
}
