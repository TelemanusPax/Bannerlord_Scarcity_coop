using System;
using System.Collections.Generic;
using System.Linq;
using RTSCamera.CommandSystem.Logic;
using RTSCamera.Logic;
using ScarcityAndSteel.Infrastructure;
using ScarcityAndSteel.Rts;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The RTS check (1.7.4, DECISIONS RT3), in the first field battle of a run with the built-in RTS camera on. The free
    /// camera is switched on and an order is given from it; then the player's character falls. The player must keep
    /// commanding every formation they commanded, from the free camera, until the battle ends: another troop of the team
    /// becomes the main agent under AI control, the formations stay under the player's command (not the AI's), and orders
    /// still reach them.
    /// </summary>
    internal sealed class AutotestRts
    {
        // Real seconds from the start of the fighting.
        private const double FreeCameraAt = 3;
        private const double OrderAt = 4.5;
        private const double FallAt = 7;

        /// <summary>Real seconds after the fall before the second check: the game must not take the command back later.</summary>
        private const double RecheckAfterFall = 8;

        private enum Phase
        {
            FreeCamera,
            Order,
            Fall,
            Recheck,
            Done
        }

        private readonly string _tag;
        private readonly DateTime _start = DateTime.UtcNow;
        private readonly List<string> _passed = new List<string>();
        private Phase _phase = Phase.FreeCamera;
        private DateTime _fellAt;
        private Agent _fallen;
        private List<Formation> _commanded = new List<Formation>();

        public AutotestRts(string tag)
        {
            _tag = tag;
        }

        /// <summary>The built-in RTS camera runs in this mission (its switch was on at start and its logic was added).</summary>
        public static bool Applies(Mission mission) =>
            RtsHost.CameraOn && RtsHost.Started && RTSCameraLogic.Instance != null && RTSCameraLogic.Instance.Mission == mission;

        /// <summary>The verdict: null until the check is over (or the battle ended first, see <see cref="Note"/>).</summary>
        public string Failure { get; private set; }

        /// <summary>One line for the battle summary.</summary>
        public string Note
        {
            get
            {
                if (Failure != null) return "RTS check FAILED: " + Failure + Passed();
                if (_phase == Phase.Done) return "RTS check passed" + Passed();
                return _phase <= Phase.Fall
                    ? "RTS check not run to the end (the battle ended before the player's character fell)" + Passed()
                    : "RTS check passed up to the fall; the battle ended before the second check" + Passed();
            }
        }

        private string Passed() => (_passed.Count == 0 ? string.Empty : ": " + string.Join("; ", _passed)) + Removals();

        /// <summary>DECISIONS RT8: how the RTS code met the agents removed so far this run, by their state then.</summary>
        private static string Removals()
        {
            var byState = RtsHost.RemovalsByState;
            var states = string.Join(", ", Enumerable.Range(0, byState.Length).Where(i => byState[i] > 0).Select(i => byState[i] + " " + (AgentState)i));
            return " (removals so far: " + (states.Length == 0 ? "none" : states) + "; outlines taken off bodies " + RtsHost.OutlineCallsMade + ", left alone " +
                   RtsHost.OutlineCallsSkipped + "; ground markers left alone " + RtsHost.MarkerCallsSkipped + ")";
        }

        public void Tick(Mission mission, DateTime now)
        {
            if (_phase == Phase.Done || Failure != null || mission.MissionEnded) return;
            try
            {
                var seconds = (now - _start).TotalSeconds;
                var camera = RTSCameraLogic.Instance?.SwitchFreeCameraLogic;
                if (camera == null)
                {
                    Fail("the RTS camera logic left the mission");
                    return;
                }

                switch (_phase)
                {
                    case Phase.FreeCamera when seconds >= FreeCameraAt:
                        if (!camera.IsSpectatorCamera) camera.SwitchCamera();
                        if (!camera.IsSpectatorCamera)
                        {
                            Fail("the free camera did not switch on");
                            return;
                        }

                        var command = RtsHost.CommandOn ? mission.GetMissionBehavior<CommandSystemLogic>() != null : (bool?)null;
                        if (command == false)
                        {
                            Fail("the command system is on but its logic is not in the mission");
                            return;
                        }

                        _passed.Add("free camera on" + (command == true ? ", command system in the mission" : string.Empty));
                        _phase = Phase.Order;
                        break;

                    case Phase.Order when seconds >= OrderAt:
                        _commanded = Commanded(mission.PlayerTeam);
                        if (_commanded.Count == 0)
                        {
                            Fail("the player commands no formation");
                            return;
                        }

                        var reached = OrderAdvance(mission.PlayerTeam, _commanded);
                        if (reached < _commanded.Count)
                        {
                            Fail("an Advance order from the free camera reached " + reached + " of " + _commanded.Count + " formation(s)");
                            return;
                        }

                        _passed.Add("an order from the free camera reached all " + reached + " formation(s)");
                        _phase = Phase.Fall;
                        break;

                    case Phase.Fall when seconds >= FallAt:
                        Fall(mission, camera);
                        break;

                    case Phase.Recheck when (now - _fellAt).TotalSeconds >= RecheckAfterFall:
                        var lost = _commanded.Where(f => f.CountOfUnits > 0 && f.IsAIControlled).ToList();
                        if (mission.MainAgent == null || !mission.MainAgent.IsActive())
                        {
                            Fail("no main agent " + RecheckAfterFall + " s after the fall");
                            return;
                        }

                        if (lost.Count > 0)
                        {
                            Fail(lost.Count + " formation(s) went to the AI within " + RecheckAfterFall + " s of the fall (" +
                                 string.Join(", ", lost.Select(f => f.FormationIndex.ToString())) + ")");
                            return;
                        }

                        _passed.Add("still commanding " + _commanded.Count(f => f.CountOfUnits > 0) + " formation(s) " + RecheckAfterFall +
                                    " s later, from the " + (camera.IsSpectatorCamera ? "free camera" : "troop's view"));
                        _phase = Phase.Done;
                        Log.Info(_tag + Note + ".");
                        break;
                }
            }
            catch (Exception ex)
            {
                Fail("exception " + ex.GetType().Name + ": " + ex.Message);
                Log.Error("dev.autotest", ex, "RTS check");
            }
        }

        private void Fall(Mission mission, RTSCamera.Logic.SubLogic.SwitchFreeCameraLogic camera)
        {
            var main = mission.MainAgent;
            if (main == null || !main.IsActive())
            {
                Fail("no player agent to fall");
                return;
            }

            var team = mission.PlayerTeam;
            _commanded = Commanded(team);
            _fallen = main;
            _fellAt = DateTime.UtcNow;
            // The test keeps the player agent invulnerable; the game's own kill cheat respects that, so make it mortal first.
            main.SetMortalityState(Agent.MortalityState.Mortal);
            mission.KillAgentCheat(main);
            if (main.IsActive())
            {
                Fail("the player's character did not fall (the kill was refused)");
                return;
            }

            var successor = mission.MainAgent;
            if (successor == null || successor == _fallen || !successor.IsActive())
            {
                Fail("no troop took the player's place after the fall (main agent " + (successor == null ? "none" : "inactive") + ")");
                return;
            }

            if (successor.Team != team)
            {
                Fail("the player's place went to a troop of another team");
                return;
            }

            if (!camera.IsSpectatorCamera)
            {
                Fail("the view did not go to the free camera after the fall");
                return;
            }

            if (team.PlayerOrderController.Owner != successor)
            {
                Fail("the order controller's owner is not the troop that took the player's place");
                return;
            }

            var lost = _commanded.Where(f => f.CountOfUnits > 0 && f.IsAIControlled).ToList();
            if (lost.Count > 0)
            {
                Fail(lost.Count + " formation(s) went to the AI at the fall");
                return;
            }

            var reached = OrderAdvance(team, _commanded);
            var alive = _commanded.Count(f => f.CountOfUnits > 0);
            if (reached < alive)
            {
                Fail("after the fall an order reached " + reached + " of " + alive + " formation(s)");
                return;
            }

            _passed.Add("character fell; a " + (successor.IsHero ? "hero" : "troop") + " of the player's team stands in under " +
                        successor.Controller + " control; free camera on; all " + alive + " formation(s) still the player's; an order after the fall reached them");
            _phase = Phase.Recheck;
        }

        /// <summary>The player's formations with men in them that the player (not the AI) commands.</summary>
        private static List<Formation> Commanded(Team team) =>
            team == null
                ? new List<Formation>()
                : team.FormationsIncludingEmpty.Where(f => f.CountOfUnits > 0 && !f.IsAIControlled).ToList();

        /// <summary>
        /// An Advance order through the player's order controller (what the order menu does), then Charge again so the
        /// battle goes on as the test fights it. Returns how many of the formations took the Advance order.
        /// </summary>
        private static int OrderAdvance(Team team, List<Formation> formations)
        {
            var orders = team.PlayerOrderController;
            var targets = formations.Where(f => f.CountOfUnits > 0).ToList();
            orders.ClearSelectedFormations();
            foreach (var formation in targets) orders.SelectFormation(formation);
            if (Mission.Current?.IsNavalBattle == true)
            {
                // Ships have orders of their own: Advance is "engage", Charge is for the men on deck. The player's own ship takes none, he steers it himself.
                orders.SetOrder(OrderType.Advance);
                var engaged = targets.Count(f => f == team.PlayerOrderController.Owner?.Formation || AutotestSea.ShipOrderOf(Mission.Current, f) == "Engage");
                orders.ClearSelectedFormations();
                return engaged;
            }

            orders.SetOrder(OrderType.Advance);
            var reached = targets.Count(f => f.GetReadonlyMovementOrderReference().OrderEnum == MovementOrder.MovementOrderEnum.Advance);
            orders.SetOrder(OrderType.Charge);
            orders.ClearSelectedFormations();
            return reached;
        }

        private void Fail(string reason)
        {
            Failure = reason;
            _phase = Phase.Done;
            Log.Warn(_tag + "RTS check FAILED: " + reason + ".");
        }
    }
}
