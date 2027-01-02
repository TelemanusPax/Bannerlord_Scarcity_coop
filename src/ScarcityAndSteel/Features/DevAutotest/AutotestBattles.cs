using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Features.Cavalry;
using ScarcityAndSteel.Features.Coop;
using ScarcityAndSteel.Features.Diagnostics;
using ScarcityAndSteel.Features.Siege;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Features.Tactics;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using InventoryState = TaleWorlds.CampaignSystem.GameState.InventoryState;
using MapState = TaleWorlds.CampaignSystem.GameState.MapState;
using PartyState = TaleWorlds.CampaignSystem.GameState.PartyState;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Battle smoke test (/sns_autotest_battles:N): before the day soak, runs N real field battles through the normal
    /// campaign encounter flow. Each battle: the player's party gets a large mixed army (<see cref="AutotestArmy"/>), a
    /// hostile party with 75% of it is placed next to it, the encounter menu's "attack" option opens the battle mission,
    /// deployment is ended the way the "Begin battle" button ends it, the player's formations get a Charge order, the
    /// player's agent is made invulnerable and handed to the AI, and the mission runs at fast-forward until one side is
    /// beaten (or a real-time cap). Back on the map the post-battle screens and menus are closed, the opponents are
    /// removed if they survived and the player's party is put back as it was. Every battle is logged with an
    /// "[autotest] battle" line. Driven from the feature's application tick (every step is time-capped).
    /// With /sns_autotest_squad each battle is the squad test instead (<see cref="AutotestSquad"/>): four sellswords
    /// against ten looters, held in shield wall and charged when the looters come close; the variants take turns (charge
    /// straight from the shield wall, switch to line first, men left unalerted); battles 1-3 the player attacks, 4-6 the
    /// looters attack him, and so on.
    /// With /sns_autotest_sieges:N, N siege assaults follow the field battles: the player's party with the same army
    /// besieges the nearest town of another faction (<see cref="AutotestSiege"/>), the siege menu's "Lead an assault"
    /// opens the battle, command is delegated to the AI (the siege AI runs the assault) and the test calls the assault
    /// off after a few minutes at fast-forward (not a failure); the siege is then lifted. Each assault checks the siege
    /// ammunition and the hand-thrown stones. Every battle but the squad test also checks the stray-spawn repair
    /// (<see cref="AutotestStray"/>) and the co-op pickup guard (<see cref="CoopPickupGuardLogic"/>: odd field battles
    /// and siege assaults are guarded as co-op battles are, even field battles count pickups as the comparison).
    /// With /sns_autotest_sides the field battles are between two realms' men instead (<see cref="AutotestSides"/>).
    /// In a co-op player's game (<see cref="AutotestJoin"/>) the server adds the army and the opponents
    /// (<see cref="AutotestServe"/>) and takes them away again, the meeting waits for Coop's approval, and the rest is the same.
    /// </summary>
    internal sealed class AutotestBattles
    {
        private const double PrepareCapSeconds = 60;

        /// <summary>A co-op player's battle: the army and the opponents have to reach this game first.</summary>
        private const double CoopPrepareCapSeconds = 180;
        private const double CoopMeetingRetrySeconds = 2;

        /// <summary>
        /// /sns_autotest_battle_defend: a co-op player's battle the other way round, as bandits on the map start it: no test
        /// army, a small band of bandits, and the server has them attack the player's party.
        /// </summary>
        private static readonly bool CoopDefend = DevFlags.Has("/sns_autotest_battle_defend");

        private int _engageAsked;
        private DateTime _answeredAt;

        /// <summary>The player's answer to bandits who threaten his party, as in the reported battle.</summary>
        private const string FightAnswer = "bandit_start_defender_1";
        private const double MenuCapSeconds = 20;
        private const double LoadCapSeconds = 180;
        private const double DeployCapSeconds = 120;

        /// <summary>A longer frame is the game standing still (building shaders, loading), which no time limit counts.</summary>
        private const double LongestFrameSeconds = 2;
        private const double TeamSetupGraceSeconds = 2;
        private const double DeployRetrySeconds = 10;
        private const double NoDeploymentSeconds = 15;

        /// <summary>Real seconds a battle mission may run (from the end of loading) before it is ended as a timeout.</summary>
        private const double FightCapSeconds = 300;

        /// <summary>The same for a co-op player's battle, which may have to run at normal speed.</summary>
        private const double CoopFightCapSeconds = 900;

        /// <summary>Real seconds a siege assault runs after deployment before the test calls it off (and retreats).</summary>
        private const double SiegeFightSeconds = 240;

        /// <summary>Real seconds after deployment before the stray-spawn test soldier is built.</summary>
        private const double StrayTestDelaySeconds = 3;

        /// <summary>Real seconds after deployment before the hand-stone test drops its stone (siege assaults only).</summary>
        private const double HandStoneTestDelaySeconds = 6;

        private const double ExitDelaySeconds = 3;
        private const double ForceEndSeconds = 20;
        private const double LeaveCapSeconds = 120;
        private const double AftermathCapSeconds = 180;
        private const double ScreenGraceSeconds = 1;
        private const double SettleSeconds = 8;
        private const double MenuSettleSeconds = 2;
        private const double BrokenSideSeconds = 6;
        private const double RechargeSeconds = 5;
        private const double BetweenSeconds = 3;
        private const int MaxStepErrors = 5;
        private const double CrashTestDelaySeconds = 4;
        // Mission time, as the crash logic's own check: in fast-forward a few real seconds are long enough for a thrown
        // AI rider to get up and mount again.
        private const float CrashCheckMissionSeconds = 1.5f;
        private const float CrashCheckGraceSeconds = 5f;

        private readonly int _total;
        private readonly int _fieldTotal;
        private readonly bool _squadMode;
        private readonly bool _coop;
        private string _coopKey;
        private DateTime _meetingAsked;
        private AutotestSquad _squad;
        private int _number = 1;
        private int _run;
        private int _failed;
        private int _checksFailed;
        private Step _step = Step.Prepare;
        private DateTime _stepSince = DateTime.UtcNow;
        private DateTime _lastTick;
        private double _stoodStill;
        private int _stepErrors;

        private AutotestArmy _army;
        private RosterSnapshot _original;
        private bool _presetsTried;
        private readonly List<int> _presetGroups = new List<int>();

        // Totals over all battles, for the RESULT line.
        private int _missions;
        private int _agentsSpawned;
        private int _killedTotal;
        private int _woundedTotal;
        private int _routedTotal;
        private int _missionErrors;
        private int _testExceptions;
        private readonly SortedSet<string> _modLogics = new SortedSet<string>(StringComparer.Ordinal);

        // The battle in progress.
        private string _failure;
        private string _outcome;
        private MobileParty _enemy;
        private string _enemyClan;
        private AutotestBattleLogic _logic;
        private bool _awaitingMission;
        private int _playerMen;
        private int _enemyMen;
        private int _playerParties;
        private int _enemyParties;
        private BattleSideEnum _playerSide = BattleSideEnum.Attacker;
        private DateTime _missionSince;
        private bool _missionClosed;
        private int _errorsAtMission;
        private int _battleMissionErrors = -1;
        private DateTime _decidedSince;
        private DateTime _brokenSince;
        private DateTime _lastCharge;
        private DateTime _teamSetupSince;
        private DateTime _deployRequestedAt;
        private double _missionRealSeconds = -1;
        private float _missionTime = -1;
        private bool _fastForwardSeen;
        private int _chargeOrders;
        private bool _endRequested;
        private bool _endForced;
        private string _stateName;
        private DateTime _stateSince;
        private int _closeAttempts;
        private int _screensClosed;
        private string _signature;
        private DateTime _signatureSince;
        private bool _finishedEncounter;
        private DateTime _crashTestAt;
        private float _crashCheckAt = -1f;
        private Agent _crashRider;
        private Agent _crashHorse;
        private float _crashHealthBefore;
        private string _crashNote;
        private string _groupNote;
        private AutotestSiege _siege;
        private AutotestStray _stray;
        private DateTime _strayAt;
        // The RTS check (1.7.4): once per run, in the first field battle with the built-in RTS camera on.
        private AutotestRts _rts;
        private bool _rtsTried;
        private AutotestHandStone _handStone;
        private DateTime _handStoneAt;
        private DateTime _siegeUntil;
        private bool _siegeCharges;
        private bool _troopsChosen;
        private DateTime _perfStart;
        private int _perfSize;

        public AutotestBattles(int fieldBattles, int sieges, bool squad, bool coop = false)
        {
            _fieldTotal = Math.Max(0, fieldBattles);
            _total = _fieldTotal + Math.Max(0, sieges);
            _squadMode = squad;
            _coop = coop;
            Log.Info("[autotest] battle 1/" + _total + ": preparing" + (IsSiege
                ? " (siege assault)."
                : squad
                    ? " (squad test: " + AutotestSquad.OwnCount + " " + AutotestSquad.OwnTroopId + " against " + AutotestSquad.EnemyCount + " " +
                      AutotestSquad.EnemyTroopId + ")."
                    : "."));
        }

        private enum Step
        {
            Prepare,
            Attack,
            Loading,
            Deploying,
            Fighting,
            Leaving,
            Aftermath,
            Between,
            Finished
        }

        public bool IsDone => _step == Step.Finished;

        /// <summary>Set when the game is left in a state the test cannot recover from; the harness then ends the run.</summary>
        public string Fatal { get; private set; }

        public int Run => _run;

        public int Failed => _failed;

        /// <summary>Feature checks inside the battles (crash test, control groups, squad test, full quivers) that failed.</summary>
        public int ChecksFailed => _checksFailed;

        public string Summary => _run + " run / " + _failed + " failed" + (_run + _failed < _total ? " of " + _total : string.Empty) +
                                 (_checksFailed > 0 ? ", " + _checksFailed + " feature check(s) FAILED" : string.Empty);

        /// <summary>
        /// Totals over all battles: missions played, agents, casualties, errors logged while a battle mission was open
        /// (by any part of the mod), exceptions the test itself caught, and the mod's mission logics seen in the battles.
        /// </summary>
        public string Totals
        {
            get
            {
                var openMission = _missionSince != default && !_missionClosed ? Log.ErrorCount - _errorsAtMission : 0;
                return _missions + " mission(s), " + _agentsSpawned + " agents spawned, " + _killedTotal + " killed, " + _woundedTotal +
                       " wounded, " + _routedTotal + " routed, " + (_missionErrors + openMission) + " error(s) logged in missions, " +
                       _testExceptions + " test exception(s), mod mission logics " + (_modLogics.Count == 0 ? "none" : string.Join("+", _modLogics));
            }
        }

        private double StepSeconds => (DateTime.UtcNow - _stepSince).TotalSeconds;

        /// <summary>The battle in progress is a siege assault (they come after the field battles).</summary>
        private bool IsSiege => _number > _fieldTotal;

        /// <summary>The battle in progress is fought at sea (<see cref="AutotestSea"/>).</summary>
        private bool Sea => AutotestSea.Enabled && !IsSiege;

        private DateTime _seaShotAt;
        private bool _seaInCoop;

        private string Tag => "[autotest] battle " + _number + "/" + _total + ": ";

        public void Tick(GameState state)
        {
            if (IsDone || Fatal != null) return;
            CountStandstill();
            try
            {
                switch (_step)
                {
                    case Step.Prepare:
                        TickPrepare(state);
                        break;
                    case Step.Attack:
                        TickAttack(state);
                        break;
                    case Step.Loading:
                        TickLoading(state);
                        break;
                    case Step.Deploying:
                        TickDeploying(state);
                        break;
                    case Step.Fighting:
                        TickFighting(state);
                        break;
                    case Step.Leaving:
                        TickLeaving(state);
                        break;
                    case Step.Aftermath:
                        TickAftermath(state);
                        break;
                    case Step.Between:
                        TickBetween();
                        break;
                }
            }
            catch (Exception ex)
            {
                _testExceptions++;
                Log.Error("dev.autotest", ex, "battle " + _number + ", step " + _step);
                if (++_stepErrors >= MaxStepErrors)
                {
                    Fatal = "battle " + _number + ": repeated exceptions in step " + _step + " (" + ex.Message + ")";
                    return;
                }

                if (_step < Step.Leaving) Fail("exception in step " + _step + ": " + ex.Message);
            }
        }

        /// <summary>
        /// While the game builds shaders for troops it has never shown, it stands still for seconds at a time, minutes in all:
        /// Middle-earth's first battle took over ten. A step's time limit only counts the time in which the game ran.
        /// </summary>
        private void CountStandstill()
        {
            var now = DateTime.UtcNow;
            var still = _lastTick == default ? 0 : (now - _lastTick).TotalSeconds - LongestFrameSeconds;
            _lastTick = now;
            if (still <= 0) return;
            _stepSince = _stepSince.AddSeconds(still);
            _stoodStill += still;
        }

        /// <summary>Adds the statistics logic to the battle mission the "attack" option opens.</summary>
        public void OnMissionBehaviorInitialize(Mission mission)
        {
            if (!_awaitingMission || mission == null) return;
            _awaitingMission = false;
            _logic = new AutotestBattleLogic();
            mission.AddMissionBehavior(_logic);
            if (AutotestSides.Enabled) mission.AddMissionBehavior(new AutotestHorseArchers());
            if (AutotestSides.Enabled || _coop) mission.AddMissionBehavior(new AutotestArchers());
            if (IsSiege) mission.AddMissionBehavior(new AutotestLadders());
            if (!AutotestNewborns.Requested || _coop) return;
            mission.AddMissionBehavior(new AutotestNewborns());
        }

        // ------------------------------------------------------------------ map: set up and attack

        private void TickPrepare(GameState state)
        {
            if (StepSeconds > (_coop ? CoopPrepareCapSeconds : PrepareCapSeconds))
            {
                Fail("the map never became ready for a battle (" + AutotestFeature.DescribeState(state) +
                     (_coopKey == null ? string.Empty : "; opponents " + (_enemy == null ? "never arrived here" : _enemy.MemberRoster.TotalManCount + " men") +
                                                        ", encounter " + (PlayerEncounter.Current == null ? "none" : "open")) + ")");
                return;
            }

            var campaign = Campaign.Current;
            var main = MobileParty.MainParty;
            var hero = Hero.MainHero;
            if (!(state is MapState) || campaign == null || main == null || hero == null) return;
            if (hero.IsPrisoner)
            {
                Fatal = "the main hero is a prisoner";
                return;
            }

            if (_coopKey != null)
            {
                MeetCoopOpponents(campaign, main);
                return;
            }

            // Start from the open map: no encounter, no settlement, no menu.
            if (PlayerEncounter.Current != null)
            {
                PlayerEncounter.Finish(true);
                return;
            }

            if (main.CurrentSettlement != null)
            {
                LeaveSettlementAction.ApplyForParty(main);
                return;
            }

            if (campaign.CurrentMenuContext != null)
            {
                GameMenu.ExitToLast();
                return;
            }

            if (main.MapEvent != null) return;
            if (main.IsCurrentlyAtSea)
            {
                Fail("the player's party is at sea");
                return;
            }

            if (_coop)
            {
                AskForCoopOpponents(campaign);
                return;
            }

            campaign.TimeControlMode = CampaignTimeControlMode.Stop;
            if (_original == null) _original = RosterSnapshot.Take(main);
            if (IsSiege)
            {
                PrepareSiege(main, hero);
                return;
            }

            var opponents = TroopRoster.CreateDummyTroopRoster();
            if (_squadMode)
            {
                hero.HitPoints = hero.MaxHitPoints;
                if (!AutotestSquad.AddTroops(main.MemberRoster, opponents, out var missingTroop))
                {
                    Fatal = "squad test: no troop " + missingTroop + " in this game";
                    return;
                }

                _squad = new AutotestSquad(Tag, (SquadVariant)((_number - 1) % 3));
            }
            else
            {
                if (!AutotestSides.Enabled && !EnsureArmy()) return;
                if (!_presetsTried && !AutotestPerf.Enabled && !AutotestSides.Enabled)
                {
                    _presetsTried = true;
                    SetControlGroupPresets();
                }

                hero.HitPoints = hero.MaxHitPoints;
                var share = 1f;
                if (AutotestPerf.Enabled)
                {
                    Log.Info(Tag + AutotestPerf.ApplyBattleSize(_number, out _perfSize));
                    share = AutotestPerf.ArmyShare(_perfSize);
                    BattlePerfLogic.ClearLastReport();
                }

                if (AutotestSides.Enabled)
                {
                    var problem = AutotestSides.Prepare(_number, main.MemberRoster, opponents);
                    if (problem != null)
                    {
                        Fail(problem);
                        return;
                    }

                    Log.Info(Tag + AutotestSides.Describe() + ".");
                }
                else
                {
                    if (Sea) share *= AutotestSea.ArmyShare;
                    _army.AddTo(main.MemberRoster, share);
                    _army.AddTo(opponents, AutotestArmy.EnemyShare * share);
                }
            }

            _enemy = AutotestArmy.SpawnOpponents(main, opponents, out _enemyClan);
            if (_enemy == null)
            {
                Fail("could not create the opposing party (bandit clan " + _enemyClan + ")");
                return;
            }

            if (Sea)
            {
                var problem = AutotestSea.SetSail(main, _enemy);
                if (problem != null)
                {
                    Fail(problem);
                    return;
                }
            }

            // The vanilla quest pattern for a forced battle: a fresh encounter (player attacks), the map event, then the
            // encounter menu, whose "attack" option opens the mission like the player's click does.
            // The squad test alternates in threes (one of each variant): battles 1-3 the player attacks, 4-6 the looters
            // attack him (as reported), ...
            if (_squadMode && (_number - 1) / 3 % 2 == 1) PlayerEncounter.RestartPlayerEncounter(PartyBase.MainParty, _enemy.Party, false, false);
            else PlayerEncounter.RestartPlayerEncounter(_enemy.Party, PartyBase.MainParty, false, false);
            OpenEncounterMenu();
        }

        private void OpenEncounterMenu()
        {
            var battle = PlayerEncounter.StartBattle();
            _playerSide = PartyBase.MainParty.Side;
            var enemySide = PartyBase.MainParty.OpponentSide;
            if (battle != null)
            {
                _playerMen = battle.GetNumberOfInvolvedMen(_playerSide);
                _enemyMen = battle.GetNumberOfInvolvedMen(enemySide);
                _playerParties = battle.PartiesOnSide(_playerSide).Count;
                _enemyParties = battle.PartiesOnSide(enemySide).Count;
            }

            Log.Info(Tag + "player side " + _playerMen + " men in " + _playerParties + " party(ies), opponents (" + _enemyClan + ") " +
                     _enemyMen + " men in " + _enemyParties + " party(ies), map event " + (battle == null ? "MISSING" : battle.IsFieldBattle ? "field battle" : "not a field battle") +
                     "; opening the encounter menu.");
            if (battle == null)
            {
                Fail("PlayerEncounter.StartBattle created no map event");
                return;
            }

            if (Campaign.Current.CurrentMenuContext == null) GameMenu.ActivateGameMenu("encounter");
            else if (Campaign.Current.CurrentMenuContext.GameMenu?.StringId != "encounter") GameMenu.SwitchToMenu("encounter");
            Enter(Step.Attack);
        }

        /// <summary>A co-op player's battle: only the server may add men and parties, so it is asked to.</summary>
        private void AskForCoopOpponents(Campaign campaign)
        {
            var share = 1f;
            if (AutotestPerf.Enabled)
            {
                Log.Info(Tag + AutotestPerf.ApplyBattleSize(_number, out _perfSize));
                share = AutotestPerf.ArmyShare(_perfSize);
                BattlePerfLogic.ClearLastReport();
            }

            if (Sea) share *= AutotestSea.ArmyShare;
            AutotestJoin.SetSpeed(campaign, 0);
            _coopKey = AutotestServe.StartBattle + ":" + _number + ":" + share.ToString("0.00", CultureInfo.InvariantCulture) + (CoopDefend ? ":" + AutotestServe.Defend : string.Empty);
            SnsNet.Query(AutotestServe.BattleTopic, _coopKey);
        }

        /// <summary>
        /// Waits until this game has the server's army and opponents, then asks for the meeting; Coop's server approves it
        /// a moment later. From there on the battle starts as in single-player.
        /// </summary>
        private void MeetCoopOpponents(Campaign campaign, MobileParty main)
        {
            var answer = AutotestServe.Read(AutotestServe.BattleTopic, _coopKey);
            if (answer.Count == 0) return;
            if (answer.TryGetValue("problem", out var problem))
            {
                Fail("the server could not prepare the battle: " + problem);
                return;
            }

            if (_enemy == null)
            {
                _enemyClan = answer["clan"];
                _enemy = campaign.MobileParties.FirstOrDefault(p => p.StringId == answer["enemy"]);
                if (_enemy != null) Log.Info(Tag + "the opponents arrived in this game after " + Seconds(StepSeconds) + " s.");
            }

            if (_enemy == null || main.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture) != answer["men"] ||
                _enemy.MemberRoster.TotalManCount.ToString(CultureInfo.InvariantCulture) != answer["enemies"]) return;

            if (answer.TryGetValue("sea", out var where) && !main.IsCurrentlyAtSea | !_enemy.IsCurrentlyAtSea)
            {
                var found = AutotestSea.Follow(main, _enemy, where, answer["ships"]);
                if (found == null) return;
                Log.Info(Tag + found + ".");
            }

            if (PlayerEncounter.Current == null)
            {
                if ((DateTime.UtcNow - _meetingAsked).TotalSeconds < CoopMeetingRetrySeconds) return;
                if (_meetingAsked == default)
                    Log.Info(Tag + "both sides are here as on the server (" + answer["men"] + " and " + answer["enemies"] + " men); " +
                             (CoopDefend ? "asking the server to have them attack." : "asking for the meeting."));
                _meetingAsked = DateTime.UtcNow;
                if (CoopDefend)
                {
                    // As in the reported battle, the bandits come up to the party while the time runs at the
                    // fast-forward speed, and attack it on their own.
                    if (_engageAsked == 0)
                    {
                        AutotestJoin.SetSpeed(campaign, 2);
                        Log.Info(Tag + "time at the fast-forward speed (" + campaign.TimeControlMode + ") while the bandits come.");
                    }

                    // Each ask has its own key, as answers are kept per key; the server ignores one after the attack.
                    if (_engageAsked < 10) SnsNet.Query(AutotestServe.BattleTopic, AutotestServe.Engage + ":" + _number + ":" + ++_engageAsked);
                    return;
                }

                PlayerEncounter.RestartPlayerEncounter(_enemy.Party, PartyBase.MainParty, false, false);
                return;
            }

            // Bandits talk first: over with it, as their "attack" answer does; when defending, answered as the player did.
            if (campaign.ConversationManager.IsConversationInProgress)
            {
                if (CoopDefend) AnswerBandits(campaign.ConversationManager);
                else campaign.ConversationManager.EndConversation();
                return;
            }

            if (campaign.CurrentMenuContext?.GameMenu?.StringId == "encounter_meeting") return;
            if (PlayerEncounter.EncounteredParty != _enemy.Party)
            {
                Fail("the encounter is with " + (PlayerEncounter.EncounteredParty?.Name?.ToString() ?? "nobody") + " instead of the opponents");
                return;
            }

            OpenEncounterMenu();
        }

        /// <summary>
        /// As the player did when looters threatened his party: "Fight me if you dare!", then on through their answer, which
        /// ends the conversation; the game then opens the encounter menu by itself.
        /// </summary>
        private void AnswerBandits(TaleWorlds.CampaignSystem.Conversation.ConversationManager conversation)
        {
            if ((DateTime.UtcNow - _answeredAt).TotalSeconds < 0.5) return;
            _answeredAt = DateTime.UtcNow;
            var options = conversation.CurOptions?.Select(o => o.Id).ToList() ?? new List<string>();
            if (options.Contains(FightAnswer))
            {
                Log.Info(Tag + "answered the bandits \"Fight me if you dare!\" (" + FightAnswer + "), as the player did.");
                conversation.DoOption(FightAnswer);
                return;
            }

            if (options.Count == 0)
            {
                Log.Info(Tag + "the bandits had their say (\"" + conversation.CurrentSentenceText + "\"); continued.");
                conversation.ContinueConversation();
                return;
            }

            Log.Warn(Tag + "the bandits' conversation offers " + string.Join(", ", options) + " but not the fight; ended.");
            conversation.EndConversation();
        }

        private void TickAttack(GameState state)
        {
            if (IsSiege)
            {
                TickSiegeMenu(state);
                return;
            }

            var context = Campaign.Current?.CurrentMenuContext;
            var menu = context?.GameMenu;
            if (!(state is MapState) || menu == null || menu.StringId != "encounter")
            {
                if (StepSeconds > MenuCapSeconds) Fail("the encounter menu did not open (" + AutotestFeature.DescribeState(state) + ")");
                return;
            }

            var attack = menu.MenuOptions.FirstOrDefault(o => o.IdString == "attack");
            if (attack == null)
            {
                Fail("the encounter menu has no attack option (options: " + string.Join(", ", menu.MenuOptions.Select(o => o.IdString)) + ")");
                return;
            }

            if (!attack.GetConditionsHold(Game.Current, context) || !attack.IsEnabled)
            {
                Fail("the attack option is not available (" + (attack.Tooltip?.ToString() ?? "no reason given") + ")");
                return;
            }

            _awaitingMission = true;
            attack.RunConsequence(context);
            Log.Info(Tag + "chose \"attack\" in the encounter menu.");
            Enter(Step.Loading);
        }

        // ------------------------------------------------------------------ mission

        private void TickLoading(GameState state)
        {
            var mission = Mission.Current;
            if (state is MissionState missionState && mission != null && mission.CurrentState == Mission.State.Continuing)
            {
                _missionSince = DateTime.UtcNow;
                _missions++;
                _errorsAtMission = Log.ErrorCount;
                _playerSide = mission.PlayerTeam?.Side ?? _playerSide;
                if (IsSiege) NoteSiegeSides();
                var modLogics = ModMissionLogics(mission);
                foreach (var name in modLogics) _modLogics.Add(name);
                if (_logic == null) Log.Warn(Tag + "the statistics logic was not added to the mission; casualties will be missing.");
                Log.Info(Tag + "mission \"" + missionState.MissionName + "\" running after " + Seconds(StepSeconds) + " s (field battle " +
                         mission.IsFieldBattle + ", siege " + mission.IsSiegeBattle + ", player side " + _playerSide + "; mod mission logics " +
                         (modLogics.Count == 0 ? "none" : string.Join(", ", modLogics)) + ").");
                Enter(Step.Deploying);
                return;
            }

            if (IsSiege && !_troopsChosen && state is MapState && AutotestTroopChoice.Confirm() is string chosen)
            {
                _troopsChosen = true;
                Log.Info(Tag + "chose the troops for the assault: " + chosen + ".");
                return;
            }

            if (StepSeconds > LoadCapSeconds * AutotestFeature.Patience)
                Fail("the battle mission was not running " + LoadCapSeconds * AutotestFeature.Patience + " s after the attack (" + AutotestFeature.DescribeState(state) + ")");
        }

        private void TickDeploying(GameState state)
        {
            var mission = Mission.Current;
            if (!(state is MissionState) || mission == null)
            {
                Fail("the mission closed during deployment");
                return;
            }

            if (mission.IsDeploymentFinished)
            {
                StartFight(mission);
                return;
            }

            if (StepSeconds > DeployCapSeconds * AutotestFeature.Patience)
            {
                Fail("deployment did not finish within " + DeployCapSeconds * AutotestFeature.Patience + " s");
                return;
            }

            var handler = mission.GetMissionBehavior<DeploymentHandler>();
            var controller = mission.GetMissionBehavior<DeploymentMissionController>();
            if (handler == null || controller == null)
            {
                if (StepSeconds < NoDeploymentSeconds) return;
                Log.Warn(Tag + "the mission has no deployment phase; starting the fight without it.");
                StartFight(mission);
                return;
            }

            var now = DateTime.UtcNow;
            if (!controller.TeamSetupOver)
            {
                _teamSetupSince = default;
                return;
            }

            if (_teamSetupSince == default) _teamSetupSince = now;
            if ((now - _teamSetupSince).TotalSeconds < TeamSetupGraceSeconds) return;
            if (_deployRequestedAt != default && (now - _deployRequestedAt).TotalSeconds < DeployRetrySeconds) return;
            if (_deployRequestedAt == default)
                Log.Info(Tag + "troops deployed; ending deployment as the \"Begin battle\" button does. The game stood still for " + Seconds(_stoodStill) + " s since the test began (shaders, loading).");
            _deployRequestedAt = now;
            handler.FinishDeployment();
        }

        private void StartFight(Mission mission)
        {
            if (_squad != null)
            {
                StartSquad(mission);
                return;
            }

            var team = mission.PlayerTeam;
            _playerSide = team?.Side ?? _playerSide;
            // Spears first and veteran cohesion (1.6.0): odd battles steer, even battles only count, as the comparison.
            // A siege assault always steers: what they do in a siege is what it checks.
            var measureOnly = !IsSiege && _number % 2 == 0;
            // A measured battle (AutotestPerf) is fought as in normal play: the features steer, no test switches.
            var perf = AutotestPerf.Enabled && !IsSiege;
            // Two peoples against each other (AutotestSides) too, but to the end, at fast-forward and led by the AI.
            var sides = AutotestSides.Enabled && !IsSiege;
            // At sea too: no lancers, control groups or soldiers built beside the ships.
            var sea = Sea;
            var plain = perf || sides || sea;
            if (plain) measureOnly = false;
            SpearsFirstLogic.MeasureOnly = measureOnly;
            VeteranCohesionLogic.MeasureOnly = measureOnly;
            SpearsFirstLogic.LastSummary = null;
            VeteranCohesionLogic.LastSummary = null;
            // The co-op pickup guard (1.7.1) runs only in co-op: the same battles are guarded as if they were co-op ones,
            // the even field battles only count pickups, as the comparison.
            CoopPickupGuardLogic.ForceForTest = !_coop && (!plain || sea) && !measureOnly;
            CoopPickupGuardLogic.CountForTest = !plain || sea;
            string orders;
            if (IsSiege)
            {
                orders = DelegateToAi(team);
                _siegeUntil = DateTime.UtcNow.AddSeconds(SiegeFightSeconds);
            }
            else if (sides || sea && _number % 2 == 0)
            {
                // At sea the player commands the odd battles and the AI the even ones.
                orders = DelegateToAi(team);
            }
            else
            {
                orders = "Charge ordered to " + Charge(team, false) + " formation(s)";
            }

            var main = mission.MainAgent;
            var mainNote = "no player agent";
            if (main != null && main.IsActive())
            {
                main.SetMortalityState(Agent.MortalityState.Invulnerable);
                main.Controller = AgentControllerType.AI;
                mainNote = "player agent invulnerable and AI-controlled";
            }

            _lastCharge = DateTime.UtcNow;
            if (plain)
            {
                // Measured battle: normal speed until the measuring window into the fighting is over, then the test
                // retreats; no feature checks.
                if (perf) _perfStart = DateTime.UtcNow;
                else if (!AutotestAshen.IsLooking) mission.SetFastForwardingFromUI(true);
                _fastForwardSeen |= mission.IsFastForward;
                CleaveDamageModel.TestEveryAgent = false;
                _crashTestAt = default;
                _groupNote = null;
                _stray = null;
                _handStone = null;
                if (AutotestFeature.UiShotsRequested) _seaShotAt = DateTime.UtcNow.AddSeconds(4); // what a battle on land looks like, to compare
                if (sea)
                {
                    if (!_rtsTried && AutotestRts.Applies(mission))
                    {
                        _rtsTried = true;
                        _rts = new AutotestRts(Tag);
                    }

                    _seaShotAt = DateTime.UtcNow.AddSeconds(2);
                    _seaInCoop = Rts.RtsBridge.IsBattle(mission); // what decides in co-op whether the camera and its orders are there
                    Log.Info(Tag + AutotestSea.Describe(mission) + ".");
                }
            }
            else
            {
                if (!AutotestAshen.IsLooking) mission.SetFastForwardingFromUI(true);
                _fastForwardSeen |= mission.IsFastForward;

                // The player's own cleave can't be exercised here (his agent is AI-controlled): let every agent cleave,
                // without the skill check, and count what the engine does with it. One rider's horse is crashed later.
                CleaveDamageModel.TestEveryAgent = true;
                CleaveDamageModel.ResetStats();
                // Riders and control groups are field-battle checks (a siege assault is fought on foot, in its own formations).
                _crashTestAt = IsSiege ? default : DateTime.UtcNow.AddSeconds(CrashTestDelaySeconds);
                _groupNote = IsSiege ? null : CheckControlGroups(team);
                // Coop knows every soldier of its battles; one that only this game has would disturb them.
                _stray = _coop ? null : new AutotestStray(Tag);
                _strayAt = _coop ? default : DateTime.UtcNow.AddSeconds(StrayTestDelaySeconds);
                if (!IsSiege && !_rtsTried && AutotestRts.Applies(mission))
                {
                    _rtsTried = true;
                    _rts = new AutotestRts(Tag);
                }
                _handStone = IsSiege ? new AutotestHandStone(Tag) : null;
                _handStoneAt = IsSiege ? DateTime.UtcNow.AddSeconds(HandStoneTestDelaySeconds) : default;
            }
            Log.Info(Tag + "deployment over " + Seconds((DateTime.UtcNow - _missionSince).TotalSeconds) + " s into the mission; player " +
                     (team != null && team.IsPlayerGeneral ? "is" : "is NOT") + " the general; formations " + DescribeFormations(team) + "; " +
                     CountLancers(team) + " riders with couchable lances; " + orders + "; " + mainNote +
                     "; fast-forward " + (mission.IsFastForward ? "on" : "OFF") + "; spears first and veteran cohesion " +
                     (measureOnly ? "only counting (comparison)" : "steering") + "; pickup guard " +
                     (measureOnly ? "off (comparison)" : "on") +
                     (_rts != null ? "; RTS check: free camera after 3 s, an order from it, the player's character falls after 7 s" : string.Empty) +
                     (perf ? "; measuring at normal speed until " + AutotestPerf.WindowSeconds + " s into the fighting (at most " +
                             AutotestPerf.ApproachCapSeconds + " s before it), battle size " + _perfSize : string.Empty) + ".");
            Enter(Step.Fighting);
        }

        /// <summary>Squad test: the player's agent stays player-controlled (no input) and invulnerable; the squad holds.</summary>
        private void StartSquad(Mission mission)
        {
            var team = mission.PlayerTeam;
            _playerSide = team?.Side ?? _playerSide;
            var main = mission.MainAgent;
            if (main != null && main.IsActive()) main.SetMortalityState(Agent.MortalityState.Invulnerable);
            if (!AutotestAshen.IsLooking) mission.SetFastForwardingFromUI(true);
            _fastForwardSeen |= mission.IsFastForward;
            _lastCharge = DateTime.UtcNow;
            var note = _squad.Start(mission, _logic);
            Log.Info(Tag + "deployment over " + Seconds((DateTime.UtcNow - _missionSince).TotalSeconds) + " s into the mission; player " +
                     (team != null && team.IsPlayerGeneral ? "is" : "is NOT") + " the general; formations " + DescribeFormations(team) + "; player agent " +
                     (main == null ? "missing" : main.Controller + (main.HasMount ? ", mounted" : ", on foot")) + "; squad test: " + note + "; fast-forward " +
                     (mission.IsFastForward ? "on" : "OFF") + ".");
            Enter(Step.Fighting);
        }

        private void TickFighting(GameState state)
        {
            var mission = Mission.Current;
            var now = DateTime.UtcNow;
            if (!(state is MissionState) || mission == null)
            {
                if (_outcome == null)
                {
                    var result = _logic?.Result;
                    if (result != null && (result.PlayerVictory || result.PlayerDefeated))
                    {
                        _outcome = (result.PlayerVictory ? "VICTORY" : "DEFEAT") + " (the mission closed by itself)";
                        Log.Info(Tag + "battle decided: " + _outcome + ".");
                    }
                    else
                    {
                        _outcome = "ENDED";
                        _failure = "the battle mission closed before the battle was decided";
                        Log.Warn(Tag + _failure + ".");
                    }
                }

                NoteMissionClosed();
                Enter(Step.Aftermath);
                return;
            }

            if (mission.MissionEnded)
            {
                _squad?.Abandon(mission, _logic);
                if (_outcome == null)
                {
                    RecordMission(mission);
                    _outcome = Outcome(mission);
                    _decidedSince = now;
                    Log.Info(Tag + "battle decided: " + _outcome + " after " + Seconds(_missionRealSeconds) + " s real, mission time " +
                             Seconds(_missionTime) + " s.");
                }

                if (mission.CurrentState != Mission.State.Continuing)
                {
                    _endRequested = true;
                    Enter(Step.Leaving);
                }
                else if ((now - _decidedSince).TotalSeconds >= ExitDelaySeconds)
                {
                    _endRequested = true;
                    RequestExit(mission);
                    Enter(Step.Leaving);
                }

                return;
            }

            if (IsSiege && _siegeUntil != default && now >= _siegeUntil)
            {
                // Enough of the assault for the checks; a captured town would change the rest of the run.
                RecordMission(mission);
                _outcome = "HELD (the test called the assault off after " + Seconds(SiegeFightSeconds) + " s)";
                Log.Info(Tag + "assault called off after " + Seconds(_missionRealSeconds) + " s real, mission time " + Seconds(_missionTime) +
                         " s; retreating.");
                _endRequested = true;
                mission.RetreatMission();
                Enter(Step.Leaving);
                return;
            }

            var cap = _coop ? CoopFightCapSeconds : FightCapSeconds;
            if (!IsSiege && (now - _missionSince).TotalSeconds > cap)
            {
                RecordMission(mission);
                _outcome = "TIMEOUT";
                _failure = "no side was beaten within " + cap + " real seconds";
                Log.Warn(Tag + _failure + "; retreating from the battle.");
                _endRequested = true;
                mission.RetreatMission();
                Enter(Step.Leaving);
                return;
            }

            if (_perfStart != default)
            {
                var fighting = BattlePerfLogic.SecondsFighting;
                if (fighting >= AutotestPerf.WindowSeconds || (now - _perfStart).TotalSeconds >= AutotestPerf.WindowSeconds + AutotestPerf.ApproachCapSeconds)
                {
                    // Measured: the rest of the battle adds nothing to the measurement.
                    RecordMission(mission);
                    _outcome = fighting >= 0
                        ? "MEASURED (the test retreated " + Seconds(fighting) + " s into the fighting)"
                        : "MEASURED (no fighting within " + Seconds((now - _perfStart).TotalSeconds) + " s; the test retreated)";
                    Log.Info(Tag + "measuring window over after " + Seconds(_missionRealSeconds) + " s real, mission time " + Seconds(_missionTime) +
                             " s; retreating.");
                    _endRequested = true;
                    mission.RetreatMission();
                    Enter(Step.Leaving);
                    return;
                }

                if (mission.IsFastForward) mission.SetFastForwardingFromUI(false);
            }
            else if (!mission.IsFastForward)
            {
                mission.SetFastForwardingFromUI(true);
            }

            _fastForwardSeen |= mission.IsFastForward;
            if (_squad != null && !_squad.IsJudged)
            {
                // Squad test running: nothing else orders the player's troops; afterwards the battle is finished as usual.
                KeepPlayerAgentSafe(mission, false);
                _squad.Tick(mission, _logic);
                _lastCharge = now;
            }
            else
            {
                KeepPlayerAgentSafe(mission, true);
                if (_squad == null && !Sea) TickCrashTest(mission, now);
                if (_seaShotAt != default && now >= _seaShotAt)
                {
                    _seaShotAt = now.AddSeconds(20);
                    if (mission.IsNavalBattle) Log.Info(Tag + AutotestSea.Describe(mission) + ".");
                    AutotestSea.Shot("battle" + _number);
                }

                _rts?.Tick(mission, now);
                if ((!(IsSiege || AutotestSides.Enabled || Sea && _number % 2 == 0) || _siegeCharges) && (now - _lastCharge).TotalSeconds >= RechargeSeconds)
                {
                    _lastCharge = now;
                    Charge(mission.PlayerTeam, true);
                }
            }

            if (_squad == null) TickStray(mission, now);
            if (_handStone != null) TickHandStone(mission, now);

            // The invulnerable player agent alone would keep a lost battle open forever.
            if (!PlayerSideBroken(mission))
            {
                _brokenSince = default;
                return;
            }

            if (_brokenSince == default) _brokenSince = now;
            if ((now - _brokenSince).TotalSeconds < BrokenSideSeconds) return;
            RecordMission(mission);
            _outcome = "DEFEAT (no fighting troops left on the player's side)";
            Log.Info(Tag + "battle decided: " + _outcome + " after " + Seconds(_missionRealSeconds) + " s real; retreating with the player agent.");
            _endRequested = true;
            mission.RetreatMission();
            Enter(Step.Leaving);
        }

        private void TickLeaving(GameState state)
        {
            if (!(state is MissionState))
            {
                NoteMissionClosed();
                Enter(Step.Aftermath);
                return;
            }

            var mission = Mission.Current;
            if (mission != null)
            {
                if (!_endRequested)
                {
                    // A failed battle: leave the mission the way the player would.
                    _endRequested = true;
                    RecordMission(mission);
                    if (mission.CurrentState == Mission.State.Continuing)
                    {
                        if (mission.MissionEnded) RequestExit(mission);
                        else mission.RetreatMission();
                    }
                }
                else if (!_endForced && StepSeconds > ForceEndSeconds && mission.CurrentState == Mission.State.Continuing)
                {
                    _endForced = true;
                    Log.Warn(Tag + "the mission was still open " + ForceEndSeconds + " s after the battle ended; ending it.");
                    mission.EndMission();
                }
            }

            if (StepSeconds > LeaveCapSeconds)
                Fatal = "battle " + _number + ": the battle mission did not close (" + AutotestFeature.DescribeState(state) + ")";
        }

        // ------------------------------------------------------------------ map: after the battle

        private void TickAftermath(GameState state)
        {
            if (StepSeconds > AftermathCapSeconds)
            {
                Fatal = "battle " + _number + ": the post-battle screens and menus did not close (" + AutotestFeature.DescribeState(state) + ")";
                return;
            }

            var now = DateTime.UtcNow;
            var name = state?.GetType().Name ?? "none";
            if (name != _stateName)
            {
                _stateName = name;
                _stateSince = now;
                _closeAttempts = 0;
                return;
            }

            var inState = (now - _stateSince).TotalSeconds;
            if (state is MissionState)
            {
                _endRequested = false;
                _endForced = false;
                Enter(Step.Leaving);
                return;
            }

            if (state is PartyState)
            {
                if (inState < ScreenGraceSeconds) return;
                if (_closeAttempts++ < 3) global::Helpers.PartyScreenHelper.CloseScreen(true, true);
                else Game.Current.GameStateManager.PopState(0);
                _screensClosed++;
                return;
            }

            if (state is InventoryState)
            {
                if (inState < ScreenGraceSeconds) return;
                if (_closeAttempts++ < 3) global::Helpers.InventoryScreenHelper.CloseScreen(true);
                else Game.Current.GameStateManager.PopState(0);
                _screensClosed++;
                return;
            }

            if (state is TaleWorlds.CampaignSystem.GameState.PortState)
            {
                // Won ships are shown in the harbour's window.
                if (inState < ScreenGraceSeconds) return;
                Game.Current.GameStateManager.PopState(0);
                _screensClosed++;
                return;
            }

            if (!(state is MapState)) return;

            var encounter = PlayerEncounter.Current;
            var menu = Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId;
            var signature = (encounter != null ? encounter.EncounterState.ToString() : "-") + "|" + (menu ?? "-");
            if (signature != _signature)
            {
                _signature = signature;
                _signatureSince = now;
                return;
            }

            var still = (now - _signatureSince).TotalSeconds;
            var main = MobileParty.MainParty;
            if (_siege != null && !_siege.Lifted && main?.BesiegerCamp != null)
            {
                if (still < (encounter != null ? SettleSeconds : MenuSettleSeconds)) return;
                Log.Info(Tag + "lifting the siege (encounter " + (encounter != null ? encounter.EncounterState.ToString() : "none") + ", menu " +
                         (menu ?? "none") + ") as the siege menu's \"Leave\" does.");
                _siege.Lift();
                _signature = null;
                return;
            }

            if (_siege != null && encounter == null && main?.CurrentSettlement != null)
            {
                if (still < MenuSettleSeconds) return;
                Log.Info(Tag + "leaving " + main.CurrentSettlement.Name + " (the party is inside after the assault).");
                LeaveSettlementAction.ApplyForParty(main);
                _signature = null;
                return;
            }

            if (encounter != null)
            {
                // The post-battle flow stopped where the player would have to choose (or the battle was not decided).
                if (still < SettleSeconds) return;
                Log.Info(Tag + "ending the encounter (state " + encounter.EncounterState + ", menu " + (menu ?? "none") + ") as \"Leave\" does.");
                _finishedEncounter = true;
                PlayerEncounter.Finish(true);
                _signature = null;
                return;
            }

            if (menu != null)
            {
                if (still < MenuSettleSeconds) return;
                GameMenu.ExitToLast();
                _signature = null;
                return;
            }

            if (Hero.MainHero != null && Hero.MainHero.IsPrisoner)
            {
                Fatal = "battle " + _number + ": the main hero was taken prisoner";
                return;
            }

            if (AutotestAdditions.HoldForPromotion()) return;
            Complete();
        }

        private void Complete()
        {
            var notes = new List<string>();
            if (_screensClosed > 0) notes.Add(_screensClosed + " post-battle screen(s) closed");
            if (_finishedEncounter) notes.Add("encounter ended by the test");
            if (_siege != null) notes.Add(_siege.Finish());
            if (_coop && _coopKey != null)
            {
                var men = MobileParty.MainParty?.MemberRoster;
                notes.Add("the party came back with " + (men == null ? "?" : men.TotalManCount + " men, " + men.TotalWounded + " of them wounded"));
                SnsNet.Query(AutotestServe.BattleTopic, AutotestServe.EndBattle + ":" + _number);
                _enemy = null;
            }

            try
            {
                if (_enemy != null && _enemy.IsActive)
                {
                    DestroyPartyAction.Apply(null, _enemy);
                    notes.Add("surviving opponents removed");
                }
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "removing the opposing party");
            }

            try
            {
                var main = MobileParty.MainParty;
                if (AutotestSea.ComeAshore(main, !_coop) is string ashore) notes.Add(ashore);
                if (_original != null && main != null) notes.Add("player party restored (" + _original.Restore(main) + " test men taken away)");
                var hero = Hero.MainHero;
                if (hero != null) hero.HitPoints = hero.MaxHitPoints;
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "restoring the player's party");
            }

            if (_logic != null)
            {
                foreach (var side in new[] { _logic.Attackers, _logic.Defenders })
                {
                    _agentsSpawned += side.Spawned;
                    _killedTotal += side.Killed;
                    _woundedTotal += side.Wounded;
                    _routedTotal += side.Routed;
                }
            }

            if (_squad != null)
            {
                var squadNote = _squad.Note ?? "squad test not judged (the battle ended first)";
                notes.Add(squadNote);
                if (squadNote.Contains("FAILED")) _checksFailed++;
            }
            else if (AutotestSides.Enabled && !IsSiege)
            {
                if (_logic != null) notes.Add(AutotestSides.Result(_outcome ?? "not decided", _logic.For(_playerSide), _logic.For(_playerSide == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker)));
            }
            else if (Sea)
            {
                if (_rts != null)
                {
                    notes.Add(_rts.Note);
                    if (_rts.Failure != null) _checksFailed++;
                }

                notes.Add(_seaInCoop ? "co-op would count it as a battle" : "co-op battle FAILED (co-op would not count it as a battle: no RTS camera)");
                if (!_seaInCoop) _checksFailed++;
                AddPickupGuardNote(notes);
                notes.Add(SpearsFirstLogic.LastSummary ?? "spears first: no summary");
                notes.Add(VeteranCohesionLogic.LastSummary ?? "veteran cohesion: no summary");
                notes.Add(StraySpawnLogic.LastMoved == 0 ? "no soldier moved by the stray-spawn repair" : "stray spawn FAILED (" + StraySpawnLogic.LastMoved + " soldier(s) moved at sea)");
                if (StraySpawnLogic.LastMoved > 0) _checksFailed++;
            }
            else if (AutotestPerf.Enabled && !IsSiege)
            {
                notes.Add(BattlePerfLogic.LastReport ?? "no [perf] line (fewer than 30 measured battle frames)");
            }
            else
            {
                if (!IsSiege)
                {
                    notes.Add(_groupNote ?? "no control-group check");
                    notes.Add(_crashNote ?? "no crash test");
                    if (_groupNote != null && _groupNote.Contains("FAILED")) _checksFailed++;
                    if (_crashNote != null && _crashNote.Contains("FAILED")) _checksFailed++;
                }

                if (_rts != null)
                {
                    notes.Add(_rts.Note);
                    if (_rts.Failure != null) _checksFailed++;
                }

                notes.Add("cleave by every agent: " + CleaveDamageModel.Stats());
                notes.Add(SpearsFirstLogic.LastSummary ?? "spears first: no summary (off, or no battle logic)");
                notes.Add(VeteranCohesionLogic.LastSummary ?? "veteran cohesion: no summary (off, or no battle logic)");
                if (_coop) notes.Add(BattlePerfLogic.LastReport ?? "no [perf] line (fewer than 30 measured battle frames)");
                if (_stray != null)
                {
                    var strayNote = _stray.Note ?? "stray spawn not run";
                    notes.Add(strayNote);
                    if (strayNote.Contains("FAILED")) _checksFailed++;
                }

                AddPickupGuardNote(notes);
            }

            if (_siege != null) AddSiegeNotes(notes);

            if (_logic != null)
            {
                // Arrow logistics is gone (1.4.0): every soldier starts with full stacks, as in the base game (a loaded
                // crossbow's bolt counts as in the quiver).
                notes.Add(_logic.AmmoShort == 0
                    ? "quivers full at spawn (" + _logic.AmmoCarriers + " soldier(s) with arrows, bolts or throwing weapons)"
                    : "quivers FAILED (" + _logic.AmmoShort + " of " + _logic.AmmoCarriers + " soldier(s) started short, e.g. " + _logic.AmmoShortExample + ")");
                if (_logic.AmmoShort > 0) _checksFailed++;
            }

            if (_failure == null) _run++;
            else _failed++;
            LogBattle(notes);
            ResetBattle();
            Enter(Step.Between);
        }

        private int _captives;

        private void TickBetween()
        {
            if (StepSeconds < BetweenSeconds) return;
            // A captured lord has his say after the battle; its window keeps the next mission from loading.
            var talk = Campaign.Current?.ConversationManager;
            if (talk != null && talk.IsConversationInProgress)
            {
                // One lord is told that they are a prisoner, the next gets no answer.
                var capture = talk.CurOptions?.FindIndex(o => o.Id == "talk_lord_defeat_to_lord_capture") ?? -1;
                if (capture >= 0 && _captives++ % 2 == 0)
                {
                    Log.Info(Tag + "a captured lord is told so.");
                    talk.DoOption(capture);
                    return;
                }

                talk.EndConversation();
                return;
            }

            if (_number >= _total)
            {
                Log.Info("[autotest] battles finished: " + Summary + " (" + Totals + "), errors so far " + Log.ErrorCount + ".");
                if (AutotestSides.Enabled) AutotestSides.LogTable();
                SpearsFirstLogic.MeasureOnly = false;
                VeteranCohesionLogic.MeasureOnly = false;
                CoopPickupGuardLogic.ForceForTest = false;
                CoopPickupGuardLogic.CountForTest = false;
                Enter(Step.Finished);
                return;
            }

            _number++;
            Log.Info(Tag + "preparing" + (IsSiege ? " (siege assault)." : "."));
            Enter(Step.Prepare);
        }

        // ------------------------------------------------------------------ helpers

        private void Enter(Step step)
        {
            _step = step;
            _stepSince = DateTime.UtcNow;
            _stepErrors = 0;
        }

        private void Fail(string reason)
        {
            if (_failure == null) _failure = reason;
            _awaitingMission = false;
            Log.Warn(Tag + reason + "; cleaning up.");
            _endRequested = false;
            Enter(Step.Leaving);
        }

        private void ResetBattle()
        {
            _failure = null;
            _outcome = null;
            _coopKey = null;
            _meetingAsked = default;
            _engageAsked = 0;
            _answeredAt = default;
            _enemy = null;
            _enemyClan = null;
            _logic = null;
            _awaitingMission = false;
            _playerMen = _enemyMen = _playerParties = _enemyParties = 0;
            _missionSince = _decidedSince = _brokenSince = _lastCharge = _teamSetupSince = _deployRequestedAt = default;
            _missionClosed = false;
            _errorsAtMission = 0;
            _battleMissionErrors = -1;
            _missionRealSeconds = -1;
            _missionTime = -1;
            _fastForwardSeen = false;
            _perfStart = default;
            _perfSize = 0;
            _chargeOrders = 0;
            _endRequested = _endForced = false;
            _stateName = null;
            _closeAttempts = 0;
            _screensClosed = 0;
            _signature = null;
            _finishedEncounter = false;
            CleaveDamageModel.TestEveryAgent = false;
            CoopPickupGuardLogic.ForceForTest = false;
            _crashTestAt = default;
            _crashCheckAt = -1f;
            _crashRider = _crashHorse = null;
            _crashNote = null;
            _groupNote = null;
            _squad = null;
            _siege = null;
            _stray = null;
            _rts = null;
            _handStone = null;
            _strayAt = _handStoneAt = _siegeUntil = default;
            _siegeCharges = false;
            _troopsChosen = false;
            _seaShotAt = default;
        }

        /// <summary>The test army, picked once for the run; false (and the battle failed) when no troops were found.</summary>
        private bool EnsureArmy()
        {
            if (_army == null)
            {
                _army = AutotestArmy.Pick();
                Log.Info("[autotest] battle army (opponents get " + (int)(AutotestArmy.EnemyShare * 100) + "%): " + _army.Describe() + ".");
                var missing = _army.MissingKinds;
                if (missing != null) Log.Warn("[autotest] no troops found for: " + missing + "; the battles run without them.");
            }

            if (!_army.IsEmpty) return true;
            Fail("no culture troops found for the test army");
            return false;
        }

        /// <summary>Siege assault: the whole test army joins the player's party, which besieges a town (see AutotestSiege).</summary>
        private void PrepareSiege(MobileParty main, Hero hero)
        {
            if (!EnsureArmy()) return;
            hero.HitPoints = hero.MaxHitPoints;
            _army.AddTo(main.MemberRoster, 1f);
            SiegeAmmoLogic.LastSummary = null;
            SiegeAmmoLogic.LastPiles = SiegeAmmoLogic.LastEngines = 0;
            HandStoneLogic.LastSummary = null;
            _siege = new AutotestSiege();
            var problem = _siege.Start(main);
            _playerSide = BattleSideEnum.Attacker;
            Log.Info(Tag + _siege.Describe() + (problem == null ? "; opening the siege menu." : "; " + problem + "."));
            if (problem != null)
            {
                Fail(problem);
                return;
            }

            Enter(Step.Attack);
        }

        /// <summary>Siege assault: the siege menu's "Lead an assault", the way the player's click runs it.</summary>
        private void TickSiegeMenu(GameState state)
        {
            var context = Campaign.Current?.CurrentMenuContext;
            var menu = context?.GameMenu;
            if (!(state is MapState) || menu == null || menu.StringId != "menu_siege_strategies")
            {
                if (StepSeconds > MenuCapSeconds)
                    Fail("the siege menu did not open (" + AutotestFeature.DescribeState(state) + ", menu " + (menu?.StringId ?? "none") + ")");
                return;
            }

            var assault = menu.MenuOptions.FirstOrDefault(o => o.IdString == "menu_siege_strategies_lead_assault");
            if (assault == null)
            {
                Fail("the siege menu has no \"Lead an assault\" option (options: " + string.Join(", ", menu.MenuOptions.Select(o => o.IdString)) + ")");
                return;
            }

            if (!assault.GetConditionsHold(Game.Current, context) || !assault.IsEnabled)
            {
                Fail("\"Lead an assault\" is not available (" + (assault.Tooltip?.ToString() ?? "no reason given") + ")");
                return;
            }

            _awaitingMission = true;
            assault.RunConsequence(context);
            Log.Info(Tag + "chose \"Lead an assault\" in the siege menu.");
            Enter(Step.Loading);
        }

        /// <summary>Siege assault: the men and parties on each side of the assault's map event.</summary>
        private void NoteSiegeSides()
        {
            var battle = MapEvent.PlayerMapEvent;
            if (battle == null) return;
            var enemySide = _playerSide == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker;
            _playerMen = battle.GetNumberOfInvolvedMen(_playerSide);
            _enemyMen = battle.GetNumberOfInvolvedMen(enemySide);
            _playerParties = battle.PartiesOnSide(_playerSide).Count;
            _enemyParties = battle.PartiesOnSide(enemySide).Count;
        }

        /// <summary>
        /// Siege assault: the player's formations go to the AI, as "Delegate command" on the order screen does; if none
        /// takes it, they are charged instead (and charged again through the battle, as in a field battle).
        /// </summary>
        private string DelegateToAi(Team team)
        {
            if (team == null) return "no player team to delegate";
            team.DelegateCommandToAI();
            var controlled = team.FormationsIncludingEmpty.Count(f => f.CountOfUnits > 0 && f.IsAIControlled);
            if (controlled > 0) return "command delegated to the AI (" + controlled + " formation(s) AI-controlled)";
            _siegeCharges = true;
            return "command NOT delegated (no formation took it); Charge ordered to " + Charge(team, false) + " formation(s) instead";
        }

        /// <summary>The stray-spawn test: its soldier built a few seconds into the fight, checked two mission seconds later.</summary>
        private void TickStray(Mission mission, DateTime now)
        {
            if (_stray == null) return;
            try
            {
                if (_strayAt != default && now >= _strayAt)
                {
                    _strayAt = default;
                    _stray.Spawn(mission);
                }

                _stray.Tick(mission);
            }
            catch (Exception ex)
            {
                _strayAt = default;
                _stray = null;
                _checksFailed++;
                Log.Error("dev.autotest", ex, "stray-spawn test");
            }
        }

        /// <summary>The hand-stone test (sieges): its stone dropped a few seconds into the fight, checked two mission seconds later.</summary>
        private void TickHandStone(Mission mission, DateTime now)
        {
            try
            {
                if (_handStoneAt != default && now >= _handStoneAt)
                {
                    _handStoneAt = default;
                    _handStone.Throw(mission);
                }

                _handStone.Tick(mission);
            }
            catch (Exception ex)
            {
                _handStoneAt = default;
                _handStone = null;
                _checksFailed++;
                Log.Error("dev.autotest", ex, "hand-stone test");
            }
        }

        /// <summary>
        /// Co-op pickup guard (DECISIONS CO34): in a guarded battle the guard must have switched soldiers off and none of
        /// them may pick anything up; the comparison battles only report their pickups.
        /// </summary>
        private void AddPickupGuardNote(List<string> notes)
        {
            var summary = CoopPickupGuardLogic.LastSummary;
            string note;
            if (summary == null) note = "pickup guard FAILED (no summary: the guard did not run in the battle)";
            else if (!CoopPickupGuardLogic.LastGuarded) note = "pickup guard off: " + summary;
            else if (CoopPickupGuardLogic.LastSwitchedOff == 0 || CoopPickupGuardLogic.LastPickupsBySwitchedOff > 0) note = "pickup guard FAILED (" + summary + ")";
            else note = "pickup guard PASS (" + summary + ")";
            notes.Add(note);
            if (note.Contains("FAILED")) _checksFailed++;
        }

        /// <summary>Siege assault: the siege features' summaries, and their checks.</summary>
        private void AddSiegeNotes(List<string> notes)
        {
            if (_missionSince == default) return;
            var ammo = SiegeAmmoLogic.LastSummary;
            string ammoNote;
            if (ammo == null) ammoNote = "siege ammunition FAILED (it did not run in the assault)";
            else if (SiegeAmmoLogic.LastPiles + SiegeAmmoLogic.LastEngines == 0) ammoNote = "siege ammunition FAILED (nothing raised: " + ammo + ")";
            else if (_siege.EnginesBuilt > 0 && SiegeAmmoLogic.LastEngines == 0)
                ammoNote = "siege ammunition FAILED (" + _siege.EnginesBuilt + " defender engine(s) built, none raised: " + ammo + ")";
            else ammoNote = "siege ammunition PASS (" + ammo + ")";
            notes.Add(ammoNote);
            if (ammoNote.Contains("FAILED")) _checksFailed++;
            if (HandStoneSplashPatch.Installed)
            {
                var stoneNote = _handStone?.Note ?? "hand-stone test not run";
                notes.Add(stoneNote);
                if (stoneNote.Contains("FAILED")) _checksFailed++;
                notes.Add("hand-thrown stones in the battle: " + (HandStoneLogic.LastSummary ?? "none landed among men"));
            }
            else
            {
                notes.Add("hand-thrown stones FAILED (the splash hook is not installed)");
                _checksFailed++;
            }

            notes.Add("siege watch: " + StraySpawnLogic.LastStallLines + " stall line(s) logged");
        }

        /// <summary>
        /// Horse-crash check: a few seconds into the fight one mounted AI rider's horse is crashed as the worst case (no
        /// protection, a sure throw); a moment later the rider must be on foot and the horse hurt.
        /// </summary>
        private void TickCrashTest(Mission mission, DateTime now)
        {
            try
            {
                if (_crashTestAt != default && now >= _crashTestAt)
                {
                    _crashTestAt = default;
                    var logic = HorseCrashLogic.Current;
                    var rider = logic == null ? null : FindCrashRider(mission);
                    if (rider == null)
                    {
                        _crashNote = logic == null ? "crash test FAILED (no crash logic in the mission)" : "crash test skipped (no mounted rider)";
                        if (logic == null) Log.Warn(Tag + _crashNote + ".");
                        else Log.Info(Tag + _crashNote + ".");
                        return;
                    }

                    _crashRider = rider;
                    _crashHorse = rider.MountAgent;
                    _crashHealthBefore = _crashHorse.Health;
                    var done = logic.ForceTestCrash(rider);
                    _crashCheckAt = mission.CurrentTime + CrashCheckMissionSeconds;
                    _crashNote = "crash test not checked (the battle ended first)";
                    Log.Info(Tag + "crash test on " + (rider.Character?.Name?.ToString() ?? "a rider") + ": " + (done ?? "nothing done") + ".");
                }

                if (_crashCheckAt < 0f || mission.CurrentTime < _crashCheckAt) return;

                // The crash logic looks at the rider exactly 1.5 s after the throw, in its own mission tick; this check
                // runs on the slower campaign tick, by when a thrown AI rider may be back on the same horse.
                var onFoot = HorseCrashLogic.Current?.LastTestThrowOnFoot;
                if (onFoot == null && mission.CurrentTime < _crashCheckAt + CrashCheckGraceSeconds) return;
                _crashCheckAt = -1f;
                if (onFoot == null)
                {
                    _crashNote = _crashRider == null || !_crashRider.IsActive()
                        ? "crash test inconclusive (the rider died)"
                        : "crash test FAILED (the crash logic never checked the throw)";
                }
                else
                {
                    var thrown = onFoot.Value;
                    var hurt = _crashHorse != null && (!_crashHorse.IsActive() || _crashHorse.Health < _crashHealthBefore);
                    _crashNote = "crash test " + (thrown && hurt ? "PASS" : "FAILED") + " (rider " + (thrown ? "on foot" : "STILL MOUNTED") +
                                 " 1.5 s after the throw, horse " + (hurt ? "hurt" : "NOT HURT") + ")";
                }

                if (_crashNote.Contains("FAILED")) Log.Warn(Tag + _crashNote + ".");
                else Log.Info(Tag + _crashNote + ".");
                _crashRider = _crashHorse = null;
            }
            catch (Exception ex)
            {
                _crashTestAt = default;
                _crashCheckAt = -1f;
                _crashNote = "crash test FAILED (exception)";
                Log.Error("dev.autotest", ex, "crash test");
            }
        }

        /// <summary>An active AI rider on a live horse, the player's side first.</summary>
        private static Agent FindCrashRider(Mission mission)
        {
            Agent fallback = null;
            foreach (var agent in mission.Agents)
            {
                if (agent == null || !agent.IsHuman || !agent.IsActive() || agent.IsMainAgent) continue;
                if (agent.Controller != AgentControllerType.AI) continue;
                var horse = agent.MountAgent;
                if (horse == null || !horse.IsActive()) continue;
                if (agent.Team != null && agent.Team == mission.PlayerTeam) return agent;
                if (fallback == null) fallback = agent;
            }

            return fallback;
        }

        /// <summary>Notes the mission time and real duration of the battle (once per battle).</summary>
        private void RecordMission(Mission mission)
        {
            if (mission == null || _missionSince == default || _missionTime >= 0) return;
            _missionTime = mission.CurrentTime;
            _missionRealSeconds = (DateTime.UtcNow - _missionSince).TotalSeconds;
        }

        /// <summary>The battle mission has closed: notes its real duration and the errors logged while it was open.</summary>
        private void NoteMissionClosed()
        {
            if (_missionSince == default || _missionClosed) return;
            _missionClosed = true;
            if (_missionRealSeconds < 0) _missionRealSeconds = (DateTime.UtcNow - _missionSince).TotalSeconds;
            _battleMissionErrors = Log.ErrorCount - _errorsAtMission;
            _missionErrors += _battleMissionErrors;
        }

        /// <summary>The mod's mission behaviours in the mission (the test's own statistics logic left out).</summary>
        private static List<string> ModMissionLogics(Mission mission)
        {
            var assembly = typeof(AutotestBattles).Assembly;
            return mission.MissionBehaviors.Where(b => b != null && b.GetType().Assembly == assembly && !(b is AutotestBattleLogic))
                .Select(b => b.GetType().Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        }

        private string Outcome(Mission mission)
        {
            var result = mission.MissionResult ?? _logic?.Result;
            if (result != null && result.PlayerVictory) return result.EnemyRetreated ? "VICTORY (enemy routed)" : "VICTORY";
            if (result != null && result.PlayerDefeated) return "DEFEAT";
            var end = mission.GetMissionBehavior<BattleEndLogic>();
            if (end != null && end.PlayerVictory) return "VICTORY";
            if (end != null && end.EnemyVictory) return "DEFEAT";
            return "ENDED (no result)";
        }

        /// <summary>Leaves a decided battle as the end-of-battle prompt does; ends the mission directly if that is refused.</summary>
        private static void RequestExit(Mission mission)
        {
            var end = mission.GetMissionBehavior<BattleEndLogic>();
            var result = end != null ? end.TryExit() : BattleEndLogic.ExitResult.False;
            if (result != BattleEndLogic.ExitResult.True) mission.EndMission();
        }

        /// <summary>Charge for the player's formations (only those not charging already when <paramref name="idleOnly"/>).</summary>
        private int Charge(Team team, bool idleOnly)
        {
            var orders = team?.PlayerOrderController;
            if (orders == null) return 0;
            var targets = team.FormationsIncludingEmpty.Where(f => f.CountOfUnits > 0 && (!idleOnly || !IsCharging(f))).ToList();
            if (targets.Count == 0) return 0;
            orders.ClearSelectedFormations();
            foreach (var formation in targets) orders.SelectFormation(formation);
            if (Mission.Current?.IsNavalBattle == true) orders.SetOrder(OrderType.Advance); // the ships engage; Charge is for the men on deck
            orders.SetOrder(OrderType.Charge);
            orders.ClearSelectedFormations();
            _chargeOrders++;
            return targets.Count;
        }

        private static bool IsCharging(Formation formation)
        {
            var kind = formation.GetReadonlyMovementOrderReference().OrderEnum;
            return kind == MovementOrder.MovementOrderEnum.Charge || kind == MovementOrder.MovementOrderEnum.ChargeToTarget;
        }

        private static void KeepPlayerAgentSafe(Mission mission, bool handToAi)
        {
            var main = mission.MainAgent;
            if (main == null || !main.IsActive()) return;
            if (main.CurrentMortalityState != Agent.MortalityState.Invulnerable) main.SetMortalityState(Agent.MortalityState.Invulnerable);
            if (handToAi && main.Controller == AgentControllerType.Player) main.Controller = AgentControllerType.AI;
        }

        /// <summary>No active, non-fleeing man left on the player's side except the player agent, and no reinforcements.</summary>
        private static bool PlayerSideBroken(Mission mission)
        {
            var side = mission.PlayerTeam?.Side ?? BattleSideEnum.None;
            if (side == BattleSideEnum.None) return false;
            var main = mission.MainAgent;
            foreach (var team in mission.Teams)
            {
                if (team.Side != side) continue;
                foreach (var agent in team.ActiveAgents)
                {
                    if (agent != main && agent.IsHuman && agent.IsActive() && !agent.IsRunningAway) return false;
                }
            }

            var spawn = mission.GetMissionBehavior<DefaultBattleMissionAgentSpawnLogic>();
            if (spawn == null) return true;
            var remaining = side == BattleSideEnum.Attacker ? spawn.NumberOfRemainingAttackerTroops : spawn.NumberOfRemainingDefenderTroops;
            return remaining <= 0;
        }

        private static string DescribeFormations(Team team)
        {
            if (team == null) return "none (no player team)";
            var parts = team.FormationsIncludingEmpty.Where(f => f.CountOfUnits > 0)
                .Select(f => ((int)f.FormationIndex + 1) + " " + f.FormationIndex + " " + f.CountOfUnits).ToList();
            return parts.Count == 0 ? "none" : string.Join(", ", parts);
        }

        private static int CountLancers(Team team)
        {
            if (team == null) return 0;
            var count = 0;
            foreach (var agent in team.ActiveAgents)
            {
                if (agent.IsHuman && agent.HasMount && AutotestArmy.HasCouchableLance(agent)) count++;
            }

            return count;
        }

        /// <summary>
        /// Exercises the control-group presets: crossbowmen into group 5 and lancers into group 8 (both would otherwise
        /// share a group with archers and other cavalry). Only in memory, for this throw-away campaign: the presets are
        /// saved only from their own screen, which the test never opens.
        /// </summary>
        private void SetControlGroupPresets()
        {
            try
            {
                var preset = ScarcityAndSteel.Features.ControlGroups.PresetStore.Current;
                if (preset == null || preset.Count > 0)
                {
                    Log.Info("[autotest] control-group presets left alone (" + (preset == null ? "no preset store" : preset.Count + " already set") + ").");
                    return;
                }

                var crossbowmen = _army.Troops(TestTroopKind.Crossbowman).ToList();
                var lancers = _army.Troops(TestTroopKind.Lancer).ToList();
                foreach (var troop in crossbowmen) preset.Set(troop.StringId, 5);
                foreach (var troop in lancers) preset.Set(troop.StringId, 8);
                if (crossbowmen.Count > 0) _presetGroups.Add(5);
                if (lancers.Count > 0) _presetGroups.Add(8);
                Log.Info("[autotest] control-group presets for this test campaign (in memory only): " + crossbowmen.Count +
                         " crossbowman type(s) to group 5, " + lancers.Count + " lancer type(s) to group 8.");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "setting control-group presets");
            }
        }

        /// <summary>
        /// The test presets in force after deployment: every group they fill (5 for crossbowmen, 8 for lancers) has troops.
        /// </summary>
        private string CheckControlGroups(Team team)
        {
            if (_presetGroups.Count == 0) return "control groups not checked (no test presets)";
            if (team == null || !team.IsPlayerGeneral) return "control groups not checked (the player is not the general)";
            var parts = new List<string>();
            var ok = true;
            foreach (var group in _presetGroups)
            {
                var index = ScarcityAndSteel.Core.ControlGroups.ControlGroupPreset.FormationIndex(group);
                var count = index < 0 ? 0 : team.GetFormation((FormationClass)index)?.CountOfUnits ?? 0;
                if (count == 0) ok = false;
                parts.Add("group " + group + " " + count);
            }

            var note = "control groups " + (ok ? "PASS" : "FAILED") + " (" + string.Join(", ", parts) + ")";
            if (ok) Log.Info(Tag + note + ".");
            else Log.Warn(Tag + note + ".");
            return note;
        }

        private void LogBattle(List<string> notes)
        {
            var player = _logic?.For(_playerSide);
            var enemy = _logic?.For(_playerSide == BattleSideEnum.Attacker ? BattleSideEnum.Defender : BattleSideEnum.Attacker);
            var line = new StringBuilder(Tag);
            line.Append(_failure == null ? _outcome ?? "ENDED" : "FAILED (" + (_outcome != null ? _outcome + ": " : string.Empty) + _failure + ")");
            if (_missionRealSeconds >= 0) line.Append(" after " + Seconds(_missionRealSeconds) + " s real");
            if (_missionTime >= 0) line.Append(" (mission time " + Seconds(_missionTime) + " s" + (_fastForwardSeen ? ", fast-forward" : ", no fast-forward") + ")");
            line.Append("; player side " + _playerMen + " men" + (player != null ? " (" + player + ")" : string.Empty));
            line.Append("; opponents " + _enemyMen + " men" + (enemy != null ? " (" + enemy + ")" : string.Empty));
            if (_logic != null) line.Append("; horses " + _logic.Horses + " (" + _logic.HorsesKilled + " killed)");
            line.Append("; " + _chargeOrders + " charge order(s)");
            if (_battleMissionErrors >= 0) line.Append("; " + _battleMissionErrors + " error(s) logged in the mission");
            if (notes.Count > 0) line.Append("; " + string.Join(", ", notes));
            line.Append("; errors so far " + Log.ErrorCount + ".");
            Log.Info(line.ToString());
        }

        private static string Seconds(double value) =>
            value < 0 ? "?" : value.ToString("0", CultureInfo.InvariantCulture);
    }
}
