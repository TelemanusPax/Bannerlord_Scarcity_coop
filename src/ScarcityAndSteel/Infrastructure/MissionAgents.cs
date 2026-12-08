using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>
    /// Which agents this machine may steer. In single-player every AI agent has Controller == AI. In a Coop battle
    /// each agent is simulated by exactly one machine (the mission host runs NPC parties; a player's client runs that
    /// player's own troops). On every other machine the agent is a puppet with Controller == None whose movement and
    /// actions are replicated, so behaviour code must leave it alone.
    /// </summary>
    public static class MissionAgents
    {
        /// <summary>True if this machine runs the agent's AI (steer it: orders, movement, weapon choice).</summary>
        public static bool IsLocalAi(Agent agent)
        {
            return agent != null && agent.IsActive() && agent.Controller == AgentControllerType.AI;
        }

        /// <summary>True for the agent the local human is playing.</summary>
        public static bool IsLocalPlayer(Agent agent)
        {
            return agent != null && agent.IsActive() && agent.Controller == AgentControllerType.Player && agent == Agent.Main;
        }

        /// <summary>True for a replicated agent owned by another machine (Coop puppet).</summary>
        public static bool IsRemotePuppet(Agent agent)
        {
            return agent != null && NetworkRole.CoopActive && agent.Controller == AgentControllerType.None;
        }
    }
}
