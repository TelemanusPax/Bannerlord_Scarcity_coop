using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Developer soak test, inert unless the game is started with the command-line flag /sns_autotest
    /// (optionally /sns_autotest_days:N, default 30). It starts a fresh sandbox campaign, steps through character
    /// creation with default choices, keeps the player's party out of fights, runs the campaign at fast-forward for N
    /// in-game days, logs a daily summary and a final verdict to the Scarcity & Steel log, and quits the game.
    /// With /sns_autotest_battles:N (default 0) it first runs N real field battles (<see cref="AutotestBattles"/>);
    /// with /sns_autotest_squad as well, each of them is the squad test (<see cref="AutotestSquad"/>). With
    /// /sns_autotest_sieges:N (default 0) N siege assaults follow them (<see cref="AutotestSiege"/>).
    /// With /sns_autotest_load:NAME it loads the save NAME (a copy the script makes of a real campaign) instead of starting
    /// a new campaign, to check that an ongoing campaign carries on under this build. With /sns_autotest_capture it checks
    /// who gets a castle that a mercenary player takes (<see cref="AutotestCapture"/>), and with /sns_autotest_chase whether
    /// lords run from a much larger army (<see cref="AutotestChase"/>); with /sns_autotest_recruit whether lords recruit in a
    /// player's fiefs only while the player lets them (<see cref="AutotestRecruit"/>), and with /sns_autotest_victory whether
    /// a battle fought by players gives its skill XP on a Coop server (<see cref="AutotestVictory"/>). With
    /// /sns_autotest_leaks a single-player run ends in the main menu, where nothing of the campaign may be left in the
    /// mod's memory (<see cref="AutotestLeaks"/>). With /sns_autotest_join the game joins a test server on this PC as a
    /// co-op player (<see cref="AutotestJoin"/>), which runs with /sns_autotest_serve (<see cref="AutotestServe"/>). With
    /// /sns_autotest_world it writes down what world it is in (<see cref="AutotestWorld"/>), and with /sns_autotest_makesave
    /// it ends by saving the campaign (<see cref="AutotestMakeSave"/>). /sns_autotest_sample writes down whose code the map's
    /// time goes to (<see cref="AutotestSampler"/>), and /sns_autotest_speed:N sets the speed of fast-forward (<see cref="AutotestPace"/>).
    /// No other run saves. In a Coop server process it only observes (Coop creates the campaign, no battles) and quits after
    /// N days.
    /// </summary>
    public sealed class AutotestFeature : Feature
    {
        private const float StepInterval = 0.4f;
        /// <summary>Real minutes a run may take, without its battles (/sns_autotest_minutes; the script passes a longer -TimeoutMinutes on).</summary>
        private static readonly double MaxRealMinutes = DevFlags.Int("/sns_autotest_minutes:", 60);

        /// <summary>Extra real minutes the whole run may take for each requested battle.</summary>
        private const double MinutesPerBattle = 12;

        internal static readonly bool IsActive = HasFlag("/sns_autotest");
        private static readonly int TargetDays = ReadIntArg("/sns_autotest_days:", 30);
        private static readonly int TargetBattles = ReadIntArg("/sns_autotest_battles:", 0);
        private static readonly int TargetSieges = ReadIntArg("/sns_autotest_sieges:", 0);
        internal static readonly bool UiShotsRequested = HasFlag("/sns_autotest_ui");
        private static readonly bool SquadRequested = HasFlag("/sns_autotest_squad");
        private static readonly string LoadSaveName = ReadStringArg("/sns_autotest_load:");

        /// <summary>The run loaded an existing save (/sns_autotest_load) instead of starting a new campaign.</summary>
        internal static bool LoadedSave => IsActive && LoadSaveName != null;

        /// <summary>Multiplies every time limit (/sns_autotest_patience), for a first start that builds shaders for an hour.</summary>
        internal static readonly int Patience = Math.Max(1, ReadIntArg("/sns_autotest_patience:", 1));

        private static double MaxRunMinutes => Patience * (MaxRealMinutes + (TargetBattles + TargetSieges) * MinutesPerBattle);

        private AutotestBattles _ownBattles;
        private AutotestBattles _battles => _ownBattles ?? AutotestJoin.Battles;
        private string _battlesSkipped;
        private bool _startLogged;
        private Phase _phase = Phase.WaitForMenu;
        private float _cooldown;
        private float _phaseSeconds;
        private DateTime _startedUtc;
        private double _startDay = -1;
        private double _daysRun;
        private int _lastLoggedDay = -1;
        private int _creationSteps;
        private int _inquiriesClosed;
        private int _escapeMenusClosed;
        private double _lastProgressDay = -1;
        private DateTime _lastProgressUtc;
        private bool _stallReported;
        private bool _mapEscapeLogged;
        private bool _battleEscapeLogged;
        private bool _watchingFiefs;
        private int _fiefChanges;
        private int _fiefCaptures;
        private int _fiefRebellions;
        private bool _watchingFlows;
        private int _mapEventsEnded;
        private int _mapEventsYesterday;
        private int _killed;
        private int _prisonersSold;
        private int _deserted;
        private int _recruited;
        private bool _watchingRealms;
        private int _warsDeclared;
        private int _peacesMade;
        private int _unrestStarted;
        private int _villagesLooted;
        private AutotestUiShots _ui;
        private AutotestUiShots _menuUi;
        private bool _battlesConsidered;

        /// <summary>Campaign time standing still this long (real seconds) is reported once in the log.</summary>
        private const double StallReportSeconds = 120;

        /// <summary>Campaign time standing still this long (real seconds) ends the run as a failure.</summary>
        private const double StallFailSeconds = 600;

        private enum Phase
        {
            WaitForMenu,
            StartingGame,
            Battles,
            Running,
            Leaving,
            Done
        }

        public override string Id => "dev.autotest";

        public override string Describe() =>
            IsActive ? "soak test active, phase " + _phase + (_battles != null ? ", battles " + _battles.Summary : string.Empty) : null;

        /// <summary>The chase check sets the pace of its own army; no other run has this model.</summary>
        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            if (AutotestChase.Requested) starter.AddModel(new ChaseSpeedModel());
        }

        /// <summary>Adds the battle statistics logic to the missions the battle smoke test opens (and to no other).</summary>
        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            if (!IsActive || _battles == null) return;
            try
            {
                _battles.OnMissionBehaviorInitialize(mission);
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "adding the battle statistics logic");
            }
        }

        public override void OnApplicationTick(float dt)
        {
            if (!IsActive || _phase == Phase.Done) return;
            if (_startedUtc == default) _startedUtc = DateTime.UtcNow;
            AutotestPace.Frame();
            AutotestSampler.Frame();
            AutotestLegends.Tick();
            AutotestAshen.Tick();
            _phaseSeconds += dt;
            if (_phase == Phase.Running && _startDay >= 0)
            {
                AutotestChase.Tick();
                AutotestServerClose.Tick();
                AutotestServerMenu.Tick(dt);
            }

            _cooldown -= dt;
            if (_cooldown > 0) return;
            _cooldown = StepInterval;
            AutotestPopups.AnswerMapEvent();

            if ((DateTime.UtcNow - _startedUtc).TotalMinutes > MaxRunMinutes)
            {
                Finish("TIMEOUT after " + MaxRunMinutes + " real minutes in phase " + _phase);
                return;
            }

            var state = GameStateManager.Current?.ActiveState;
            switch (_phase)
            {
                case Phase.WaitForMenu:
                    if (NetworkRole.IsCoopServer)
                    {
                        Enter(Phase.Running, "Coop server: waiting for Coop to create the campaign");
                    }
                    else if (state is InitialState && _saveBlockFailed)
                    {
                        Finish("save blocking failed; not starting a campaign");
                    }
                    else if (state is InitialState && _phaseSeconds > 3 && AutotestJoin.Requested)
                    {
                        Enter(Phase.StartingGame, "joining the test server as a player");
                        var problem = AutotestJoin.Start();
                        if (problem != null) Finish(problem);
                    }
                    else if (state is InitialState && UiShotsRequested && !(_menuUi?.IsDone ?? false))
                    {
                        if (_menuUi == null) _menuUi = AutotestUiShots.OfMenu(System.IO.Path.GetDirectoryName(Log.FilePath));
                        _menuUi.Tick();
                    }
                    else if (state is InitialState && _phaseSeconds > 3 && LoadSaveName != null)
                    {
                        AutotestLeaks.AtMenu();
                        Enter(Phase.StartingGame, "loading the save " + LoadSaveName);
                        LoadSave(LoadSaveName);
                    }
                    else if (state is InitialState && _phaseSeconds > 3)
                    {
                        AutotestLeaks.AtMenu();
                        Enter(Phase.StartingGame, "starting a new " + (AutotestStory.Requested ? "story" : "sandbox") + " campaign");
                        if (AutotestStory.Requested) AutotestStory.Start();
                        else MBGameManager.StartNewGame(new SandBox.SandBoxGameManager(
                            () => new Campaign(CampaignGameMode.Campaign, new TaleWorlds.CampaignSystem.AdvancedStartOptions.AdvancedStartOptionsData())));
                    }

                    break;

                case Phase.StartingGame:
                    if (state is VideoPlaybackState video)
                    {
                        Log.Info("[autotest] skipping video " + video.VideoPath);
                        video.OnVideoFinished();
                    }
                    else if (state is CharacterCreationState creation && _phaseSeconds > 2)
                    {
                        StepCharacterCreation(creation);
                    }
                    else if (state is TaleWorlds.CampaignSystem.GameState.MapState && Campaign.Current != null)
                    {
                        Enter(Phase.Running, "campaign is on the map");
                    }
                    else if (AutotestJoin.Requested && state is InitialState && _phaseSeconds > 20 && AutotestJoin.SessionEnded())
                    {
                        if (AutotestJoin.Attempts >= AutotestJoin.MostAttempts)
                        {
                            Finish("Coop ended the player's session before the campaign arrived, " + AutotestJoin.Attempts + " times");
                            break;
                        }

                        if (InformationManager.IsAnyInquiryActive()) InformationManager.HideInquiry();
                        Enter(Phase.StartingGame, "Coop ended the player's session before the campaign arrived (its reason is in the pop-up above); joining again, attempt " +
                                                  (AutotestJoin.Attempts + 1) + " of " + AutotestJoin.MostAttempts);
                        var again = AutotestJoin.Start();
                        if (again != null) Finish(again);
                        break;
                    }

                    if (_phase == Phase.StartingGame && _phaseSeconds > Patience * (AutotestJoin.Requested ? AutotestJoin.JoinLimitSeconds : 600))
                        Finish("STUCK starting the campaign (state " + state?.GetType().Name + ")");
                    break;

                case Phase.Battles:
                    TickBattles(state);
                    break;

                case Phase.Running when AutotestJoin.Requested:
                    CloseInterruptions();
                    if (!AutotestJoin.Tick(state, TargetDays)) break;
                    LogSnapshot("end");
                    AutotestAdditions.LogStanding("end");
                    LogStatus();
                    Log.Info("[autotest] " + AutotestJoin.Summary + ".");
                    Finish(null);
                    break;

                case Phase.Running:
                    TickRunning(state);
                    break;

                case Phase.Leaving:
                    if (state is InitialState && Campaign.Current == null && _phaseSeconds > 5)
                    {
                        AutotestLeaks.Check();
                        Finish(null);
                    }
                    else if (_phaseSeconds > 300)
                    {
                        Finish("STUCK leaving the campaign (state " + state?.GetType().Name + ")");
                    }

                    break;
            }
        }

        /// <summary>
        /// Loads a save the way the game's load screen does once the player has confirmed (SandBoxSaveHelper's
        /// LoadGameAction), without its module and version prompts: the save is a copy of a campaign made with an earlier
        /// version of this mod, which is what the run checks.
        /// </summary>
        private void LoadSave(string name)
        {
            try
            {
                var result = MBSaveLoad.LoadSaveGameData(name);
                if (result == null || !result.Successful)
                {
                    var errors = result?.Errors == null ? "no result" : string.Join("; ", result.Errors.Select(e => e?.ToString()));
                    Finish("could not load the save " + name + ": " + errors);
                    return;
                }

                var meta = result.MetaData;
                string Read(string key) => meta != null && meta.TryGetValue(key, out var v) ? v : "?";
                Log.Info("[autotest] loading the save " + name + ": made with Scarcity & Steel " + Read("Module_ScarcityAndSteel") + ", Coop " +
                         Read("Module_Coop") + ", game " + Read("ApplicationVersion") + ", day " + Read("DayLong") + ", modules " + Read("Modules") + ".");
                MBGameManager.StartNewGame(new SandBox.SandBoxGameManager(result));
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "loading the save " + name);
                Finish("could not load the save " + name + ": " + ex.Message);
            }
        }

        /// <summary>Hands over to the battle smoke test when battles were requested; false when there are none to run.</summary>
        private bool StartBattles()
        {
            if (TargetBattles + TargetSieges <= 0) return false;
            if (NetworkRole.CoopActive)
            {
                _battlesSkipped = "Coop " + NetworkRole.Name + " process";
                Log.Info("[autotest] battles skipped: this is a " + _battlesSkipped + " (Coop only observes).");
                return false;
            }

            Enter(Phase.Battles, "running " + TargetBattles + " field battle(s)" + (TargetSieges > 0 ? " and " + TargetSieges + " siege assault(s)" : string.Empty) +
                                 " before the day soak");
            _ownBattles = new AutotestBattles(TargetBattles, TargetSieges, SquadRequested);
            return true;
        }

        private void TickBattles(GameState state)
        {
            CloseInterruptions();
            _battles.Tick(state);
            if (_battles.Fatal != null)
            {
                Finish("battle smoke test: " + _battles.Fatal);
                return;
            }

            if (_battles.IsDone) Enter(Phase.Running, "battles done (" + _battles.Summary + "); continuing with the day soak");
        }

        private void StepCharacterCreation(CharacterCreationState creation)
        {
            var manager = creation.CharacterCreationManager;
            var stage = manager?.CurrentStage;
            if (stage == null) return;
            if (++_creationSteps > 300)
            {
                Finish("STUCK in character creation at " + stage.GetType().Name);
                return;
            }

            if (AutotestStory.Requested && _creationSteps == 1) AutotestStory.SkipTutorialMission();
            var content = manager.CharacterCreationContent;
            switch (stage)
            {
                case CharacterCreationCultureStage _:
                    var cultures = content.GetCultures().ToList();
                    var culture = cultures.FirstOrDefault(c => c.StringId == "empire") ?? cultures.FirstOrDefault();
                    if (culture == null) return;
                    content.SetSelectedCulture(culture, manager);
                    Log.Info("[autotest] culture " + culture.StringId);
                    manager.NextStage();
                    break;
                case CharacterCreationNarrativeStage _:
                    var option = manager.GetSuitableNarrativeMenuOptions()?.FirstOrDefault();
                    if (option != null) manager.OnNarrativeMenuOptionSelected(option);
                    if (!manager.TrySwitchToNextMenu()) manager.NextStage();
                    break;
                case CharacterCreationClanNamingStage _:
                    content.SetMainCharacterName("Autotest");
                    manager.NextStage();
                    break;
                default:
                    manager.NextStage();
                    break;
            }
        }

        private void TickRunning(GameState state)
        {
            var campaign = Campaign.Current;
            // A UI shot step can have the party screen, a market's trade screen or the Clan screen open: the game's
            // PartyState, InventoryState or ClanState sits on top of the map.
            if (campaign != null && _startLogged && !_battlesConsidered && AutotestAdditions.Requested && !(state is TaleWorlds.CampaignSystem.GameState.MapState) && (_ui == null || _ui.IsDone))
            {
                AutotestAdditions.Tick();
                return;
            }

            if (campaign != null && _ui != null && !_ui.IsDone &&
                (state is TaleWorlds.CampaignSystem.GameState.PartyState || state is TaleWorlds.CampaignSystem.GameState.InventoryState ||
                 state is TaleWorlds.CampaignSystem.GameState.ClanState))
            {
                _ui.Tick();
                _lastProgressUtc = DateTime.UtcNow;
                return;
            }

            if (campaign == null || !(state is TaleWorlds.CampaignSystem.GameState.MapState))
            {
                if (_startDay >= 0 && _phaseSeconds > 900 * Patience) Finish("STUCK outside the map (state " + state?.GetType().Name + ")");
                // A Coop server waits here for Coop to create or load the campaign; a save that fails to load leaves it at the menu.
                else if (_startDay < 0 && campaign == null && _phaseSeconds > 600 * Patience) Finish("STUCK: no campaign after " + 10 * Patience + " minutes (state " + state?.GetType().Name + ")");
                return;
            }

            if (_startDay < 0)
            {
                if (!_startLogged)
                {
                    _startLogged = true;
                    if (AutotestStory.Requested) AutotestStory.EndTutorial();
                    if (MobileParty.MainParty != null && !NetworkRole.IsCoopServer)
                        MobileParty.MainParty.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow(TargetDays + 60));
                    WatchFiefOwners();
                    LogSnapshot("start");
                    if (NetworkRole.IsCoopServer) Log.Info("[autotest] " + AutotestServerMenu.Standing());
                    AutotestRealms.LogTable();
                    AutotestWorld.Report();
                    AutotestRetiredAmmo.CheckAtStart();
                    AutotestTournamentDuel.Check();
                    AutotestSaveCheck.Run("start");
                    AutotestAdditions.LogStanding("start");
                    AutotestCapture.LogCaptures("start");
                    if (UiShotsRequested && !NetworkRole.IsCoopServer)
                        _ui = new AutotestUiShots(System.IO.Path.GetDirectoryName(Log.FilePath));
                    else if (AutotestLegends.Requested && !NetworkRole.IsCoopServer)
                        _ui = AutotestUiShots.OfLegends(System.IO.Path.GetDirectoryName(Log.FilePath));
                    else if (AutotestAshen.Requested && !NetworkRole.IsCoopServer)
                        _ui = AutotestUiShots.OfAshen(System.IO.Path.GetDirectoryName(Log.FilePath));
                }

                // The UI screenshots come first (/sns_autotest_ui), with campaign time stopped by the windows.
                if (_ui != null && !_ui.IsDone)
                {
                    if (!_ui.KeepsPopups) CloseInterruptions();
                    _ui.Tick();
                    _lastProgressUtc = DateTime.UtcNow;
                    if (!_ui.IsDone) return;
                    Log.Info("[autotest] UI shots done: " + _ui.Summary);
                }

                if (!NetworkRole.IsCoopServer && !AutotestAdditions.Tick())
                {
                    _lastProgressUtc = DateTime.UtcNow;
                    return;
                }

                if (!_battlesConsidered)
                {
                    _battlesConsidered = true;
                    if (StartBattles()) return;
                }

                // The days are counted from here, after any test battles.
                _startDay = CampaignTime.Now.ToDays;
                _phaseSeconds = 0;
                if (MobileParty.MainParty != null && !NetworkRole.IsCoopServer)
                    MobileParty.MainParty.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow(TargetDays + 60));
                Log.Info("[autotest] running " + TargetDays + " days at fast-forward from day " + _startDay.ToString("0.0", CultureInfo.InvariantCulture));
                _lastProgressDay = _startDay;
                _lastProgressUtc = DateTime.UtcNow;
            }

            CloseInterruptions();
            if (AutotestServe.Requested)
            {
                // The player decides whether time runs, and the run ends when the player's game has quit.
                AutotestNobles.TickJoined();
                LogDay(CampaignTime.Now.ToDays - _startDay);
                AutotestBattleWatch.Tick();
                return;
            }

            if (!AutotestChase.Busy) AutotestPace.CloseStrayMenu(state);
            if (CheckStall(state)) return;

            var mode = AutotestChase.TimeMode ?? CampaignTimeControlMode.UnstoppableFastForward;
            if (NetworkRole.IsCoopServer) KeepCoopServerTimeRunning(campaign, mode);
            else if (campaign.TimeControlMode != mode) campaign.TimeControlMode = mode;

            var elapsed = CampaignTime.Now.ToDays - _startDay;
            LogDay(elapsed);
            if (elapsed > 0.2)
            {
                AutotestCapture.Run();
                AutotestVictory.Run();
                AutotestNobles.Tick();
            }

            AutotestRecruit.Tick(elapsed, TargetDays);
            if (elapsed >= TargetDays && !AutotestChase.Busy && !AutotestNobles.Busy)
            {
                if (!AutotestMakeSave.Tick(campaign)) return;
                if (AutotestLeaks.Requested && !NetworkRole.CoopActive)
                {
                    _daysRun = elapsed;
                    LogEnd(elapsed);
                    Enter(Phase.Leaving, "back to the main menu");
                    _ui = null; // the test's own hold on the campaign
                    AutotestFiefPanel.Forget();
                    AutotestLeaks.Leave();
                }
                else
                {
                    Finish(null);
                }
            }
            else if (AutotestChase.Stuck) Finish("the chase check found no more lords to chase");
        }

        private void LogDay(double elapsed)
        {
            var day = (int)Math.Floor(elapsed);
            if (day <= _lastLoggedDay) return;
            _lastLoggedDay = day;
            LogSnapshot("day " + day);
            AutotestAdditions.LogStanding("day " + day);
            if (_watchingFlows && day > 0 && _mapEventsEnded == _mapEventsYesterday)
                Log.Warn("[autotest] not one battle ended in the last day, so the parties may be standing still: " + DescribeState(GameStateManager.Current?.ActiveState));
            _mapEventsYesterday = _mapEventsEnded;
            if (day <= 0 || day % 10 != 0) return;
            LogWars();
            AutotestRealms.LogTable();
        }

        /// <summary>
        /// Closes pop-ups, and the Esc menu that the map screen and the battle screen open (pausing the game) whenever the
        /// game window loses focus (BannerlordConfig.StopGameOnFocusLost). Closing it is better than changing the
        /// player's option, which the game saves on exit.
        /// </summary>
        private void CloseInterruptions()
        {
            if (!AutotestAdditions.KeepsPopups && InformationManager.IsAnyInquiryActive())
            {
                InformationManager.HideInquiry();
                _inquiriesClosed++;
            }

            AutotestPages.Tick();
            if (NetworkRole.IsCoopServer) return;
            var mapScreen = SandBox.View.Map.MapScreen.Instance;
            if (mapScreen != null && mapScreen.IsEscapeMenuOpened)
            {
                mapScreen.CloseEscapeMenu();
                CountEscapeMenu(false);
            }

            var battleMenu = Mission.Current?.GetMissionBehavior<TaleWorlds.MountAndBlade.View.MissionViews.MissionEscapeMenuView>();
            if (battleMenu != null && battleMenu.IsActive)
            {
                battleMenu.OnEscape();
                CountEscapeMenu(true);
            }
        }

        private void CountEscapeMenu(bool inBattle)
        {
            _escapeMenusClosed++;
            if (inBattle ? _battleEscapeLogged : _mapEscapeLogged) return;
            if (inBattle) _battleEscapeLogged = true;
            else _mapEscapeLogged = true;
            Log.Info("[autotest] closed the Esc menu the game opened " + (inBattle ? "in a battle" : "on the map") +
                     " (window lost focus); later ones are only counted.");
        }

        /// <summary>
        /// Reports campaign time that stands still (logged once after <see cref="StallReportSeconds"/>) and ends the run
        /// after <see cref="StallFailSeconds"/>. Returns true when the run was ended.
        /// </summary>
        private bool CheckStall(GameState state)
        {
            var now = CampaignTime.Now.ToDays;
            if (now > _lastProgressDay + 1e-9)
            {
                _lastProgressDay = now;
                _lastProgressUtc = DateTime.UtcNow;
                if (_stallReported) Log.Info("[autotest] campaign time is moving again.");
                _stallReported = false;
                return false;
            }

            var stalled = (DateTime.UtcNow - _lastProgressUtc).TotalSeconds;
            if (stalled >= StallReportSeconds && !_stallReported)
            {
                _stallReported = true;
                Log.Warn("[autotest] campaign time has not moved for " + (int)stalled + " real seconds: " + DescribeState(state));
            }

            if (stalled < StallFailSeconds * Patience) return false;
            Finish("STALLED: campaign time did not move for " + (int)stalled + " real seconds (" + DescribeState(state) + ")");
            return true;
        }

        /// <summary>What the game is showing and doing, for stall and failure reports.</summary>
        internal static string DescribeState(GameState state)
        {
            try
            {
                var campaign = Campaign.Current;
                var main = MobileParty.MainParty;
                var map = NetworkRole.IsCoopServer ? null : SandBox.View.Map.MapScreen.Instance;
                var text = "state " + (state?.GetType().Name ?? "none") +
                           ", top screen " + (TaleWorlds.ScreenSystem.ScreenManager.TopScreen?.GetType().Name ?? "none") +
                           ", time control " + (campaign != null ? campaign.TimeControlMode.ToString() : "n/a") +
                           ", Esc menu " + (map != null && map.IsEscapeMenuOpened) +
                           ", inquiry " + InformationManager.IsAnyInquiryActive() +
                           ", game menu " + (campaign?.CurrentMenuContext?.GameMenu?.StringId ?? "none") +
                           ", player in " + (main?.CurrentSettlement?.Name?.ToString() ?? "the field") +
                           ", player map event " + (main?.MapEvent != null) +
                           ", encounter " + (TaleWorlds.CampaignSystem.Encounters.PlayerEncounter.Current?.EncounterState.ToString() ?? "none");
                var mission = Mission.Current;
                if (mission != null)
                {
                    text += ", mission " + mission.CurrentState + (mission.MissionEnded ? " (ended)" : string.Empty) +
                            ", deployment finished " + mission.IsDeploymentFinished + ", fast-forward " + mission.IsFastForward +
                            ", agents " + mission.Agents.Count;
                }

                return text;
            }
            catch (Exception ex)
            {
                return "description failed: " + ex.Message;
            }
        }

        private void LogSnapshot(string label)
        {
            try
            {
                var lords = MobileParty.AllLordParties;
                var lordTroops = lords.Sum(p => p.MemberRoster.TotalManCount);
                var weakLords = lords.Count(p => p.MemberRoster.TotalManCount < 10);
                var garrisonTroops = MobileParty.AllGarrisonParties.Sum(p => p.MemberRoster.TotalManCount);
                var volunteers = Hero.AllAliveHeroes.Where(h => h.IsNotable && h.VolunteerTypes != null)
                    .Sum(h => h.VolunteerTypes.Count(v => v != null));
                var player = MobileParty.MainParty;
                Log.Info("[autotest] " + label + ": " + lords.Count + " lord parties (" + lordTroops + " troops, " + weakLords +
                         " under 10), garrisons " + garrisonTroops + ", bandits " + MobileParty.AllBanditParties.Count +
                         ", caravans " + MobileParty.AllCaravanParties.Count + ", villagers " + MobileParty.AllVillagerParties.Count +
                         ", volunteers " + volunteers + ", player party " + (player?.MemberRoster.TotalManCount ?? 0) +
                         " (limit " + (player?.Party.PartySizeLimit ?? 0) + "); " + DescribeCampaignAi() + "; " + DescribeTroopFlows() +
                         "; " + DescribeTowns() + "; " + DescribeRealmEvents() + "; " + AutotestPace.Day() + "; errors so far " + Log.ErrorCount + ".");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "snapshot");
            }
        }

        /// <summary>Every tracked war with both sides' exhaustion and each claim's state (the sns.wars report).</summary>
        private static void LogWars()
        {
            try
            {
                var report = Diplomacy.WarBehavior.Instance?.Report();
                if (!string.IsNullOrEmpty(report)) Log.Info("[autotest] wars:" + Environment.NewLine + report.TrimEnd());
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "war report");
            }
        }

        /// <summary>The sns.status report at the end of a run: every feature's own counters (assaults held back, food, ...).</summary>
        private static void LogStatus()
        {
            try
            {
                Log.Info("[autotest] status:" + Environment.NewLine + ConsoleCommands.Status(null));
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "status report");
            }
        }

        /// <summary>
        /// Campaign-AI health for the snapshot line, to show whether lords campaign: armies and the lord parties in them,
        /// settlements under siege, wars between kingdoms, fief owner changes since the run started, and the average
        /// PartySizeRatio of the AI lord parties.
        /// </summary>
        private string DescribeCampaignAi()
        {
            try
            {
                var kingdoms = Kingdom.All.Where(k => k != null && !k.IsEliminated).ToList();
                var armies = Kingdom.All.Sum(k => k?.Armies?.Count ?? 0);
                var lords = MobileParty.AllLordParties;
                var inArmies = lords.Count(p => p.Army != null);
                var sieges = Settlement.All.Count(s => s.IsUnderSiege);
                var wars = 0;
                for (var i = 0; i < kingdoms.Count; i++)
                {
                    for (var j = i + 1; j < kingdoms.Count; j++)
                    {
                        if (kingdoms[i].IsAtWarWith(kingdoms[j])) wars++;
                    }
                }

                var aiLords = lords.Where(p => p != MobileParty.MainParty).ToList();
                var sizeRatio = aiLords.Count == 0 ? 0f : aiLords.Average(p => p.PartySizeRatio);
                return "campaign AI: " + armies + " armies (" + inArmies + " lord parties in armies), " + sieges + " settlements under siege, " +
                       wars + " wars, " + (_watchingFiefs ? _fiefChanges + " fief owner changes (" + _fiefCaptures + " by siege, " + _fiefRebellions + " by rebellion)" : "fief owner changes n/a") +
                       ", AI lord party size ratio " + sizeRatio.ToString("0.00", CultureInfo.InvariantCulture);
            }
            catch (Exception ex)
            {
                return "campaign AI n/a (" + ex.GetType().Name + ": " + ex.Message + ")";
            }
        }

        /// <summary>Counts town and castle owner changes from the start of the run (for the snapshot line).</summary>
        private void WatchFiefOwners()
        {
            try
            {
                CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
                _watchingFiefs = true;
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "watching settlement owner changes");
            }

            WatchTroopFlows();
            WatchRealmEvents();
        }

        /// <summary>
        /// Wars, peace, unrest and looted villages from the start of the run (for the snapshot line): whether wars end
        /// and borders move (war exhaustion), how often towns fall into unrest (the game's rebellious state, which
        /// cancels tournaments and can end in a rebellion; approval) and how often villages burn (food). Rebellions
        /// themselves show among the fief owner changes.
        /// </summary>
        private void WatchRealmEvents()
        {
            try
            {
                CampaignEvents.WarDeclared.AddNonSerializedListener(this, (a, b, detail) => _warsDeclared++);
                CampaignEvents.MakePeace.AddNonSerializedListener(this, (a, b, detail) => _peacesMade++);
                CampaignEvents.TownRebelliosStateChanged.AddNonSerializedListener(this, (town, rebellious) =>
                {
                    if (rebellious) _unrestStarted++;
                });
                CampaignEvents.VillageLooted.AddNonSerializedListener(this, village => _villagesLooted++);
                _watchingRealms = true;
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "watching wars, peace and revolts");
            }
        }

        private string DescribeRealmEvents()
            => !_watchingRealms
                ? "realm events n/a"
                : "since start: " + _warsDeclared + " wars declared, " + _peacesMade + " peace treaties, " + _unrestStarted +
                  " times a town fell into unrest, " + _villagesLooted + " villages looted";

        /// <summary>
        /// Towns right now (for the snapshot line): tournaments running, loyalty (the approval meter) as average,
        /// lowest and how many are below 30, towns in unrest (the game's rebellious state), and towns and castles out of
        /// food.
        /// </summary>
        private static string DescribeTowns()
        {
            try
            {
                var towns = Town.AllTowns.Where(t => t?.Settlement != null).ToList();
                var tournaments = Campaign.Current?.TournamentManager;
                var withTournament = tournaments == null ? 0 : towns.Count(t => tournaments.GetTournamentGame(t) != null);
                var loyalty = towns.Select(t => t.Loyalty).ToList();
                var starving = Town.AllFiefs.Count(f => f?.Settlement != null && f.FoodStocks <= 0f);
                return "towns: " + withTournament + "/" + towns.Count + " with a tournament, loyalty average " +
                       (loyalty.Count == 0 ? 0f : loyalty.Average()).ToString("0", CultureInfo.InvariantCulture) + " lowest " +
                       (loyalty.Count == 0 ? 0f : loyalty.Min()).ToString("0", CultureInfo.InvariantCulture) + ", " +
                       loyalty.Count(l => l < 30f) + " below 30, " + towns.Count(t => t.InRebelliousState) + " in unrest, " +
                       starving + " fiefs out of food";
            }
            catch (Exception ex)
            {
                return "towns n/a (" + ex.GetType().Name + ": " + ex.Message + ")";
            }
        }

        /// <summary>
        /// Where troops go, cumulative from the start of the run (for the snapshot line): map events ended and troops
        /// killed in them, prisoners sold, deserters and volunteers recruited, plus the prisoners held right now. Under
        /// the no-spawn rules this tells battle attrition apart from anything else that makes troops disappear.
        /// Captures are counted as a stock rather than a flow: the game raises OnPrisonerTakenEvent only when the player
        /// takes prisoners on the party screen (TakePrisonerAction.ApplyByTakenFromPartyScreen); troops captured in AI
        /// battles go straight into the winner's prison roster without an event.
        /// </summary>
        private void WatchTroopFlows()
        {
            try
            {
                CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);
                CampaignEvents.OnPrisonerSoldEvent.AddNonSerializedListener(this, OnPrisonerSold);
                CampaignEvents.OnTroopsDesertedEvent.AddNonSerializedListener(this, OnTroopsDeserted);
                CampaignEvents.OnTroopRecruitedEvent.AddNonSerializedListener(this, OnTroopRecruited);
                CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, (captor, lord) => AutotestRealms.LordTaken(lord));
                CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this, (lord, party, captors, how, show) => AutotestRealms.LordFreed(lord, how));
                _watchingFlows = true;
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "watching troop flows");
            }
        }

        private string DescribeTroopFlows()
            => DescribePrisonersHeld() + "; " + (!_watchingFlows
                ? "troop flows n/a"
                : "since start: " + _mapEventsEnded + " map events (" + _killed + " troops killed), " + _prisonersSold +
                  " prisoners sold, " + _deserted + " deserted, " + _recruited + " volunteers recruited");

        /// <summary>Regular troops held prisoner right now, in mobile parties and in settlement dungeons.</summary>
        private static string DescribePrisonersHeld()
        {
            try
            {
                var inParties = MobileParty.All.Sum(p => p?.PrisonRoster?.TotalRegulars ?? 0);
                var inSettlements = Settlement.All.Sum(s => s?.Party?.PrisonRoster?.TotalRegulars ?? 0);
                return "prisoners held " + inParties + " in parties, " + inSettlements + " in settlements";
            }
            catch (Exception ex)
            {
                return "prisoners held n/a (" + ex.GetType().Name + ")";
            }
        }

        private void OnMapEventEnded(MapEvent mapEvent)
        {
            try
            {
                if (mapEvent == null) return;
                _mapEventsEnded++;
                _killed += Died(mapEvent.AttackerSide) + Died(mapEvent.DefenderSide);
                AutotestRealms.BattleEnded(mapEvent);
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "counting map event casualties");
            }
        }

        private static int Died(MapEventSide side)
        {
            if (side?.Parties == null) return 0;
            var sum = 0;
            foreach (var party in side.Parties) sum += party?.DiedInBattle?.TotalManCount ?? 0;
            return sum;
        }

        private void OnPrisonerSold(PartyBase seller, PartyBase buyer, TroopRoster prisoners)
            => _prisonersSold += prisoners?.TotalRegulars ?? 0;

        private void OnTroopsDeserted(MobileParty party, TroopRoster deserters) => _deserted += deserters?.TotalManCount ?? 0;

        private void OnTroopRecruited(Hero recruiter, Settlement settlement, Hero source, CharacterObject troop, int amount)
        {
            _recruited += Math.Max(0, amount);
            AutotestRealms.Recruited(recruiter, settlement, amount);
        }

        private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturerHero,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (settlement == null || !settlement.IsFortification) return;
            _fiefChanges++;
            if (detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege) _fiefCaptures++;
            if (detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByRebellion) _fiefRebellions++;
            AutotestRealms.FiefChanged(settlement, oldOwner, newOwner, detail.ToString());
        }

        private void Enter(Phase phase, string why)
        {
            _phase = phase;
            _phaseSeconds = 0;
            Log.Info("[autotest] " + phase + ": " + why);
        }

        /// <summary>What the log has at the end of the days.</summary>
        private void LogEnd(double days)
        {
            LogSnapshot("end");
            AutotestAdditions.LogStanding("end");
            LogWars();
            AutotestRealms.LogTable();
            LogStatus();
            AutotestRetiredAmmo.CheckAtEnd();
            AutotestCapture.CheckAtEnd();
            AutotestRecruit.CheckAtEnd(days);
            AutotestSaveCheck.Run("end");
        }

        /// <param name="failure">What went wrong, or null.</param>
        /// <param name="quit">False when the game is being closed already by what the run checks.</param>
        private void Finish(string failure, bool quit = true)
        {
            var left = _phase == Phase.Leaving;
            _phase = Phase.Done;
            AutotestSampler.Finish();
            var days = left ? _daysRun : _startDay >= 0 ? CampaignTime.Now.ToDays - _startDay : 0;
            var minutes = (DateTime.UtcNow - _startedUtc).TotalMinutes;
            if (_startDay >= 0 && !left) LogEnd(days);
            var battlesFailed = _battles != null && (_battles.Failed > 0 || _battles.ChecksFailed > 0);
            var verdict = failure == null && Log.ErrorCount == 0 && !battlesFailed ? "PASS" : "FAIL";
            Log.Info("[autotest] RESULT " + verdict + ": " + days.ToString("0.0", CultureInfo.InvariantCulture) + " in-game days in " +
                     minutes.ToString("0.0", CultureInfo.InvariantCulture) + " real minutes, " + Log.ErrorCount + " errors, " +
                     DescribeBattles() + _inquiriesClosed + " pop-ups closed, " + (GameWorld.MiddleEarth ? AutotestPages.Closed + AutotestPages.Seen + " story pages, " : string.Empty) + _escapeMenusClosed + " Esc menus closed, " + _blockedSaves +
                     " save attempts blocked, Harmony " + FeatureHost.PatchClassesApplied + " ok / " +
                     FeatureHost.PatchClassesFailed + " failed" + (failure != null ? ", " + failure : string.Empty) + ".");
            if (!quit) return;
            try
            {
                TaleWorlds.Engine.Utilities.QuitGame();
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "quit");
            }
        }

        /// <summary>The battles part of the RESULT line ("" when no battles were requested).</summary>
        private string DescribeBattles()
        {
            if (TargetBattles + TargetSieges <= 0) return string.Empty;
            if (_battles != null) return "battles " + _battles.Summary + " (" + _battles.Totals + "), ";
            return "battles " + (_battlesSkipped != null
                ? "skipped (" + _battlesSkipped + ")"
                : "not started (0 run / 0 failed of " + (TargetBattles + TargetSieges) + ")") + ", ";
        }

        internal static bool HasFlag(string flag)
        {
            try
            {
                return Environment.GetCommandLineArgs().Any(a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        private static string ReadStringArg(string prefix)
        {
            try
            {
                foreach (var a in Environment.GetCommandLineArgs())
                {
                    if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && a.Length > prefix.Length)
                        return a.Substring(prefix.Length).Trim('"');
                }
            }
            catch
            {
                // ignored
            }

            return null;
        }

        private static int ReadIntArg(string prefix, int fallback)
        {
            try
            {
                foreach (var a in Environment.GetCommandLineArgs())
                {
                    if (a.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(a.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) && v > 0)
                        return v;
                }
            }
            catch
            {
                // ignored
            }

            return fallback;
        }

        /// <summary>
        /// In soak-test mode nothing may ever be written to the player's save folder: every save path of the
        /// campaign's SaveHandler (autosave, forced autosave, quick save, save as) is blocked, and so is Game.Save itself,
        /// where every save ends (a Coop server also saves through it directly, and Coop writes the session's .json from
        /// its own prefix there). The blocks run first (Priority.First), so a prefix of another mod's after them is
        /// skipped with the save.
        /// </summary>
        public override void OnLoad(Harmony harmony)
        {
            if (!IsActive) return;
            AutotestExceptions.Watch();
            AutotestServerClose.Prepare(failure => Finish(failure, failure != null));
            AutotestServe.Prepare();
            AutotestAdditions.Prepare();
            AutotestBattleWatch.Prepare(harmony);
            AutotestViewKey.Prepare(harmony);
            Log.Info("[autotest] enabled: " + TargetDays + " days" + (TargetBattles > 0 ? " after " + TargetBattles + " field battle(s)" : string.Empty) +
                     (TargetSieges > 0 ? (TargetBattles > 0 ? " and " : " after ") + TargetSieges + " siege assault(s)" : string.Empty) +
                     ". All saving is blocked in this session.");
            var block = new HarmonyMethod(AccessTools.Method(typeof(AutotestFeature), nameof(BlockSave))) { priority = Priority.First };
            var targets = new List<(string Name, System.Reflection.MethodInfo Method)>();
            foreach (var name in new[] { "TryAutoSave", "ForceAutoSave", "SignalAutoSave", "QuickSaveCurrentGame", "SaveAs" })
                targets.Add(("SaveHandler." + name, AccessTools.Method(typeof(SaveHandler), name)));
            targets.Add(("Game.Save", AccessTools.Method(typeof(Game), "Save")));
            foreach (var target in targets)
            {
                if (target.Method == null)
                {
                    Log.Error("dev.autotest", target.Name + " not found; refusing to run the soak test.");
                    _saveBlockFailed = true;
                    continue;
                }

                harmony.Patch(target.Method, prefix: block);
            }
        }

        private static System.Reflection.MethodInfo _coopOverrideTime;
        private static bool _coopTimeLooked;

        /// <summary>
        /// A Coop server with no player connected keeps campaign time paused (Coop's DisconnectedPlayersServerHandler:
        /// unpausing needs a connected player) and ignores the TimeControlMode setter. For the soak of a server run, set
        /// it through Coop's own TimePatches.OverrideTimeControlMode (reflection; test runs only, never in play).
        /// </summary>
        private static void KeepCoopServerTimeRunning(Campaign campaign, CampaignTimeControlMode mode)
        {
            if (campaign.TimeControlMode == mode) return;
            if (!_coopTimeLooked)
            {
                _coopTimeLooked = true;
                var type = AccessTools.TypeByName("GameInterface.Services.Heroes.Patches.TimePatches");
                _coopOverrideTime = type == null ? null : AccessTools.Method(type, "OverrideTimeControlMode", new[] { typeof(CampaignTimeControlMode) });
                Log.Info("[autotest] Coop server: no player is connected, so Coop keeps time paused; " +
                         (_coopOverrideTime != null ? "running it at fast-forward through Coop's TimePatches.OverrideTimeControlMode (test only)." : "Coop's TimePatches.OverrideTimeControlMode was not found, so time stays paused."));
            }

            _coopOverrideTime?.Invoke(null, new object[] { mode });
        }

        private static bool _saveBlockFailed;

        private static int _blockedSaves;

        private static bool BlockSave(object[] __args)
        {
            if (AutotestServerClose.Saving || AutotestMakeSave.Allows(__args)) return true;
            // What a player's game gets when it joins: Coop writes it to memory.
            if (AutotestServe.Requested && __args != null && __args.Contains(AutotestServe.TransferSave)) return true;
            if (System.Threading.Interlocked.Increment(ref _blockedSaves) == 1)
                Log.Info("[autotest] blocked the first save attempt (later ones are only counted).");
            return false;
        }
    }
}
