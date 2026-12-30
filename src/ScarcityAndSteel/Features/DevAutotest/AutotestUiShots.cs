using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Features.Governance;
using ScarcityAndSteel.Features.SettingsUi;
using HarmonyLib;
using SandBox.View.Map;
using SandBox.View.Menu;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_ui: takes the main menu with and without the mod's settings, then, before the day soak, opens the mod's
    /// windows one after another on the campaign map (the
    /// Governance window's settlement and realm pages, the skill tree, the party screen, the recruitment screen and the arena's tournament list in a town the main
    /// party is moved into, and the Clan screen's Fiefs page with the recruiting panel) and saves a screenshot of each next to the log (sns_ui_*.png), so a run shows the layouts without anyone clicking. A window
    /// that fails to open logs an error, which fails the run like any other; so does a failed check of the tournament list (AutotestArenaPanel).
    /// </summary>
    internal sealed class AutotestUiShots
    {
        private const double ShotSettleSeconds = 1.5;

        private readonly List<Step> _steps = new List<Step>();
        private readonly List<string> _saved = new List<string>();
        private string _folder;
        private int _index;
        private int _stage;
        private DateTime _nextUtc;

        private AutotestUiShots()
        {
        }

        /// <summary>
        /// The main menu before the campaign: what Coop puts there (its news card since v0.1.9, after some seconds for the
        /// download), and the mod's settings over it.
        /// </summary>
        public static AutotestUiShots OfMenu(string folder)
        {
            var shots = new AutotestUiShots { _folder = folder };
            shots.Add("main_menu", null, 8, true);
            shots.Add("main_menu_settings", ModScreens.OpenSettings, 3, true);
            shots.Add("main_menu_settings_close", OverlayHost.Close, 1, false);
            return shots;
        }

        /// <summary>
        /// The windows of a co-op player (<see cref="AutotestJoin"/>): the Governance window, whose numbers come from the host,
        /// the skill tree with TAOM's career screen behind its button, and the settings, which only the host may change.
        /// </summary>
        public static AutotestUiShots OfPlayer(string folder)
        {
            var shots = new AutotestUiShots { _folder = folder };
            var settlement = PickTown();
            shots.Add("coop_governance", () => GovernancePanels.Open(settlement), 6, true);
            shots.Add("coop_governance_realm", () => (OverlayHost.Current as GovernanceVM)?.ExecuteShowRealm(), 4, true);
            shots.Add("coop_governance_close", OverlayHost.Close, 1, false);
            shots.Add("coop_skill_tree", () => Skills.SkillTreeScreen.Open(null, false), 4, true);
            if (GameWorld.MiddleEarth)
            {
                shots.Add("coop_career", Skills.SkillTreeScreen.OpenCareer, 5, true);
                shots.Add("coop_career_close", CloseCareer, 2, false);
            }
            else shots.Add("coop_skill_tree_close", OverlayHost.Close, 1, false);
            shots.Add("coop_settings", ModScreens.OpenSettings, 3, true);
            shots.Add("coop_settings_close", OverlayHost.Close, 1, false);
            if (AutotestLegends.Requested) AutotestLegends.AddTo(shots);
            return shots;
        }

        private static void CloseCareer()
        {
            var states = TaleWorlds.Core.GameStateManager.Current;
            if (states?.ActiveState?.GetType().Name == "CareerScreenGameState") states.PopState();
            else Log.Error("dev.autotest", "the skill tree's Career button didn't open TAOM's career screen (" + states?.ActiveState?.GetType().Name + ").");
        }

        public AutotestUiShots(string folder)
        {
            _folder = folder;
            var settlement = PickTown();
            Add("governance_settlement", () => GovernancePanels.Open(settlement), 4, true);
            Add("governance_realm", () => (OverlayHost.Current as GovernanceVM)?.ExecuteShowRealm(), 2.5, true);
            Add("governance_close", OverlayHost.Close, 1, false);
            Add("skill_tree", () => Skills.SkillTreeScreen.Open(null, false), 4, true);
            Add("skill_tree_close", OverlayHost.Close, 1, false);
            Add("settings", ModScreens.OpenSettings, 3, true);
            Add("settings_close", OverlayHost.Close, 1, false);
            Add("party_screen", Helpers.PartyScreenHelper.OpenScreenAsNormal, 4, true); // with the Control groups button
            Add("party_button_state", () => Log.Info("[autotest] party screen button: " + ControlGroups.PartyScreenButton.State()), 0.5, false);
            // The upgrade popup: the button hides instead of covering it.
            Add("party_popup", () => ControlGroups.PartyScreenButton.PartyOf(TaleWorlds.ScreenSystem.ScreenManager.TopScreen)?.ExecuteOpenUpgradePopUp(), 2, true);
            Add("party_popup_state", () => Log.Info("[autotest] party screen button with the popup open: " + ControlGroups.PartyScreenButton.State()), 0.5, false);
            Add("party_popup_close", () => ControlGroups.PartyScreenButton.PartyOf(TaleWorlds.ScreenSystem.ScreenManager.TopScreen)?.UpgradePopUp?.ExecuteCancel(), 1, false);
            Add("control_groups", ModScreens.OpenControlGroups, 3, true); // what that button opens, over the party screen
            Add("control_groups_close", OverlayHost.Close, 1, false);
            Add("party_screen_close", () => Helpers.PartyScreenHelper.CloseScreen(true), 2, false);
            Add("town_enter", () => EnterTown(settlement), 4, false);
            Add("recruitment", () => Campaign.Current?.CurrentMenuContext?.OpenRecruitVolunteers(), 4, true);
            Add("recruitment_close", CloseRecruitment, 1, false);
            // The tournament list beside the arena's menu (1.4.0): shown with the menu, out of the way of the game's
            // leaderboard and the encyclopedia, two towns tracked at once, Hide and the arena's option, then the menu's
            // own "Back to town center" with the list up.
            Add("arena_menu", () => GameMenu.SwitchToMenu(Towns.ArenaMenuOption.ArenaMenuId), 2, false);
            Add("arena_panel", AutotestArenaPanel.CheckShown, 1, true);
            Add("arena_leaderboard_open", AutotestArenaPanel.OpenLeaderboard, 2, false);
            Add("arena_leaderboard", AutotestArenaPanel.CheckBesideLeaderboard, 1, true);
            Add("arena_leaderboard_close", AutotestArenaPanel.CloseLeaderboard, 1.5, false);
            Add("arena_leaderboard_closed", AutotestArenaPanel.CheckBackAfterLeaderboard, 0.5, false);
            Add("arena_encyclopedia_open", AutotestArenaPanel.OpenEncyclopedia, 3, false);
            Add("arena_encyclopedia", AutotestArenaPanel.CheckBesideEncyclopedia, 1, true);
            Add("arena_encyclopedia_close", AutotestArenaPanel.CloseEncyclopedia, 1.5, false);
            Add("arena_encyclopedia_closed", AutotestArenaPanel.CheckBackAfterEncyclopedia, 0.5, false);
            Add("arena_track", AutotestArenaPanel.TrackTwo, 1.5, false);
            Add("arena_tracked", AutotestArenaPanel.CheckTracked, 1, true);
            Add("arena_untrack", AutotestArenaPanel.UntrackAll, 1.5, false);
            Add("arena_untracked", AutotestArenaPanel.CheckUntracked, 0.5, false);
            Add("arena_hide", AutotestArenaPanel.Hide, 1, false);
            Add("arena_hidden", AutotestArenaPanel.CheckHidden, 0.5, false);
            Add("arena_option", AutotestArenaPanel.RunArenaOption, 1.5, false);
            Add("arena_shown_again", AutotestArenaPanel.CheckShownAgain, 0.5, false);
            Add("arena_back", AutotestArenaPanel.GoBack, 1.5, false);
            Add("arena_gone", AutotestArenaPanel.CheckGone, 0.5, false);
            // Trade tips (1.5.0): in a second town, so the first town's prices have been heard; the panel on the market's
            // trade screen, out of the way of an item's tooltip, folded and opened, every figure at Trade 150, gone
            // with the screen.
            var second = AutotestTradePanel.SecondTown(settlement);
            Add("trade_town", () => EnterTown(second), 4, false);
            Add("trade_open", AutotestTradePanel.OpenMarket, 3, false);
            Add("trade_panel", AutotestTradePanel.CheckShown, 1, true);
            Add("trade_hover", AutotestTradePanel.HoverItem, 1, false);
            Add("trade_tooltip", AutotestTradePanel.CheckBesideTooltip, 0.5, true);
            Add("trade_unhover", AutotestTradePanel.Unhover, 1, false);
            Add("trade_back", AutotestTradePanel.CheckBackAfterTooltip, 0.5, false);
            Add("trade_fold", AutotestTradePanel.Fold, 1, false);
            Add("trade_folded", AutotestTradePanel.CheckFolded, 0.5, true);
            Add("trade_unfold", AutotestTradePanel.Unfold, 1, false);
            Add("trade_opened", AutotestTradePanel.CheckOpen, 0.5, false);
            Add("trade_master", AutotestTradePanel.MasterTrader, 1, false);
            Add("trade_panel_full", AutotestTradePanel.CheckAllFigures, 0.5, true);
            Add("trade_close", AutotestTradePanel.Close, 2, false);
            Add("trade_gone", AutotestTradePanel.CheckGone, 0.5, false);
            Add("town_leave", LeaveTown, 2, false);
            // Who recruits in the clan's fiefs (RE45), on the Clan screen's Fiefs page.
            Add("fiefs_give", AutotestFiefPanel.GiveFiefs, 1, false);
            Add("fiefs_open_screen", AutotestFiefPanel.OpenClanScreen, 3, false);
            Add("fiefs_page", AutotestFiefPanel.ShowFiefs, 1, false);
            Add("fiefs_town", AutotestFiefPanel.SelectTown, 1, false);
            Add("fiefs_open", AutotestFiefPanel.CheckOpen, 0.5, true);
            Add("fiefs_deny_all", AutotestFiefPanel.DenyAll, 1, false);
            Add("fiefs_denied", AutotestFiefPanel.CheckDenied, 0.5, true);
            Add("fiefs_allow_one", AutotestFiefPanel.AllowFirst, 1, false);
            Add("fiefs_mixed", AutotestFiefPanel.CheckMixed, 0.5, true);
            Add("fiefs_castle_select", AutotestFiefPanel.SelectCastle, 1, false);
            Add("fiefs_castle", AutotestFiefPanel.CheckCastle, 0.5, true);
            Add("fiefs_members", AutotestFiefPanel.ShowMembers, 1, false);
            Add("fiefs_members_page", AutotestFiefPanel.CheckGone, 0.5, true);
            Add("fiefs_back", AutotestFiefPanel.ShowFiefs, 1, false);
            Add("fiefs_allow_all", AutotestFiefPanel.AllowAll, 1, false);
            Add("fiefs_allowed", AutotestFiefPanel.CheckAllowed, 0.5, false);
            Add("fiefs_close", AutotestFiefPanel.CloseClanScreen, 2, false);
            Add("fiefs_gone", AutotestFiefPanel.CheckGone, 0.5, false);
            Log.Info("[autotest] UI shots: " + _steps.Count + " step(s) in " + (settlement?.Name?.ToString() ?? "no town") + ", saving to " + folder);
        }

        public bool IsDone => _index >= _steps.Count;

        /// <summary>The current step shows a popup of the game's own (an inquiry) that must stay open for its shot.</summary>
        public bool KeepsPopups => !IsDone && _steps[_index].KeepPopups;

        public string Summary => _saved.Count == 0 ? "no screenshots saved" : _saved.Count + " screenshot(s): " + string.Join(", ", _saved);

        /// <summary>Act, wait for the window to draw, take the shot, wait for the file, next step.</summary>
        public void Tick()
        {
            if (IsDone) return;
            var step = _steps[_index];
            var now = DateTime.UtcNow;
            switch (_stage)
            {
                case 0:
                    try
                    {
                        step.Act?.Invoke();
                    }
                    catch (Exception ex)
                    {
                        Log.Error("dev.autotest", ex, "UI step " + step.Name);
                    }

                    _nextUtc = now.AddSeconds(step.WaitSeconds);
                    _stage = 1;
                    return;
                case 1:
                    if (now < _nextUtc) return;
                    if (step.Shot) Shoot(step.Name);
                    _nextUtc = now.AddSeconds(step.Shot ? ShotSettleSeconds : 0);
                    _stage = 2;
                    return;
                default:
                    if (now < _nextUtc) return;
                    _index++;
                    _stage = 0;
                    return;
            }
        }

        /// <summary>Only the Chronicle's pages (<see cref="AutotestLegends"/>).</summary>
        public static AutotestUiShots OfLegends(string folder)
        {
            var shots = new AutotestUiShots { _folder = folder };
            AutotestLegends.AddTo(shots);
            return shots;
        }

        /// <summary>The War Table and the landing (<see cref="AutotestAshen"/>).</summary>
        public static AutotestUiShots OfAshen(string folder)
        {
            var shots = new AutotestUiShots { _folder = folder };
            AutotestAshen.AddTo(shots);
            return shots;
        }

        internal void Add(string name, Action act, double waitSeconds, bool shot, bool keepPopups = false)
            => _steps.Add(new Step { Name = name, Act = act, WaitSeconds = waitSeconds, Shot = shot, KeepPopups = keepPopups });

        private void Shoot(string name)
        {
            try
            {
                var path = Path.Combine(_folder, "sns_ui_" + name + ".png");
                if (File.Exists(path)) File.Delete(path);
                TaleWorlds.Engine.Utilities.TakeScreenshot(path);
                _saved.Add(path);
                Log.Info("[autotest] UI shot " + name + ": " + path + " (window open: " + (OverlayHost.MovieName ?? "none") + ")");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "screenshot " + name);
            }
        }

        /// <summary>Moves the main party to the town's gate and enters it as arriving there does.</summary>
        private static void EnterTown(Settlement town)
        {
            var main = MobileParty.MainParty;
            if (town == null || main == null) return;
            LeaveTown();
            main.Position = town.GatePosition;
            EncounterManager.StartSettlementEncounter(main, town);
            Log.Info("[autotest] entered " + town.Name + " (menu " +
                     (Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId ?? "none") + ")");
        }

        private static void CloseRecruitment()
        {
            var context = AccessTools.Field(typeof(MapScreen), "_menuViewContext")?.GetValue(MapScreen.Instance) as MenuViewContext;
            context?.CloseRecruitVolunteers();
        }

        /// <summary>Back to the open map, as the battle test starts: no encounter, no settlement, no menu.</summary>
        private static void LeaveTown()
        {
            var main = MobileParty.MainParty;
            if (PlayerEncounter.Current != null) PlayerEncounter.Finish(true);
            if (main?.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(main);
            if (Campaign.Current?.CurrentMenuContext != null) GameMenu.ExitToLast();
        }

        /// <summary>A well-known town held by a realm, so every section has something to show.</summary>
        private static Settlement PickTown()
        {
            var towns = Town.AllTowns.Where(t => t?.Settlement != null && t.OwnerClan?.Kingdom != null).ToList();
            return (towns.FirstOrDefault(t => string.Equals(t.Name?.ToString(), "Pravend", StringComparison.Ordinal)) ??
                    towns.OrderBy(t => t.Settlement.StringId, StringComparer.Ordinal).FirstOrDefault())?.Settlement;
        }

        private sealed class Step
        {
            public string Name;
            public Action Act;
            public double WaitSeconds;
            public bool Shot;
            public bool KeepPopups;
        }
    }
}
