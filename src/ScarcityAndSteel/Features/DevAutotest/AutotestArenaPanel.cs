using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SandBox.View.Map;
using SandBox.View.Menu;
using ScarcityAndSteel.Core.Towns;
using ScarcityAndSteel.Features.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The UI shots' checks of the tournament list beside the arena's menu (towns.arena_info, 1.4.0): it shows in the
    /// arena's menu with no popup over the menu and takes only the mouse; it steps aside while the game's tournament
    /// leaderboard or the encyclopedia is open and comes back after; two towns' Track buttons track both at once
    /// and Untrack stops both; Hide hides it and the arena's "Tournaments elsewhere" option shows it again; and the
    /// menu's own "Back to town center" works with the list up and takes it away. Each check logs a PASS line or an
    /// error, which fails the run.
    /// </summary>
    internal static class AutotestArenaPanel
    {
        private const string Feature = "dev.autotest";
        private const string OptionId = "sns_arena_info";
        private const string BackOptionId = "town_arena_back";

        private static readonly List<string> Tracked = new List<string>();

        /// <summary>Just after switching to the arena's menu: the list is up, beside a menu that still has the keyboard.</summary>
        internal static void CheckShown()
        {
            var viewModel = ArenaPanel.ViewModel;
            if (!ArenaPanel.IsShown || viewModel == null)
            {
                Log.Error(Feature, "arena panel check FAILED: the list is not shown in the arena's menu (" + ArenaPanel.State() + ").");
                return;
            }

            if (InformationManager.IsAnyInquiryActive())
            {
                Log.Error(Feature, "arena panel check FAILED: a popup is open over the arena's menu.");
                return;
            }

            if (!ArenaPanel.TakesOnlyTheMouse)
            {
                Log.Error(Feature, "arena panel check FAILED: the list's layer takes more than the mouse (" + ArenaPanel.State() + ").");
                return;
            }

            Log.Info("[autotest] arena panel: shown beside the arena's menu, no popup, mouse only; " + viewModel.Rows.Count
                     + " town(s): " + string.Join("; ", viewModel.Rows.Take(4).Select(r => r.NameText + " / " + r.PrizeText))
                     + (viewModel.Rows.Count > 4 ? "; ..." : string.Empty) + ". \"" + viewModel.SummaryText + "\" (" + ArenaPanel.State() + ")");
        }

        /// <summary>The arena menu's "Tournament leaderboard", as its option opens it.</summary>
        internal static void OpenLeaderboard() => Campaign.Current?.CurrentMenuContext?.OpenTournamentLeaderboards();

        internal static void CheckBesideLeaderboard()
        {
            var field = AccessTools.Field(typeof(MenuViewContext), "_menuTournamentLeaderboard");
            if (field?.GetValue(MenuViews()) == null)
                Log.Error(Feature, "arena panel leaderboard check FAILED: the game's tournament leaderboard did not open.");
            else if (ArenaPanel.IsShown)
                Log.Error(Feature, "arena panel FAILED: still shown over the tournament leaderboard (" + ArenaPanel.State() + ").");
            else
                Log.Info("[autotest] arena panel: steps aside while the tournament leaderboard is open PASS.");
        }

        internal static void CloseLeaderboard() => MenuViews()?.CloseTournamentLeaderboard();

        internal static void CheckBackAfterLeaderboard()
        {
            if (!ArenaPanel.IsShown) Log.Error(Feature, "arena panel FAILED: not back after the tournament leaderboard closed (" + ArenaPanel.State() + ").");
            else Log.Info("[autotest] arena panel: back after the tournament leaderboard closed PASS.");
        }

        /// <summary>The town's encyclopedia page, opened over the arena's menu as a link or the map bar opens it.</summary>
        internal static void OpenEncyclopedia()
        {
            var link = Settlement.CurrentSettlement?.EncyclopediaLink;
            if (string.IsNullOrEmpty(link)) Log.Error(Feature, "arena panel encyclopedia check FAILED: no town to look up.");
            else Campaign.Current?.EncyclopediaManager?.GoToLink(link);
        }

        internal static void CheckBesideEncyclopedia()
        {
            if (MapScreen.Instance?.EncyclopediaScreenManager?.IsEncyclopediaOpen != true)
                Log.Error(Feature, "arena panel encyclopedia check FAILED: the encyclopedia did not open (" + ArenaPanel.State() + ").");
            else if (ArenaPanel.IsShown)
                Log.Error(Feature, "arena panel FAILED: still shown over the encyclopedia (" + ArenaPanel.State() + ").");
            else
                Log.Info("[autotest] arena panel: steps aside while the encyclopedia is open PASS (" + ArenaPanel.State() + ").");
        }

        internal static void CloseEncyclopedia() => MapScreen.Instance?.EncyclopediaScreenManager?.CloseEncyclopedia();

        internal static void CheckBackAfterEncyclopedia()
        {
            if (!ArenaPanel.IsShown) Log.Error(Feature, "arena panel FAILED: not back after the encyclopedia closed (" + ArenaPanel.State() + ").");
            else Log.Info("[autotest] arena panel: back after the encyclopedia closed PASS.");
        }

        /// <summary>Presses Track on the first two towns not tracked yet, as a player would.</summary>
        internal static void TrackTwo()
        {
            Tracked.Clear();
            var viewModel = ArenaPanel.ViewModel;
            if (viewModel == null)
            {
                Log.Error(Feature, "arena panel tracking FAILED: the list is not up (" + ArenaPanel.State() + ").");
                return;
            }

            foreach (var row in viewModel.Rows.Where(r => r.CanToggle && !r.IsTracked).Take(2).ToList())
            {
                Tracked.Add(row.TownId);
                row.ExecuteToggleTrack();
            }

            if (Tracked.Count == 0) Log.Error(Feature, "arena panel tracking FAILED: no town in the list to track (" + viewModel.SummaryText + ").");
        }

        /// <summary>Both towns are tracked on the map at the same time, and their rows say so.</summary>
        internal static void CheckTracked()
        {
            if (Tracked.Count == 0) return;
            var problems = Problems(true);
            if (problems.Count > 0)
            {
                Log.Error(Feature, "arena panel tracking FAILED: " + string.Join("; ", problems) + ".");
                return;
            }

            Log.Info("[autotest] arena panel: tracking PASS (" + Names() + " tracked on the map at the same time"
                     + (Tracked.Count < 2 ? ", the only town to track" : string.Empty) + "; their buttons say "
                     + ArenaList.TrackLabel(true) + ").");
        }

        /// <summary>Presses Untrack on the towns tracked above.</summary>
        internal static void UntrackAll()
        {
            var viewModel = ArenaPanel.ViewModel;
            foreach (var id in Tracked)
            {
                var row = viewModel?.Rows.FirstOrDefault(r => r.TownId == id);
                if (row != null) row.ExecuteToggleTrack();
                else ArenaPanel.ToggleTrack(id);
            }
        }

        internal static void CheckUntracked()
        {
            if (Tracked.Count == 0) return;
            var problems = Problems(false);
            if (problems.Count > 0)
            {
                Log.Error(Feature, "arena panel untracking FAILED: " + string.Join("; ", problems) + ".");
                return;
            }

            Log.Info("[autotest] arena panel: untracking PASS (" + Names() + " no longer tracked; their buttons say " + ArenaList.TrackLabel(false) + ").");
        }

        /// <summary>The list's Hide button.</summary>
        internal static void Hide()
        {
            var viewModel = ArenaPanel.ViewModel;
            if (viewModel == null) Log.Error(Feature, "arena panel hiding FAILED: the list is not up (" + ArenaPanel.State() + ").");
            else viewModel.ExecuteHide();
        }

        internal static void CheckHidden()
        {
            if (ArenaPanel.IsShown) Log.Error(Feature, "arena panel hiding FAILED: still shown after Hide (" + ArenaPanel.State() + ").");
            else Log.Info("[autotest] arena panel: Hide PASS (" + ArenaPanel.State() + ").");
        }

        /// <summary>The arena's "Tournaments elsewhere (N)" option, run as a click on it runs it.</summary>
        internal static void RunArenaOption() => RunOption(OptionId, "arena option");

        internal static void CheckShownAgain()
        {
            if (!ArenaPanel.IsShown) Log.Error(Feature, "arena panel option FAILED: \"Tournaments elsewhere\" did not show the list again (" + ArenaPanel.State() + ").");
            else Log.Info("[autotest] arena panel: \"Tournaments elsewhere\" shows the list again PASS.");
        }

        /// <summary>The arena menu's own "Back to town center", with the list up: the menu still works.</summary>
        internal static void GoBack() => RunOption(BackOptionId, "back option");

        internal static void CheckGone()
        {
            var menu = Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId ?? "none";
            if (ArenaPanel.IsShown || ArenaPanel.ViewModel != null)
                Log.Error(Feature, "arena panel FAILED: still up after leaving the arena's menu (menu " + menu + "; " + ArenaPanel.State() + ").");
            else if (menu == ArenaMenuOption.ArenaMenuId)
                Log.Error(Feature, "arena panel FAILED: \"Back to town center\" left the game in the arena's menu.");
            else
                Log.Info("[autotest] arena panel: \"Back to town center\" works with the list up (now in menu " + menu + "), and the list is gone PASS.");
        }

        private static void RunOption(string optionId, string what)
        {
            var context = Campaign.Current?.CurrentMenuContext;
            var option = context?.GameMenu?.MenuOptions?.FirstOrDefault(o => o?.IdString == optionId);
            if (option == null)
            {
                Log.Error(Feature, "arena panel " + what + " FAILED: no option " + optionId + " in menu " + (context?.GameMenu?.StringId ?? "none") + ".");
                return;
            }

            if (!option.GetConditionsHold(Game.Current, context))
            {
                Log.Error(Feature, "arena panel " + what + " FAILED: option " + optionId + " is not offered.");
                return;
            }

            Log.Info("[autotest] arena panel: running the menu option \"" + option.Text + "\" (" + optionId + ").");
            option.RunConsequence(context);
        }

        /// <summary>What disagrees with every tracked town being <paramref name="tracked"/>, on the map and in its row.</summary>
        private static List<string> Problems(bool tracked)
        {
            var problems = new List<string>();
            var tracker = Campaign.Current?.VisualTrackerManager;
            var viewModel = ArenaPanel.ViewModel;
            foreach (var id in Tracked)
            {
                var settlement = Settlement.Find(id);
                if (settlement == null || tracker == null) problems.Add(id + " not found");
                else if (tracker.CheckTracked(settlement) != tracked) problems.Add(id + (tracked ? " not tracked" : " still tracked") + " on the map");
                var row = viewModel?.Rows.FirstOrDefault(r => r.TownId == id);
                if (row == null) problems.Add(id + " has no row in the list");
                else if (row.IsTracked != tracked || row.TrackText != ArenaList.TrackLabel(tracked))
                    problems.Add(id + "'s row shows \"" + row.TrackText + "\"");
            }

            return problems;
        }

        private static MenuViewContext MenuViews()
            => AccessTools.Field(typeof(MapScreen), "_menuViewContext")?.GetValue(MapScreen.Instance) as MenuViewContext;

        private static string Names()
            => string.Join(" and ", Tracked.Select(id => Settlement.Find(id)?.Name?.ToString() ?? id));
    }
}
