using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Helpers;
using SandBox.GauntletUI;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.Inventory;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// Trade tips (towns.trade_panel): while the player trades in a town's market, a panel in the middle of the trade
    /// screen lists the goods on sale that sell for the most in another town. Only what the player already knows goes in:
    /// the screen's own prices and the trade rumours its item tooltips show; the panel does the sums, and the player's
    /// Trade skill decides how much of the working it shows (DECISIONS TW16).
    ///
    /// UI only, on machines with a player; nothing is changed. Coop v0.1.8 keeps each player's trade rumours on that
    /// player's own game (TradeRumorsCampaignBehaviorPatches: the behaviour runs on clients, the server stores and
    /// restores them), so the panel reads the same rumours as the tooltips in single-player and co-op.
    /// </summary>
    public sealed class TradePanelFeature : Feature
    {
        internal const string FeatureId = "towns.trade_panel";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TownsTradePanel;

        public override void OnApplicationTick(float dt) => TradePanel.Tick();

        public override void OnGameEnd(Game game) => TradePanel.Reset();

        public override string Describe()
        {
            if (!Settings.On(K.TownsTradePanel)) return "trade tips in town markets off";
            var step = Settings.Int(K.TownsTradePanelSkillStep);
            var rows = Settings.Int(K.TownsTradePanelRows);
            return "trade tips in town markets: " + TradeAdvice.Detail(0, step, rows).Rows + " goods at Trade 0, "
                   + (step <= 0 ? "every figure at any skill" : "one more figure every " + step + " Trade, up to " + TradeAdvice.Detail(TradeAdvice.MaxTier * step, step, rows).Rows + " goods")
                   + (Settings.On(K.TownsTradePanelOpen) ? "" : ", folded until opened");
        }
    }

    /// <summary>
    /// The panel's own small layer on the trade screen, added while the player trades in a town's market and removed as
    /// soon as they do not. It sits just above the trade screen's layer (15), below the game's popups and tooltips, and
    /// takes only the mouse over itself (the movie's root takes no events), so the screen keeps its keyboard and every
    /// other click. The item tooltips are drawn in the trade screen's own layer, under the panel, so the panel steps
    /// aside while one is open (an item is hovered) and while the item preview is open.
    /// </summary>
    internal static class TradePanel
    {
        public const string MovieName = "SnsTradePanel";
        private const string LayerName = "ScarcityAndSteelTradePanel";
        private const int LayerOrder = 16;
        private const double RefreshSeconds = 0.4;

        private static readonly FieldInfo DataSourceField = AccessTools.Field(typeof(GauntletInventoryScreen), "_dataSource");
        private static readonly FieldInfo SelectedItemField = AccessTools.Field(typeof(SPInventoryVM), "_selectedItem");

        private static ScreenBase _screen;
        private static GauntletLayer _layer;
        private static GauntletMovieIdentifier _movie;
        private static TradePanelVM _viewModel;
        private static InventoryLogic _logic;
        private static bool _failed;
        private static bool? _playerChoice;
        private static DateTime _nextRefreshUtc;

        /// <summary>The panel is on screen (its title bar at least).</summary>
        public static bool IsShown => _layer != null && _viewModel != null && _viewModel.IsShown;

        /// <summary>The panel's view model while it is up (for the autotest), else null.</summary>
        internal static TradePanelVM ViewModel => _viewModel;

        /// <summary>The panel's layer takes the mouse and nothing else (for the autotest).</summary>
        internal static bool TakesOnlyTheMouse => _layer != null && _layer.InputRestrictions.InputUsageMask == InputUsageMask.Mouse;

        /// <summary>Whether the panel is open (listing) or folded to its title bar: the player's last choice, else the setting.</summary>
        internal static bool Open => _playerChoice ?? Settings.On(K.TownsTradePanelOpen);

        /// <summary>For the autotest's log: the layer, its input and the rows.</summary>
        internal static string State()
        {
            var layer = _layer;
            if (layer == null) return "no layer: " + (Unwanted(ScreenManager.TopScreen, out _) ?? "wanted, not added yet");
            var text = new StringBuilder();
            text.Append("layer order ").Append(layer.InputRestrictions.Order)
                .Append(", input ").Append(layer.InputRestrictions.InputUsageMask)
                .Append(", shown ").Append(_viewModel?.IsShown)
                .Append(", open ").Append(_viewModel?.IsOpen)
                .Append(", ").Append(_viewModel?.Rows?.Count ?? 0).Append(" tip(s)");
            var screen = _screen;
            if (screen != null)
            {
                text.Append("; screen layers:");
                foreach (var each in screen.Layers)
                    text.Append(' ').Append(each.Name).Append('/').Append(each.InputRestrictions.Order);
            }

            return text.ToString();
        }

        /// <summary>The panel's Hide / Show button.</summary>
        internal static void Toggle()
        {
            _playerChoice = !Open;
            if (_viewModel != null) _viewModel.IsOpen = Open;
            _nextRefreshUtc = DateTime.MinValue;
        }

        /// <summary>New campaign, load or the end of one: the setting decides again, and a broken panel may try again.</summary>
        public static void Reset()
        {
            Remove();
            _failed = false;
            _playerChoice = null;
        }

        /// <summary>Called every frame: shows the panel while trading in a town's market, removes it everywhere else.</summary>
        public static void Tick()
        {
            if (_layer == null && _failed) return;
            try
            {
                var top = ScreenManager.TopScreen;
                var wanted = Unwanted(top, out var logic) == null;
                if (_layer != null && (!wanted || top != _screen || logic != _logic || _screen.IsFinalized || !_screen.HasLayer(_layer))) Remove();
                if (wanted && _layer == null)
                {
                    Show(top, logic);
                    _nextRefreshUtc = DateTime.MinValue;
                }

                if (_viewModel == null) return;
                _viewModel.IsShown = !ItemWindowOpen(top);
                if (DateTime.UtcNow >= _nextRefreshUtc) Refresh();
            }
            catch (Exception ex)
            {
                // A broken panel must not cost the trade screen: drop it and stop trying until the next campaign.
                _failed = true;
                Log.Error(TradePanelFeature.FeatureId, ex, "trade tips panel");
                Remove();
            }
        }

        /// <summary>Why the panel is not wanted now, or null when it is (then <paramref name="logic"/> is the trade).</summary>
        internal static string Unwanted(ScreenBase top, out InventoryLogic logic)
        {
            logic = null;
            if (top == null || top.IsFinalized) return "no screen";
            if (!(top is GauntletInventoryScreen)) return "top screen is " + top.GetType().Name;
            if (!NetworkRole.HasLocalPlayer) return "no local player";
            if (Campaign.Current == null || Hero.MainHero == null) return "no campaign";
            if (!Settings.On(K.TownsTradePanel)) return K.TownsTradePanel + " is off";
            var state = InventoryScreenHelper.GetActiveInventoryState();
            if (state == null) return "no inventory state";
            if (state.InventoryMode != InventoryScreenHelper.InventoryMode.Trade) return "not trading (" + state.InventoryMode + ")";
            var trade = state.InventoryLogic;
            if (trade == null || !trade.IsTrading) return "not trading";
            if (!(trade.CurrentSettlementComponent is Town)) return "not a town's market";
            logic = trade;
            return null;
        }

        /// <summary>An item's tooltip (an item is hovered) or the item preview is open on the trade screen.</summary>
        private static bool ItemWindowOpen(ScreenBase top)
        {
            var inventory = top is GauntletInventoryScreen ? DataSourceField?.GetValue(top) as SPInventoryVM : null;
            if (inventory == null) return false;
            if (inventory.ItemPreview != null && inventory.ItemPreview.IsSelected) return true;
            return SelectedItemField?.GetValue(inventory) != null;
        }

        private static void Show(ScreenBase screen, InventoryLogic logic)
        {
            var layer = new GauntletLayer(LayerName, LayerOrder);
            var viewModel = new TradePanelVM(Open);
            try
            {
                var movie = layer.LoadMovie(MovieName, viewModel);
                layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
                screen.AddLayer(layer);
                _screen = screen;
                _layer = layer;
                _movie = movie;
                _viewModel = viewModel;
                _logic = logic;
            }
            catch
            {
                try
                {
                    if (screen.HasLayer(layer)) screen.RemoveLayer(layer);
                }
                catch
                {
                    // the screen is going away anyway
                }

                viewModel.OnFinalize();
                throw;
            }
        }

        private static void Remove()
        {
            var layer = _layer;
            var screen = _screen;
            var movie = _movie;
            var viewModel = _viewModel;
            _layer = null;
            _screen = null;
            _movie = null;
            _viewModel = null;
            _logic = null;
            if (layer == null) return;
            try
            {
                layer.InputRestrictions.ResetInputRestrictions();
                if (movie != null) layer.ReleaseMovie(movie);
                if (screen != null && !screen.IsFinalized && screen.HasLayer(layer)) screen.RemoveLayer(layer);
            }
            catch (Exception ex)
            {
                Log.Debug("Trade tips: removing the panel: " + ex.Message);
            }

            try
            {
                viewModel?.OnFinalize();
            }
            catch (Exception ex)
            {
                Log.Debug("Trade tips: finalizing the panel: " + ex.Message);
            }
        }

        /// <summary>Reads the market, the player's gold and the rumours again and updates the panel.</summary>
        internal static void Refresh()
        {
            _nextRefreshUtc = DateTime.UtcNow.AddSeconds(RefreshSeconds);
            var viewModel = _viewModel;
            var logic = _logic;
            if (viewModel == null || logic == null) return;
            viewModel.IsOpen = Open;
            var here = (logic.CurrentSettlementComponent as Town)?.Settlement;
            var skill = Hero.MainHero?.GetSkillValue(DefaultSkills.Trade) ?? 0;
            var step = Settings.Int(K.TownsTradePanelSkillStep);
            var baseRows = Settings.Int(K.TownsTradePanelRows);
            var detail = TradeAdvice.Detail(skill, step, baseRows);
            var rumours = Rumours();
            var hereId = here?.StringId;
            var gold = (long)(Hero.MainHero?.Gold ?? 0) - logic.TotalAmount;
            var tips = TradeAdvice.Rank(Goods(logic), rumours, hereId, gold, detail.Rows);
            if (detail.AgeAndTravel) AddTravel(tips, here);
            viewModel.Update(TradeAdvice.Summary(skill, TradeAdvice.TownsHeard(rumours, hereId), tips.Count), TradeAdvice.Hint(detail, step, baseRows), detail, tips);
        }

        /// <summary>The trade goods on sale in the market now, at the price the screen shows for buying one.</summary>
        private static List<MarketGood> Goods(InventoryLogic logic)
        {
            var goods = new List<MarketGood>();
            var market = logic.GetElementsInRoster(InventoryLogic.InventorySide.OtherInventory);
            if (market == null) return goods;
            foreach (var element in market)
            {
                var item = element.EquipmentElement.Item;
                // The game's trade rumours are about trade goods only (Items.AllTradeGoods).
                if (item == null || element.Amount <= 0 || !item.IsTradeGood) continue;
                goods.Add(new MarketGood
                {
                    ItemId = item.StringId,
                    Name = item.Name?.ToString() ?? item.StringId,
                    BuyPrice = logic.GetItemPrice(element.EquipmentElement, true),
                    Stock = element.Amount,
                });
            }

            return goods;
        }

        /// <summary>The trade rumours the player has heard and that have not run out: the item tooltips' lines.</summary>
        private static List<RumouredPrice> Rumours()
        {
            var result = new List<RumouredPrice>();
            var heard = Campaign.Current?.GetCampaignBehavior<ITradeRumorCampaignBehavior>()?.TradeRumors;
            if (heard == null) return result;
            foreach (var rumour in heard)
            {
                var settlement = rumour?.Settlement;
                var item = rumour?.ItemCategory;
                if (settlement == null || item == null) continue;
                var remaining = rumour.RumorEndTime.RemainingDaysFromNow;
                if (remaining <= 0) continue;
                result.Add(new RumouredPrice
                {
                    ItemId = item.StringId,
                    TownId = settlement.StringId,
                    TownName = settlement.Name?.ToString(),
                    SellPrice = rumour.SellPrice,
                    DaysOld = Math.Max(0, TradeAdvice.RumourLifetimeDays - remaining),
                });
            }

            return result;
        }

        /// <summary>Hours of travel to each tip's best town at the party's speed, as the arena's tournament list counts them.</summary>
        private static void AddTravel(List<TradeTip> tips, Settlement here)
        {
            var party = MobileParty.MainParty;
            if (here == null || party == null) return;
            var navigation = party.NavigationCapability == MobileParty.NavigationType.None ? MobileParty.NavigationType.Default : party.NavigationCapability;
            double speed;
            try
            {
                speed = party.IsActive ? party.Speed : double.NaN;
            }
            catch
            {
                speed = double.NaN;
            }

            foreach (var tip in tips)
            {
                var target = tip.Best == null ? null : Settlement.Find(tip.Best.TownId);
                if (target == null) continue;
                try
                {
                    tip.TravelHours = ArenaList.TravelHours(DistanceHelper.FindClosestDistanceFromSettlementToSettlement(here, target, navigation), speed);
                }
                catch (Exception ex)
                {
                    Log.Debug("Trade tips: no distance to " + target.StringId + " (" + ex.Message + ").");
                }
            }
        }
    }

    /// <summary>Data source of SnsTradePanel.xml: the title bar, the summary and the tips.</summary>
    internal sealed class TradePanelVM : ViewModel
    {
        // The prefab's sizes: the frame and panel borders (6), the title bar (50), the summary (to 116), the tips'
        // section margins (10 below, 6 + 6 inside), a tip's margins (5 + 6, 3 between tips), its name line (26) and each
        // further line (22). The panel grows with its tips up to MaxPanelHeight, then the tips scroll.
        private const float MaxPanelHeight = 640;
        private const float FoldedHeight = 56;
        private const float SummaryOnlyHeight = 126;
        private const float AroundTips = 144;

        private string _titleText;
        private string _summaryText;
        private string _toggleText;
        private string _hintText = string.Empty;
        private bool _isShown = true;
        private bool _isOpen;
        private bool _hasRows;
        private float _panelHeight = FoldedHeight;
        private float _tipsHeight;
        private BasicTooltipViewModel _titleHint;
        private MBBindingList<TradeRowVM> _rows;

        public TradePanelVM(bool open)
        {
            TitleText = TradeAdvice.PanelTitle;
            SummaryText = string.Empty;
            TitleHint = new BasicTooltipViewModel(() => _hintText);
            Rows = new MBBindingList<TradeRowVM>();
            IsOpen = open;
            ToggleText = open ? TradeAdvice.HideButton : TradeAdvice.ShowButton;
        }

        /// <summary>Shows <paramref name="tips"/> (already in order); rows stay in place while the goods don't change.</summary>
        internal void Update(string summary, string hint, TradeDetail detail, List<TradeTip> tips)
        {
            tips = tips ?? new List<TradeTip>();
            SummaryText = summary ?? string.Empty;
            _hintText = hint ?? string.Empty;
            var same = Rows.Count == tips.Count;
            for (var i = 0; same && i < tips.Count; i++) same = Rows[i].ItemId == tips[i].ItemId;
            if (same)
            {
                for (var i = 0; i < tips.Count; i++) Rows[i].Update(tips[i], detail);
            }

            if (!same)
            {
                Rows.Clear();
                foreach (var tip in tips) Rows.Add(new TradeRowVM(tip, detail));
            }

            _tipsHeight = tips.Count * TipHeight(detail);
            Relayout();
        }

        /// <summary>A tip's height in the prefab at <paramref name="detail"/>: name and profit lines, plus one per further figure.</summary>
        internal static float TipHeight(TradeDetail detail)
            => 5 + 26 + 22 + (detail.Quantity ? 22 : 0) + (detail.SecondTown ? 22 : 0) + (detail.AgeAndTravel ? 22 : 0) + 6 + 3;

        private void Relayout()
        {
            HasRows = IsOpen && Rows.Count > 0;
            PanelHeight = !IsOpen ? FoldedHeight : Rows.Count == 0 ? SummaryOnlyHeight : Math.Min(MaxPanelHeight, AroundTips + _tipsHeight);
        }

        public void ExecuteToggle() => TradePanel.Toggle();

        [DataSourceProperty]
        public string TitleText
        {
            get => _titleText;
            set
            {
                if (value == _titleText) return;
                _titleText = value;
                OnPropertyChangedWithValue(value, nameof(TitleText));
            }
        }

        [DataSourceProperty]
        public string SummaryText
        {
            get => _summaryText;
            set
            {
                if (value == _summaryText) return;
                _summaryText = value;
                OnPropertyChangedWithValue(value, nameof(SummaryText));
            }
        }

        [DataSourceProperty]
        public string ToggleText
        {
            get => _toggleText;
            set
            {
                if (value == _toggleText) return;
                _toggleText = value;
                OnPropertyChangedWithValue(value, nameof(ToggleText));
            }
        }

        /// <summary>False while an item's tooltip or the item preview is open (the panel would cover it).</summary>
        [DataSourceProperty]
        public bool IsShown
        {
            get => _isShown;
            set
            {
                if (value == _isShown) return;
                _isShown = value;
                OnPropertyChangedWithValue(value, nameof(IsShown));
            }
        }

        /// <summary>The list is open; folded, only the title bar shows.</summary>
        [DataSourceProperty]
        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (value == _isOpen) return;
                _isOpen = value;
                OnPropertyChangedWithValue(value, nameof(IsOpen));
                ToggleText = value ? TradeAdvice.HideButton : TradeAdvice.ShowButton;
                Relayout();
            }
        }

        /// <summary>The tips' section shows: the panel is open and lists at least one tip.</summary>
        [DataSourceProperty]
        public bool HasRows
        {
            get => _hasRows;
            set
            {
                if (value == _hasRows) return;
                _hasRows = value;
                OnPropertyChangedWithValue(value, nameof(HasRows));
            }
        }

        /// <summary>The frame's height: the title bar alone when folded, else the summary and the tips (scrolling past the cap).</summary>
        [DataSourceProperty]
        public float PanelHeight
        {
            get => _panelHeight;
            set
            {
                if (Math.Abs(value - _panelHeight) < 0.5f) return;
                _panelHeight = value;
                OnPropertyChangedWithValue(value, nameof(PanelHeight));
            }
        }

        [DataSourceProperty]
        public BasicTooltipViewModel TitleHint
        {
            get => _titleHint;
            set
            {
                if (value == _titleHint) return;
                _titleHint = value;
                OnPropertyChangedWithValue(value, nameof(TitleHint));
            }
        }

        [DataSourceProperty]
        public MBBindingList<TradeRowVM> Rows
        {
            get => _rows;
            set
            {
                if (value == _rows) return;
                _rows = value;
                OnPropertyChangedWithValue(value, nameof(Rows));
            }
        }
    }

    /// <summary>One good of the panel: its name and town, then one line per figure the player's Trade skill shows.</summary>
    internal sealed class TradeRowVM : ViewModel
    {
        private string _nameText;
        private string _profitText;
        private string _quantityText;
        private string _secondText;
        private string _ageText;
        private bool _hasQuantity;
        private bool _hasSecond;
        private bool _hasAge;

        public TradeRowVM(TradeTip tip, TradeDetail detail) => Update(tip, detail);

        public string ItemId { get; private set; }

        internal void Update(TradeTip tip, TradeDetail detail)
        {
            ItemId = tip?.ItemId;
            NameText = TradeAdvice.RowName(tip);
            ProfitText = TradeAdvice.ProfitLine(tip, detail);
            QuantityText = TradeAdvice.QuantityLine(tip, detail) ?? string.Empty;
            HasQuantity = QuantityText.Length > 0;
            SecondText = TradeAdvice.SecondLine(tip, detail) ?? string.Empty;
            HasSecond = SecondText.Length > 0;
            AgeText = TradeAdvice.AgeLine(tip, detail) ?? string.Empty;
            HasAge = AgeText.Length > 0;
        }

        [DataSourceProperty]
        public string NameText
        {
            get => _nameText;
            set
            {
                if (value == _nameText) return;
                _nameText = value;
                OnPropertyChangedWithValue(value, nameof(NameText));
            }
        }

        [DataSourceProperty]
        public string ProfitText
        {
            get => _profitText;
            set
            {
                if (value == _profitText) return;
                _profitText = value;
                OnPropertyChangedWithValue(value, nameof(ProfitText));
            }
        }

        [DataSourceProperty]
        public string QuantityText
        {
            get => _quantityText;
            set
            {
                if (value == _quantityText) return;
                _quantityText = value;
                OnPropertyChangedWithValue(value, nameof(QuantityText));
            }
        }

        [DataSourceProperty]
        public string SecondText
        {
            get => _secondText;
            set
            {
                if (value == _secondText) return;
                _secondText = value;
                OnPropertyChangedWithValue(value, nameof(SecondText));
            }
        }

        [DataSourceProperty]
        public string AgeText
        {
            get => _ageText;
            set
            {
                if (value == _ageText) return;
                _ageText = value;
                OnPropertyChangedWithValue(value, nameof(AgeText));
            }
        }

        [DataSourceProperty]
        public bool HasQuantity
        {
            get => _hasQuantity;
            set
            {
                if (value == _hasQuantity) return;
                _hasQuantity = value;
                OnPropertyChangedWithValue(value, nameof(HasQuantity));
            }
        }

        [DataSourceProperty]
        public bool HasSecond
        {
            get => _hasSecond;
            set
            {
                if (value == _hasSecond) return;
                _hasSecond = value;
                OnPropertyChangedWithValue(value, nameof(HasSecond));
            }
        }

        [DataSourceProperty]
        public bool HasAge
        {
            get => _hasAge;
            set
            {
                if (value == _hasAge) return;
                _hasAge = value;
                OnPropertyChangedWithValue(value, nameof(HasAge));
            }
        }
    }
}
