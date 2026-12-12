using System.Linq;
using HarmonyLib;
using Helpers;
using SandBox.GauntletUI;
using ScarcityAndSteel.Features.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.Inventory;
using TaleWorlds.Core;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The UI shots' checks of the trade tips (towns.trade_panel, 1.5.0), in a second town after the first one's prices
    /// were heard: the panel shows on the town market's trade screen and takes only the mouse; it steps aside while an
    /// item's tooltip is open and comes back after; Hide folds it and Show opens it again; with a high Trade skill every
    /// figure shows; and closing the trade screen takes it away. Each check logs a PASS line or an error, which fails
    /// the run.
    /// </summary>
    internal static class AutotestTradePanel
    {
        private const string Feature = "dev.autotest";

        /// <summary>Another realm's town than <paramref name="first"/>, the nearest by name order, for hearing the first town's prices.</summary>
        internal static Settlement SecondTown(Settlement first)
            => Town.AllTowns
                .Where(t => t?.Settlement != null && t.Settlement != first && t.OwnerClan?.Kingdom != null)
                .OrderBy(t => first == null ? 0 : t.Settlement.GatePosition.Distance(first.GatePosition))
                .ThenBy(t => t.Settlement.StringId, System.StringComparer.Ordinal)
                .Select(t => t.Settlement)
                .FirstOrDefault();

        /// <summary>The town menu's "Trade" option: the market's trade screen.</summary>
        internal static void OpenMarket()
        {
            var here = Settlement.CurrentSettlement;
            if (here?.Town == null)
            {
                Log.Error(Feature, "trade panel FAILED: not in a town to open its market.");
                return;
            }

            var heard = Campaign.Current?.GetCampaignBehavior<ITradeRumorCampaignBehavior>()?.TradeRumors?.Count(r => r?.Settlement != null && r.Settlement != here) ?? 0;
            Log.Info("[autotest] trade panel: opening " + here.Name + "'s market; " + heard + " trade rumour(s) heard from other towns.");
            InventoryScreenHelper.OpenScreenAsTrade(here.ItemRoster, here.Town);
        }

        internal static void CheckShown()
        {
            var viewModel = TradePanel.ViewModel;
            if (!TradePanel.IsShown || viewModel == null)
            {
                Log.Error(Feature, "trade panel check FAILED: not shown on the market's trade screen (" + TradePanel.State() + ").");
                return;
            }

            if (!TradePanel.TakesOnlyTheMouse)
            {
                Log.Error(Feature, "trade panel check FAILED: its layer takes more than the mouse (" + TradePanel.State() + ").");
                return;
            }

            Log.Info("[autotest] trade panel: shown on the trade screen, mouse only; " + Rows(viewModel) + " (" + TradePanel.State() + ")");
        }

        /// <summary>Hovers the market's first item, as the trade screen does when the mouse is over it (its tooltip opens).</summary>
        internal static void HoverItem()
        {
            var inventory = Inventory();
            var item = inventory?.LeftItemListVM?.FirstOrDefault();
            if (item == null)
            {
                Log.Error(Feature, "trade panel tooltip check FAILED: no item in the market to hover.");
                return;
            }

            inventory.ProcessItemTooltip(item);
        }

        internal static void CheckBesideTooltip()
        {
            if (TradePanel.ViewModel == null) Log.Error(Feature, "trade panel tooltip check FAILED: the panel is not up (" + TradePanel.State() + ").");
            else if (TradePanel.IsShown) Log.Error(Feature, "trade panel FAILED: still shown over an item's tooltip (" + TradePanel.State() + ").");
            else Log.Info("[autotest] trade panel: steps aside while an item's tooltip is open PASS.");
        }

        internal static void Unhover() => Inventory()?.ResetSelectedItem();

        internal static void CheckBackAfterTooltip()
        {
            if (!TradePanel.IsShown) Log.Error(Feature, "trade panel FAILED: not back after the item's tooltip closed (" + TradePanel.State() + ").");
            else Log.Info("[autotest] trade panel: back after the tooltip closed PASS.");
        }

        internal static void Fold() => TradePanel.ViewModel?.ExecuteToggle();

        internal static void CheckFolded()
        {
            var viewModel = TradePanel.ViewModel;
            if (viewModel == null || !TradePanel.IsShown) Log.Error(Feature, "trade panel hiding FAILED: the panel is not up (" + TradePanel.State() + ").");
            else if (viewModel.IsOpen || viewModel.HasRows) Log.Error(Feature, "trade panel hiding FAILED: still open after Hide (" + TradePanel.State() + ").");
            else Log.Info("[autotest] trade panel: Hide folds it to its title bar PASS (height " + viewModel.PanelHeight + ", button \"" + viewModel.ToggleText + "\").");
        }

        internal static void Unfold() => TradePanel.ViewModel?.ExecuteToggle();

        internal static void CheckOpen()
        {
            var viewModel = TradePanel.ViewModel;
            if (viewModel == null || !viewModel.IsOpen) Log.Error(Feature, "trade panel showing FAILED: not open after Show (" + TradePanel.State() + ").");
            else Log.Info("[autotest] trade panel: Show opens it again PASS (height " + viewModel.PanelHeight + ").");
        }

        /// <summary>A master trader (this test campaign is never saved): every figure the panel has.</summary>
        internal static void MasterTrader()
        {
            Hero.MainHero?.SetSkillValue(DefaultSkills.Trade, 150);
            TradePanel.Refresh();
        }

        internal static void CheckAllFigures()
        {
            var viewModel = TradePanel.ViewModel;
            if (viewModel == null)
            {
                Log.Error(Feature, "trade panel figures FAILED: the panel is not up (" + TradePanel.State() + ").");
                return;
            }

            var first = viewModel.Rows.FirstOrDefault();
            if (first != null && !(first.HasQuantity && first.HasSecond && first.HasAge))
            {
                Log.Error(Feature, "trade panel figures FAILED: Trade 150 does not show every figure (" + Rows(viewModel) + ").");
                return;
            }

            Log.Info("[autotest] trade panel at Trade 150: " + Rows(viewModel) + (first == null ? " (no tip to check the figures on)" : " PASS"));
        }

        internal static void Close() => InventoryScreenHelper.CloseScreen(true);

        internal static void CheckGone()
        {
            if (TradePanel.ViewModel != null) Log.Error(Feature, "trade panel FAILED: still up after the trade screen closed (" + TradePanel.State() + ").");
            else Log.Info("[autotest] trade panel: gone with the trade screen PASS.");
        }

        private static SPInventoryVM Inventory()
            => ScreenManager.TopScreen is GauntletInventoryScreen screen
                ? AccessTools.Field(typeof(GauntletInventoryScreen), "_dataSource")?.GetValue(screen) as SPInventoryVM
                : null;

        private static string Rows(TradePanelVM viewModel)
        {
            var rows = viewModel.Rows;
            var text = rows.Count + " tip(s)";
            if (rows.Count > 0)
                text += ": " + string.Join("; ", rows.Take(3).Select(r => string.Join(" / ", new[] { r.NameText, r.ProfitText, r.QuantityText, r.SecondText, r.AgeText }.Where(s => !string.IsNullOrEmpty(s)))));
            if (rows.Count > 3) text += "; ...";
            return text + ". \"" + viewModel.SummaryText + "\"";
        }
    }
}
