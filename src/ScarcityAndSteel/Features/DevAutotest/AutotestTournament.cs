using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using SandBox.Tournaments.MissionLogics;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Infrastructure;
using ScarcityAndSteel.Rts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_tournament (with -Join): the joined player enters the nearest tournament in Coop's own menus, joins each
    /// of their matches and watches the others. Each match of theirs is won at once (the other sides fall); a watched match
    /// ends when all sides but one have fallen. Whenever the player's character is not fighting (from the end of a match of
    /// theirs to the start of the next, and while watching), the game's View Character key ("`") is pressed again and again,
    /// as a player did when their game stopped a few seconds after a won match of a co-op tournament (2026-12-17; the same
    /// moment stopped it on 2026-12-15). What is thrown is logged where it is thrown (<see cref="AutotestExceptions"/>), so a
    /// crash leaves its stack in the log.
    /// </summary>
    internal static class AutotestTournament
    {
        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_tournament");

        private enum Step
        {
            Choosing,
            Arriving,
            SigningUp,
            Fighting,
            Leaving
        }

        private const string Preparation = "coop_tournament_preparation";
        private const string ViewType = "GameInterface.Services.Tournaments.UI.CoopTournamentMissionView";

        /// <summary>How long the player's match runs before the other sides fall, and a watched match before all but one do.</summary>
        private const double OwnMatchSeconds = 4;
        private const double WatchedMatchSeconds = 8;

        /// <summary>The longest the whole tournament may take.</summary>
        private const double TournamentLimitSeconds = 900;

        private static Step _step = Step.Choosing;
        private static Settlement _town;
        private static int _orders;
        private static int _clicked = -1;
        private static DateTime _missionSince;
        private static DateTime _matchSince;
        private static string _match;
        private static int _matches;
        private static int _ownMatches;
        private static int _won;
        private static int _choices;
        private static bool _ended;
        private static bool _leaving;
        private static bool _over;
        private static DateTime _leftAt;
        private static string _lastChoice;

        private static readonly AccessTools.FieldRef<TournamentFightMissionController, List<Agent>> TournamentAgents =
            AccessTools.FieldRefAccess<TournamentFightMissionController, List<Agent>>("_currentTournamentAgents");

        /// <summary>Every half second from the end of the join's first checks. True when this part is over.</summary>
        internal static bool Tick(Campaign campaign, MobileParty party)
        {
            var seconds = AutotestJoin.Seconds;
            var mission = Mission.Current;
            var menu = mission == null ? campaign.CurrentMenuContext?.GameMenu?.StringId : null;
            switch (_step)
            {
                case Step.Choosing:
                    var tournaments = campaign.TournamentManager;
                    _town = Settlement.All.Where(s => s.IsTown && s.SiegeEvent == null && tournaments?.GetTournamentGame(s.Town) != null &&
                                                      !FactionManager.IsAtWarAgainstFaction(s.MapFaction, party.MapFaction))
                        .OrderBy(s => s.GatePosition.DistanceSquared(party.Position)).FirstOrDefault();
                    if (_town == null)
                    {
                        AutotestJoin.Check("a town at peace has a tournament", false, "none has");
                        return true;
                    }

                    var moved = AutotestMove.Teleport(party, LooterRules.FindPointAround(_town.GatePosition, 3f, 1.5f), true);
                    if (moved != null)
                    {
                        AutotestJoin.Check("the party was moved beside " + _town.Name, false, moved);
                        return true;
                    }

                    Next(Step.Arriving, "the party goes to the tournament of " + _town.Name);
                    return false;

                case Step.Arriving:
                    if (seconds < 3) return false;
                    if (menu != null)
                    {
                        Next(Step.SigningUp, null);
                        return false;
                    }

                    if (seconds > 60)
                    {
                        AutotestJoin.Check("the party reached " + _town.Name, false, AutotestMove.Describe(party));
                        return true;
                    }

                    if (_orders == 0) AutotestJoin.SetSpeed(campaign, 1);
                    if (seconds < 10 * _orders) return false;
                    _orders++;
                    party.SetMoveGoToSettlement(_town, MobileParty.NavigationType.Default, false);
                    return false;

                case Step.SigningUp:
                    if (mission != null)
                    {
                        _missionSince = DateTime.UtcNow;
                        Next(Step.Fighting, "the tournament of " + _town.Name + " began (scene " + mission.SceneName + "); the View Character key is pressed whenever " +
                                            "the player's character is not fighting");
                        return false;
                    }

                    AutotestBreakIn.Note(campaign, menu);
                    if (seconds > 60)
                    {
                        AutotestJoin.Check("the tournament of " + _town.Name + " began", false, "at the menu " + (menu ?? "(none)"));
                        Next(Step.Leaving, null);
                        return false;
                    }

                    if (menu != null && (int)seconds / 2 != _clicked)
                    {
                        _clicked = (int)seconds / 2;
                        if (menu == Preparation) AutotestBreakIn.Click(campaign, "coop_tournament_start");
                        else if (AutotestPrizes.Clicks.TryGetValue(menu, out var option)) AutotestBreakIn.Click(campaign, option);
                    }

                    return false;

                case Step.Fighting:
                    if (mission == null)
                    {
                        AutotestViewKey.Active = false;
                        AutotestJoin.Check("the tournament ran to its end: " + _matches + " match(es), " + _ownMatches + " of them the player's (" + _won +
                                           " won), " + _choices + " choice(s) made, the View Character key pressed " + AutotestViewKey.Presses +
                                           " time(s) while the player's character was not fighting, and the game kept running", _ownMatches > 0 && AutotestViewKey.Presses > 0,
                            _ownMatches == 0 ? "the player fought no match" : "the key was never pressed");
                        // DECISIONS RT8: the fighters still standing when a match ends are faded out and leave no body.
                        if (RtsHost.Started && RtsHost.CameraOn && !RtsHost.Suppressed)
                        {
                            var byState = RtsHost.RemovalsByState;
                            var states = string.Join(", ", Enumerable.Range(0, byState.Length).Where(i => byState[i] > 0)
                                .Select(i => byState[i] + " " + (TaleWorlds.Core.AgentState)i));
                            var bodiless = byState.Sum() - byState[(int)TaleWorlds.Core.AgentState.Killed] - byState[(int)TaleWorlds.Core.AgentState.Unconscious];
                            AutotestJoin.Check("the RTS camera saw " + bodiless + " fighter(s) leave the arena without a body and asked the engine about none of them " +
                                               "(removals by state: " + (states.Length == 0 ? "none" : states) + "; outlines taken off " + RtsHost.OutlineCallsMade +
                                               ", left alone " + RtsHost.OutlineCallsSkipped + "; ground markers left alone " + RtsHost.MarkerCallsSkipped + ")",
                                bodiless > 0, "no fighter left without a body");
                        }
                        else
                            Log.Info("[autotest] tournament: the RTS camera is off in this game, so its part at the fighters' removal was not checked.");
                        Next(Step.Leaving, null);
                        return false;
                    }

                    Fight(mission);
                    if ((DateTime.UtcNow - _missionSince).TotalSeconds > TournamentLimitSeconds && !_leaving)
                    {
                        _leaving = true;
                        AutotestJoin.Check("the tournament ended within " + Number(TournamentLimitSeconds) + " s", false, "still in it at match " + (_match ?? "(none)") + "; leaving it");
                        Invoke(View(mission), "ExecuteLeave");
                    }

                    return false;

                default:
                    AutotestBreakIn.Note(campaign, menu);
                    if (menu == null && mission == null && party.CurrentSettlement == null)
                    {
                        AutotestJoin.Check("the party left " + _town.Name + " after the tournament", true, null);
                        return true;
                    }

                    if (seconds > 60)
                    {
                        AutotestJoin.Check("the party left " + _town.Name, false, "it is at the menu " + (menu ?? "(none)"));
                        return true;
                    }

                    if (mission == null) AutotestJoin.LeaveMenu(campaign);
                    return false;
            }
        }

        /// <summary>One half-second of the tournament's mission: Coop's choices, the matches, the key.</summary>
        private static void Fight(Mission mission)
        {
            var main = Agent.Main;
            var fighters = Fighters(mission);
            var inMatch = main != null && main.IsActive() && fighters.Contains(main);
            var enemies = inMatch ? fighters.Where(a => a.Team != main.Team).ToList() : new List<Agent>();
            var fighting = enemies.Count > 0;
            AutotestViewKey.Active = !fighting;

            var viewModel = View(mission);
            if (viewModel != null)
            {
                var choice = Get(viewModel, "CanJoin") ? "ExecuteJoin" : Get(viewModel, "CanWatch") ? "ExecuteWatch" : null;
                if (choice != null)
                {
                    var key = choice + "@" + _match;
                    if (key != _lastChoice)
                    {
                        _lastChoice = key;
                        _choices++;
                        Log.Info("[autotest] tournament: " + (choice == "ExecuteJoin" ? "joins" : "watches") + " the next match (" + Describe(mission, fighters) + ").");
                    }

                    Invoke(viewModel, choice);
                }
            }

            var behavior = mission.GetMissionBehavior<TournamentBehavior>();
            var rounds = behavior?.Rounds;
            // Over once every match of the last round has finished. Coop's screen then waits for the player to leave, as a
            // player does with its Leave button.
            var last = rounds == null || rounds.Length == 0 ? null : rounds[rounds.Length - 1];
            if (last?.Matches != null && last.Matches.Length > 0 && last.Matches.All(m => m != null && m.State == TournamentMatch.MatchState.Finished))
            {
                if (!_over)
                {
                    _over = true;
                    Log.Info("[autotest] tournament: the final is over (" + Describe(mission, fighters) + "); the player leaves with Coop's Leave button.");
                }

                if ((DateTime.UtcNow - _leftAt).TotalSeconds > 5)
                {
                    _leftAt = DateTime.UtcNow;
                    Invoke(viewModel, "ExecuteLeave");
                }

                return;
            }

            var round = behavior?.CurrentRoundIndex ?? -1;
            if (rounds == null || round < 0 || round >= rounds.Length || rounds[round] == null) return;
            var match = rounds[round].Matches.FirstOrDefault(m => m != null && m.State == TournamentMatch.MatchState.Started);
            if (match == null) return;
            var id = (round + 1) + "." + (Array.IndexOf(rounds[round].Matches, match) + 1);
            if (id != _match)
            {
                _match = id;
                _matchSince = DateTime.UtcNow;
                _matches++;
                _ended = false;
                var own = match.Participants.Any(p => p.Character == CharacterObject.PlayerCharacter);
                if (own) _ownMatches++;
                Log.Info("[autotest] tournament: match " + id + " started, " + (own ? "the player's" : "watched") + " (" + Describe(mission, fighters) + ").");
            }

            if (_ended) return;
            var since = (DateTime.UtcNow - _matchSince).TotalSeconds;
            if (fighting && since > OwnMatchSeconds)
            {
                foreach (var enemy in enemies) mission.KillAgentCheat(enemy);
                _ended = true;
                _won++;
                Log.Info("[autotest] tournament: match " + id + " won; " + enemies.Count + " opponent(s) fell; the View Character key is pressed from now on.");
                return;
            }

            var teams = fighters.GroupBy(a => a.Team).ToList();
            if (!inMatch && teams.Count > 1 && since > WatchedMatchSeconds)
            {
                var fallen = teams.Skip(1).SelectMany(t => t).ToList();
                foreach (var agent in fallen) mission.KillAgentCheat(agent);
                _ended = true;
                Log.Info("[autotest] tournament: watched match " + id + " ended; " + fallen.Count + " fell.");
            }
        }

        /// <summary>The match's fighters still standing. The arena's crowd are agents too, on no team of the match.</summary>
        private static List<Agent> Fighters(Mission mission)
        {
            var controller = mission.GetMissionBehavior<TournamentFightMissionController>();
            var agents = controller == null ? null : TournamentAgents(controller);
            return agents == null ? new List<Agent>() : agents.Where(a => a != null && a.IsActive() && a.Team != null && a.Team.IsValid).ToList();
        }

        private static string Describe(Mission mission, List<Agent> fighters)
        {
            var main = Agent.Main;
            return "player's character " + (main == null ? "none" : !main.IsActive() ? "out" : fighters.Contains(main) ? "in the match" : "not in the match") + ", " +
                   fighters.Count + " fighter(s) standing, mode " + mission.Mode + ", key pressed " + AutotestViewKey.Presses + " time(s)";
        }

        /// <summary>Coop's tournament screen (CoopTournamentVM), or null.</summary>
        private static object View(Mission mission)
        {
            var view = mission.MissionBehaviors.FirstOrDefault(b => b.GetType().FullName == ViewType);
            return view == null ? null : AccessTools.Field(view.GetType(), "dataSource")?.GetValue(view);
        }

        private static bool Get(object target, string property)
        {
            try
            {
                return AccessTools.Property(target.GetType(), property)?.GetValue(target) is bool value && value;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Invoke(object target, string method)
        {
            if (target == null) return;
            try
            {
                AccessTools.Method(target.GetType(), method)?.Invoke(target, null);
            }
            catch (Exception ex)
            {
                Log.Warn("[autotest] tournament: " + method + " failed: " + (ex.InnerException ?? ex).Message);
            }
        }

        private static void Next(Step step, string what)
        {
            _step = step;
            AutotestJoin.Begin(what);
        }

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The game's View Character key ("`", CombatHotKeyCategory 25) pressed and let go every <see cref="HalfPeriodMs"/>
    /// milliseconds while <see cref="Active"/>, for every reader of the key (the camera, the main agent's controller), the
    /// way a player hammering the key looks to the game. Test runs with /sns_autotest_tournament only.
    /// </summary>
    internal static class AutotestViewKey
    {
        private const int ViewCharacter = 25;
        private const int HalfPeriodMs = 120;

        private static readonly DateTime Since = DateTime.UtcNow;
        private static int _frame = -1;
        private static bool _down;
        private static bool _wasDown;

        internal static volatile bool Active;

        internal static int Presses { get; private set; }

        internal static void Prepare(Harmony harmony)
        {
            if (!AutotestTournament.Requested) return;
            var patches = new Dictionary<string, string>
            {
                { "IsGameKeyDown", nameof(Down) },
                { "IsGameKeyDownImmediate", nameof(Down) },
                { "IsGameKeyPressed", nameof(Pressed) },
                { "IsGameKeyReleased", nameof(Released) }
            };
            foreach (var patch in patches)
            {
                var target = AccessTools.Method(typeof(InputContext), patch.Key, new[] { typeof(int) });
                if (target == null)
                {
                    Log.Warn("[autotest] tournament: InputContext." + patch.Key + "(int) not found; that reader of the key is not pressed.");
                    continue;
                }

                harmony.Patch(target, prefix: new HarmonyMethod(AccessTools.Method(typeof(AutotestViewKey), patch.Value)));
            }
        }

        private static void Update()
        {
            var frame = TaleWorlds.Engine.Utilities.EngineFrameNo;
            if (frame == _frame) return;
            _frame = frame;
            _wasDown = _down;
            _down = Active && (int)((DateTime.UtcNow - Since).TotalMilliseconds / HalfPeriodMs) % 2 == 0;
            if (_down && !_wasDown) Presses++;
        }

        private static bool Down(int gameKey, ref bool __result)
        {
            if (gameKey != ViewCharacter || !Active) return true;
            Update();
            __result = _down;
            return false;
        }

        private static bool Pressed(int gameKey, ref bool __result)
        {
            if (gameKey != ViewCharacter || !Active) return true;
            Update();
            __result = _down && !_wasDown;
            return false;
        }

        private static bool Released(int gameKey, ref bool __result)
        {
            if (gameKey != ViewCharacter || !Active) return true;
            Update();
            __result = !_down && _wasDown;
            return false;
        }
    }
}
