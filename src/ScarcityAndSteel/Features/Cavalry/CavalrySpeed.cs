using System;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Per-agent "ride at full speed" flags, indexed by Agent.Index. Written only by the cavalry mission logic on the
    /// main thread; read by <see cref="DesiredSpeedPatch"/> from the game's parallel AI update (single-byte reads and
    /// writes, so no locking is needed). Null outside a battle.
    /// </summary>
    internal static class CavalrySpeedFlags
    {
        private static volatile byte[] _flags;

        public static byte[] Current => _flags;

        public static void Begin() => _flags = new byte[2048];

        public static void End() => _flags = null;

        public static void Set(Agent agent, bool on)
        {
            var flags = _flags;
            if (flags == null || agent == null) return;
            var i = agent.Index;
            if (i < 0) return;
            if (i >= flags.Length)
            {
                if (!on) return;
                var grown = new byte[Math.Max(i + 1, flags.Length * 2)];
                Buffer.BlockCopy(flags, 0, grown, 0, flags.Length);
                _flags = flags = grown;
            }

            flags[i] = on ? (byte)1 : (byte)0;
        }

        public static bool IsSet(Agent agent)
        {
            var flags = _flags;
            if (flags == null || agent == null) return false;
            var i = agent.Index;
            return i >= 0 && i < flags.Length && flags[i] != 0;
        }
    }

    /// <summary>
    /// Full gallop and Follow Me speed: the game holds charging cavalry back to keep formation through
    /// HumanAIComponent.GetDesiredSpeedInFormation (a speed multiplier below 1 while the formations are far apart).
    /// For riders the cavalry logic has flagged, the postfix lifts that limit to 1 (full speed). The same method is
    /// used for the rider and for his horse (via the rider's component), so one flag on the rider covers both.
    /// Runs on worker threads: no settings reads, no allocations.
    /// </summary>
    [HarmonyPatch(typeof(HumanAIComponent), nameof(HumanAIComponent.GetDesiredSpeedInFormation))]
    internal static class DesiredSpeedPatch
    {
        private static readonly AccessTools.FieldRef<AgentComponent, Agent> AgentOf = AccessTools.FieldRefAccess<AgentComponent, Agent>("Agent");

        private static void Postfix(HumanAIComponent __instance, ref float __result)
        {
            try
            {
                if (__result >= 1f) return;
                var flags = CavalrySpeedFlags.Current;
                if (flags == null) return;
                var agent = AgentOf(__instance);
                if (agent == null) return;
                var i = agent.Index;
                if (i >= 0 && i < flags.Length && flags[i] != 0) __result = 1f;
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Speed, ex);
            }
        }
    }
}
