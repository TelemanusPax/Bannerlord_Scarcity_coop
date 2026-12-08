using System;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Counts what happens in a battle-smoke-test mission: agents built per side (including reinforcements), and men
    /// killed, knocked out (wounded) or routed per side, plus horses. Added only to the missions the battle smoke test
    /// starts itself; it changes nothing in the mission.
    /// </summary>
    internal sealed class AutotestBattleLogic : MissionLogic
    {
        public readonly SideStats Attackers = new SideStats();
        public readonly SideStats Defenders = new SideStats();

        public int Horses { get; private set; }

        public int HorsesKilled { get; private set; }

        /// <summary>The result the mission reported when the battle was decided, or null.</summary>
        public MissionResult Result { get; private set; }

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
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "counting a spawned agent");
            }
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
