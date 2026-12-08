using System;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.CampaignSystem.Party;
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
    /// It never saves. In a Coop server process it only observes (Coop creates the campaign) and quits after N days.
    /// </summary>
    public sealed class AutotestFeature : Feature
    {
        private const float StepInterval = 0.4f;
        private const double MaxRealMinutes = 60;

        private static readonly bool IsActive = HasFlag("/sns_autotest");
        private static readonly int TargetDays = ReadIntArg("/sns_autotest_days:", 30);

        private Phase _phase = Phase.WaitForMenu;
        private float _cooldown;
        private float _phaseSeconds;
        private DateTime _startedUtc;
        private double _startDay = -1;
        private int _lastLoggedDay = -1;
        private int _creationSteps;
        private int _inquiriesClosed;
        private int _escapeMenusClosed;
        private double _lastProgressDay = -1;
        private DateTime _lastProgressUtc;
        private bool _stallReported;

        /// <summary>Campaign time standing still this long (real seconds) is reported once in the log.</summary>
        private const double StallReportSeconds = 120;

        /// <summary>Campaign time standing still this long (real seconds) ends the run as a failure.</summary>
        private const double StallFailSeconds = 600;

        private enum Phase
        {
            WaitForMenu,
            StartingGame,
            Running,
            Done
        }

        public override string Id => "dev.autotest";

        public override string Describe() => IsActive ? "soak test active, phase " + _phase : null;

        public override void OnApplicationTick(float dt)
        {
            if (!IsActive || _phase == Phase.Done) return;
            if (_startedUtc == default) _startedUtc = DateTime.UtcNow;
            _phaseSeconds += dt;
            _cooldown -= dt;
            if (_cooldown > 0) return;
            _cooldown = StepInterval;

            if ((DateTime.UtcNow - _startedUtc).TotalMinutes > MaxRealMinutes)
            {
                Finish("TIMEOUT after " + MaxRealMinutes + " real minutes in phase " + _phase);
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
                    else if (state is InitialState && _phaseSeconds > 3)
                    {
                        Enter(Phase.StartingGame, "starting a new sandbox campaign");
                        MBGameManager.StartNewGame(new SandBox.SandBoxGameManager(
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

                    if (_phaseSeconds > 600) Finish("STUCK starting the campaign (state " + state?.GetType().Name + ")");
                    break;

                case Phase.Running:
                    TickRunning(state);
                    break;
            }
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
            if (campaign == null || !(state is TaleWorlds.CampaignSystem.GameState.MapState))
            {
                if (_startDay >= 0 && _phaseSeconds > 900) Finish("STUCK outside the map (state " + state?.GetType().Name + ")");
                return;
            }

            if (_startDay < 0)
            {
                _startDay = CampaignTime.Now.ToDays;
                _phaseSeconds = 0;
                if (MobileParty.MainParty != null && !NetworkRole.IsCoopServer)
                    MobileParty.MainParty.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow(TargetDays + 60));
                Log.Info("[autotest] running " + TargetDays + " days at fast-forward from day " + _startDay.ToString("0.0", CultureInfo.InvariantCulture));
                LogSnapshot("start");
                _lastProgressDay = _startDay;
                _lastProgressUtc = DateTime.UtcNow;
            }

            if (InformationManager.IsAnyInquiryActive())
            {
                InformationManager.HideInquiry();
                _inquiriesClosed++;
            }

            // The map screen opens the Esc menu (pausing the campaign) whenever the game window loses focus
            // (BannerlordConfig.StopGameOnFocusLost). Close it instead of changing the player's option, which the game
            // saves on exit.
            var mapScreen = NetworkRole.IsCoopServer ? null : SandBox.View.Map.MapScreen.Instance;
            if (mapScreen != null && mapScreen.IsEscapeMenuOpened)
            {
                mapScreen.CloseEscapeMenu();
                _escapeMenusClosed++;
                if (_escapeMenusClosed == 1) Log.Info("[autotest] closed the Esc menu the game opened (window lost focus); later ones are only counted.");
            }

            if (CheckStall(state)) return;

            if (!NetworkRole.IsCoopServer && campaign.TimeControlMode != CampaignTimeControlMode.UnstoppableFastForward)
                campaign.TimeControlMode = CampaignTimeControlMode.UnstoppableFastForward;

            var elapsed = CampaignTime.Now.ToDays - _startDay;
            var day = (int)Math.Floor(elapsed);
            if (day > _lastLoggedDay)
            {
                _lastLoggedDay = day;
                LogSnapshot("day " + day);
            }

            if (elapsed >= TargetDays) Finish(null);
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
                Log.Warn("[autotest] campaign time has not moved for " + (int)stalled + " real seconds: " + DescribeStall(state));
            }

            if (stalled < StallFailSeconds) return false;
            Finish("STALLED: campaign time did not move for " + (int)stalled + " real seconds (" + DescribeStall(state) + ")");
            return true;
        }

        private static string DescribeStall(GameState state)
        {
            try
            {
                var campaign = Campaign.Current;
                var main = MobileParty.MainParty;
                var map = NetworkRole.IsCoopServer ? null : SandBox.View.Map.MapScreen.Instance;
                return "state " + (state?.GetType().Name ?? "none") +
                       ", top screen " + (TaleWorlds.ScreenSystem.ScreenManager.TopScreen?.GetType().Name ?? "none") +
                       ", time control " + (campaign != null ? campaign.TimeControlMode.ToString() : "n/a") +
                       ", Esc menu " + (map != null && map.IsEscapeMenuOpened) +
                       ", inquiry " + InformationManager.IsAnyInquiryActive() +
                       ", game menu " + (campaign?.CurrentMenuContext?.GameMenu?.StringId ?? "none") +
                       ", player in " + (main?.CurrentSettlement?.Name?.ToString() ?? "the field") +
                       ", player map event " + (main?.MapEvent != null);
            }
            catch (Exception ex)
            {
                return "description failed: " + ex.Message;
            }
        }

        private static void LogSnapshot(string label)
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
                         " (limit " + (player?.Party.PartySizeLimit ?? 0) + "), errors so far " + Log.ErrorCount + ".");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "snapshot");
            }
        }

        private void Enter(Phase phase, string why)
        {
            _phase = phase;
            _phaseSeconds = 0;
            Log.Info("[autotest] " + phase + ": " + why);
        }

        private void Finish(string failure)
        {
            _phase = Phase.Done;
            var days = _startDay >= 0 ? CampaignTime.Now.ToDays - _startDay : 0;
            var minutes = (DateTime.UtcNow - _startedUtc).TotalMinutes;
            if (_startDay >= 0) LogSnapshot("end");
            var verdict = failure == null && Log.ErrorCount == 0 ? "PASS" : "FAIL";
            Log.Info("[autotest] RESULT " + verdict + ": " + days.ToString("0.0", CultureInfo.InvariantCulture) + " in-game days in " +
                     minutes.ToString("0.0", CultureInfo.InvariantCulture) + " real minutes, " + Log.ErrorCount + " errors, " +
                     _inquiriesClosed + " pop-ups closed, " + _escapeMenusClosed + " Esc menus closed, " + _blockedSaves +
                     " save attempts blocked, Harmony " + FeatureHost.PatchClassesApplied + " ok / " +
                     FeatureHost.PatchClassesFailed + " failed" + (failure != null ? ", " + failure : string.Empty) + ".");
            try
            {
                TaleWorlds.Engine.Utilities.QuitGame();
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "quit");
            }
        }

        private static bool HasFlag(string flag)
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
        /// campaign's SaveHandler (autosave, forced autosave, quick save, save as) is blocked.
        /// </summary>
        public override void OnLoad(Harmony harmony)
        {
            if (!IsActive) return;
            Log.Info("[autotest] enabled: " + TargetDays + " days. All saving is blocked in this session.");
            var block = new HarmonyMethod(AccessTools.Method(typeof(AutotestFeature), nameof(BlockSave)));
            foreach (var name in new[] { "TryAutoSave", "ForceAutoSave", "SignalAutoSave", "QuickSaveCurrentGame", "SaveAs" })
            {
                var target = AccessTools.Method(typeof(SaveHandler), name);
                if (target == null)
                {
                    Log.Error("dev.autotest", "SaveHandler." + name + " not found; refusing to run the soak test.");
                    _saveBlockFailed = true;
                    continue;
                }

                harmony.Patch(target, prefix: block);
            }
        }

        private static bool _saveBlockFailed;

        private static int _blockedSaves;

        private static bool BlockSave()
        {
            if (System.Threading.Interlocked.Increment(ref _blockedSaves) == 1)
                Log.Info("[autotest] blocked the first save attempt (later ones are only counted).");
            return false;
        }
    }
}
