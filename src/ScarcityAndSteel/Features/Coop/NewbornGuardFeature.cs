using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// A horse or rider taken off the field while the other of the two isn't on screen yet (DECISIONS CO47). The engine
    /// keeps a new soldier hidden until his own body and his horse's are loaded, and looks at the horse's body without
    /// asking whether it is still there: a horse that is taken away in that moment crashes the game
    /// (TaleWorlds.Native.dll at 0x32978b, reading address 0xf8), the user's crash of 2026-12-29. Coop does that in full
    /// battles: at 2,000 soldiers and horses it holds new ones back, with the news of their deaths and of who left the
    /// field, and applies all of it in one step once there is room. Before such a removal the wait is ended for the one who
    /// stays, with the switch the game itself uses to hide troops during deployment. Nothing is held back or skipped, and
    /// Coop is not touched. Battle only, every machine; nothing is saved.
    /// </summary>
    public sealed class NewbornGuardFeature : Feature
    {
        internal const string FeatureId = "coop.newborn_guard";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CoopNewbornGuard;

        public override void OnMissionBehaviorInitialize(Mission mission) => mission.AddMissionBehavior(new NewbornGuardLogic());

        public override string Describe() => NewbornGuardLogic.LastSummary ?? "no battle yet";
    }

    [HarmonyPatch(typeof(Agent), nameof(Agent.FadeOut))]
    internal static class NewbornGuardPatch
    {
        private static void Prefix(Agent __instance) => NewbornGuardLogic.BeforeRemoval(__instance);
    }

    internal sealed class NewbornGuardLogic : MissionLogic
    {
        internal static string LastSummary;

        private static NewbornGuardLogic _current;

        /// <summary>Rider and horse as they were built, both ways. The engine still follows a dead rider to his horse.</summary>
        private readonly Dictionary<Agent, Agent> _partners = new Dictionary<Agent, Agent>();
        private bool _failed;
        private int _caught;
        private int _most;

        internal static void BeforeRemoval(Agent agent) => _current?.EndPartnersWait(agent);

        public override void AfterStart() => _current = this;

        public override void OnAgentBuild(Agent agent, Banner banner)
        {
            if (agent == null || !agent.IsHuman) return;
            _most = Math.Max(_most, Mission.AllAgents.Count);
            var horse = agent.MountAgent;
            if (horse == null) return;
            _partners[agent] = horse;
            _partners[horse] = agent;
        }

        /// <summary>After this the engine's side of a soldier is gone, so he must not be asked anything any more.</summary>
        public override void OnAgentDeleted(Agent affectedAgent)
        {
            if (affectedAgent == null || !_partners.TryGetValue(affectedAgent, out var partner)) return;
            _partners.Remove(affectedAgent);
            if (_partners.TryGetValue(partner, out var back) && back == affectedAgent) _partners.Remove(partner);
        }

        public override void OnRemoveBehavior()
        {
            if (_current == this)
            {
                _current = null;
                LastSummary = "last battle: " + _caught.ToString(CultureInfo.InvariantCulture) +
                              " horse(s) or rider(s) taken away before the other was on screen; most soldiers and horses at once " +
                              _most.ToString(CultureInfo.InvariantCulture);
                Log.Info("[" + NewbornGuardFeature.FeatureId + "] " + LastSummary + ".");
            }

            _partners.Clear();
            base.OnRemoveBehavior();
        }

        private void EndPartnersWait(Agent leaving)
        {
            if (_failed || leaving == null || !Settings.On(K.CoopNewbornGuard)) return;
            try
            {
                if (_partners.TryGetValue(leaving, out var partner)) EndWait(partner);
                var current = leaving.IsMount ? leaving.RiderAgent : leaving.MountAgent;
                if (current != null && current != partner) EndWait(current);
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(NewbornGuardFeature.FeatureId, ex, "removal");
            }
        }

        private void EndWait(Agent agent)
        {
            // Off: not waiting, or hidden on purpose during deployment.
            if (!agent.GetRenderCheckEnabled()) return;
            agent.SetRenderCheckEnabled(false);
            var visuals = agent.AgentVisuals;
            if (visuals == null || visuals.GetVisible()) return;
            visuals.SetVisible(true);
            _caught++;
        }
    }
}
