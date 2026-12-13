using System;
using System.Globalization;
using ScarcityAndSteel.Features.Coop;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Stray-spawn check of the battle smoke test (DECISIONS CO33). A few seconds into the fight one extra soldier for the
    /// player's side is sent to be built at the scene's corner, (0, 0), and only then given a formation: that is the place
    /// Coop's reserves get on the machine that takes a battle over (there from the side's unmade plan; here written into
    /// the build data, the one difference). The engine would move him to whatever walkable ground it finds, so the repair
    /// must have given him a place before he was built, and two mission seconds later he must stand on the map, inside
    /// the battle area. He is then taken out of the battle again (faded out, no casualty). He belongs to no party, so the
    /// campaign's battle records never count him.
    /// </summary>
    internal sealed class AutotestStray
    {
        private const float CheckMissionSeconds = 2f;

        private readonly string _tag;
        private Agent _agent;
        private float _checkAt = -1f;
        private bool _placedByRepair;

        public AutotestStray(string tag)
        {
            _tag = tag;
        }

        public string Note { get; private set; }

        public void Spawn(Mission mission)
        {
            var team = mission.PlayerTeam;
            if (team == null)
            {
                Note = "stray spawn skipped (no player team)";
                return;
            }

            if (mission.IsPositionInsideBoundaries(Vec2.Zero))
            {
                Note = "stray spawn skipped (the map's corner is inside the battle area here)";
                return;
            }

            Agent model = null;
            foreach (var agent in team.ActiveAgents)
            {
                if (agent == null || !agent.IsHuman || !agent.IsActive() || agent.IsMainAgent || agent.IsHero || agent.Character == null) continue;
                if (model == null || (model.HasMount && !agent.HasMount)) model = agent;
                if (!model.HasMount) break;
            }

            if (model == null)
            {
                Note = "stray spawn skipped (no soldier on the player's side to copy)";
                return;
            }

            var corner = Vec3.Zero;
            var direction = Vec2.Forward;
            var placedBefore = StraySpawnLogic.LastMoved;
            var data = new AgentBuildData(new SimpleAgentOrigin(model.Character))
                .Team(team)
                .Controller(AgentControllerType.AI)
                .InitialPosition(in corner)
                .InitialDirection(in direction)
                .ClothingColor1(team.Color)
                .ClothingColor2(team.Color2)
                .NoHorses(true);
            _agent = mission.SpawnAgent(data);
            _placedByRepair = StraySpawnLogic.LastMoved > placedBefore;
            var formation = team.GetFormation(model.Formation?.FormationIndex ?? FormationClass.Infantry);
            if (formation != null) _agent.Formation = formation;
            _checkAt = mission.CurrentTime + CheckMissionSeconds;
            Note = "stray spawn not checked (the battle ended first)";
            Log.Info(_tag + "stray-spawn test: a " + (model.Character.Name?.ToString() ?? "soldier") + " for the player's side sent to be built " +
                     "at the map's corner; " + (_placedByRepair ? "the repair gave him a place on the map" : "the repair did NOT act") + ", built at " +
                     Position(_agent.Position) + ".");
        }

        public void Tick(Mission mission)
        {
            if (_agent == null || _checkAt < 0f || mission.CurrentTime < _checkAt) return;
            _checkAt = -1f;
            var agent = _agent;
            _agent = null;
            if (!agent.IsActive())
            {
                Note = "stray spawn inconclusive (the soldier was gone before the check)";
                Log.Info(_tag + Note + ".");
                return;
            }

            var at = agent.Position;
            var atCorner = Math.Abs(at.x) <= 1f && Math.Abs(at.y) <= 1f;
            var inside = mission.IsPositionInsideBoundaries(at.AsVec2);
            Note = "stray spawn " + (_placedByRepair && !atCorner && inside ? "PASS" : "FAILED") + " (" +
                   (_placedByRepair ? "the repair placed the soldier sent to the corner; " : "the repair did NOT place the soldier sent to the corner; ") +
                   CheckMissionSeconds.ToString("0", CultureInfo.InvariantCulture) + " s later he stood at " + Position(at) + ", " +
                   (inside ? "inside" : "OUTSIDE") + " the battle area; " + StraySpawnLogic.LastMoved + " placed by the repair this battle)";
            if (Note.Contains("FAILED")) Log.Warn(_tag + Note + ".");
            else Log.Info(_tag + Note + ".");
            try
            {
                agent.FadeOut(true, true);
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "removing the stray-spawn test soldier");
            }
        }

        private static string Position(Vec3 at) =>
            at.x.ToString("0.0", CultureInfo.InvariantCulture) + ", " + at.y.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
