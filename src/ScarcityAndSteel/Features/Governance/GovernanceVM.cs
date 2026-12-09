using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Governance
{
    /// <summary>Opens the Governance window (movie "SnsGovernance") on the overlay the settings screen uses.</summary>
    internal static class GovernanceWindow
    {
        public const string MovieName = "SnsGovernance";

        /// <summary>The settlement's page (or the realm's when the settlement is null). Purely local UI.</summary>
        public static void Open(Settlement settlement, Kingdom kingdom)
        {
            if (!NetworkRole.HasLocalPlayer || Campaign.Current == null) return;
            if (!Settings.On(K.GovWindow))
            {
                GovMessages.Info("The Governance window is switched off in the Scarcity & Steel settings (Government and approval).");
                return;
            }

            OverlayHost.Open(MovieName, new GovernanceVM(settlement, kingdom));
        }

        /// <summary>Hotkey: the settlement the player is in, else the player's realm.</summary>
        public static void OpenForHotkey() => Open(Settlement.CurrentSettlement, null);
    }

    /// <summary>
    /// The Governance window: a settlement page and a realm page, each showing every registered
    /// <see cref="GovernanceSection"/> that applies (generic rows: text, line, meter, slider, button). Rebuilt when
    /// <see cref="GovernancePanels.Changed"/> or <see cref="SnsNet.StateReceived"/> fires, when campaign time moves on,
    /// and on Refresh (which also lets sections ask for fresh state); rows are updated in place when the layout is
    /// unchanged, so the scroll position stays. Nothing here changes campaign state: sliders and buttons call the
    /// sections' own commit and execute actions.
    /// </summary>
    internal sealed class GovernanceVM : ViewModel
    {
        private const float RebuildEveryHours = 0.5f;

        private readonly Settlement _settlement;
        private readonly Kingdom _kingdom;
        private PanelScope _page;
        private bool _dirty;
        private double _builtAtHours = double.NaN;
        private float _clock;
        private string _layout = "";

        private string _titleText;
        private string _subtitleText;
        private string _settlementTabText;
        private string _realmTabText;
        private bool _hasSettlementTab;
        private bool _hasRealmTab;
        private bool _isSettlementPage;
        private bool _isRealmPage;
        private string _emptyText;
        private bool _hasEmptyText;
        private string _statusText;
        private MBBindingList<GovSectionVM> _sections = new MBBindingList<GovSectionVM>();

        public GovernanceVM(Settlement settlement, Kingdom kingdom)
        {
            _settlement = settlement;
            _kingdom = kingdom ?? Hero.MainHero?.Clan?.Kingdom ?? settlement?.MapFaction as Kingdom;
            if (_kingdom != null && _kingdom.IsEliminated) _kingdom = null;
            _page = _settlement != null ? PanelScope.Settlement : PanelScope.Realm;
            TitleText = "Governance";
            HasSettlementTab = _settlement != null;
            HasRealmTab = _kingdom != null;
            SettlementTabText = _settlement != null ? Gov.Name(_settlement) : "";
            RealmTabText = _kingdom != null ? "Realm: " + Gov.Name(_kingdom) : "";
            GovernancePanels.Changed += OnChanged;
            SnsNet.StateReceived += OnStateReceived;
            Load(true);
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            GovernancePanels.Changed -= OnChanged;
            SnsNet.StateReceived -= OnStateReceived;
        }

        /// <summary>Called every frame while the window is open (GovernanceWindowFeature.OnApplicationTick).</summary>
        public void Tick(float dt)
        {
            _clock += dt;
            var busy = false;
            foreach (var section in Sections)
            {
                foreach (var row in section.Rows)
                {
                    row.Tick(_clock);
                    if (row.IsBusy) busy = true;
                }
            }

            if (busy || Input.IsKeyDown(InputKey.LeftMouseButton)) return;
            var now = CampaignTime.Now.ToHours;
            if (_dirty || double.IsNaN(_builtAtHours) || Math.Abs(now - _builtAtHours) >= RebuildEveryHours) Rebuild();
        }

        internal void MarkDirty() => _dirty = true;

        public void ExecuteShowSettlement() => ShowPage(PanelScope.Settlement);

        public void ExecuteShowRealm() => ShowPage(PanelScope.Realm);

        public void ExecuteRefresh()
        {
            Load(true);
            StatusText = "Refreshed.";
        }

        public void ExecuteClose() => OverlayHost.Close();

        private void ShowPage(PanelScope page)
        {
            if (page == _page) return;
            if (page == PanelScope.Settlement && _settlement == null) return;
            if (page == PanelScope.Realm && _kingdom == null) return;
            _page = page;
            Load(true);
        }

        private void OnChanged() => _dirty = true;

        private void OnStateReceived(string topic, string key) => _dirty = true;

        /// <summary>Lets the sections ask for fresh state (SnsNet queries), then builds the page.</summary>
        private void Load(bool callOnOpen)
        {
            if (callOnOpen)
            {
                foreach (var section in Applicable())
                {
                    try
                    {
                        if (_page == PanelScope.Settlement) section.OnOpen(_settlement);
                        else section.OnOpen(_kingdom);
                    }
                    catch (Exception ex)
                    {
                        Log.Error(GovernanceWindowFeature.FeatureId, ex, "section " + section.Id + " OnOpen");
                    }
                }
            }

            _layout = ""; // a page change or refresh rebuilds the rows
            Rebuild();
        }

        private List<GovernanceSection> Applicable()
        {
            var list = new List<GovernanceSection>();
            foreach (var section in GovernancePanels.For(_page))
            {
                try
                {
                    var applies = _page == PanelScope.Settlement
                        ? _settlement != null && section.AppliesTo(_settlement)
                        : _kingdom != null && section.AppliesTo(_kingdom);
                    if (applies) list.Add(section);
                }
                catch (Exception ex)
                {
                    Log.Error(GovernanceWindowFeature.FeatureId, ex, "section " + section.Id + " AppliesTo");
                }
            }

            return list;
        }

        private void Rebuild()
        {
            _dirty = false;
            _builtAtHours = CampaignTime.Now.ToHours;
            IsSettlementPage = _page == PanelScope.Settlement;
            IsRealmPage = _page == PanelScope.Realm;
            SubtitleText = _page == PanelScope.Settlement ? DescribeSettlement(_settlement) : DescribeRealm(_kingdom);

            var built = new List<KeyValuePair<GovernanceSection, PanelContent>>();
            foreach (var section in Applicable())
            {
                var content = new PanelContent();
                try
                {
                    if (_page == PanelScope.Settlement) section.Build(_settlement, content);
                    else section.Build(_kingdom, content);
                }
                catch (Exception ex)
                {
                    Log.Error(GovernanceWindowFeature.FeatureId, ex, "section " + section.Id + " Build");
                    content.Items.Clear();
                    content.Text("This section hit an error (see the Scarcity & Steel log).", PanelTone.Bad);
                }

                built.Add(new KeyValuePair<GovernanceSection, PanelContent>(section, content));
            }

            var layout = Layout(built);
            if (layout == _layout && Sections.Count == built.Count)
            {
                for (var i = 0; i < built.Count; i++) Sections[i].Update(built[i].Key, built[i].Value.Items);
            }
            else
            {
                _layout = layout;
                var sections = new MBBindingList<GovSectionVM>();
                foreach (var pair in built) sections.Add(new GovSectionVM(this, pair.Key, pair.Value.Items));
                Sections = sections;
            }

            HasEmptyText = built.Count == 0;
            EmptyText = built.Count > 0 ? "" : _page == PanelScope.Settlement
                ? "Nothing to show for this settlement."
                : _kingdom == null ? "You are not part of a realm." : "Nothing to show for this realm.";
        }

        private static string Layout(List<KeyValuePair<GovernanceSection, PanelContent>> built)
        {
            var sb = new StringBuilder();
            foreach (var pair in built)
            {
                sb.Append(pair.Key.Id).Append('{');
                foreach (var item in pair.Value.Items) sb.Append((int)item.Kind).Append(':').Append(item.Id ?? "").Append(';');
                sb.Append('}');
            }

            return sb.ToString();
        }

        private static string DescribeSettlement(Settlement settlement)
        {
            if (settlement == null) return "";
            var kind = settlement.IsTown ? "Town" : settlement.IsCastle ? "Castle" : settlement.IsVillage ? "Village" : "Settlement";
            var text = kind + " of " + Gov.Name(settlement);
            var owner = settlement.OwnerClan;
            if (owner != null) text += ", held by the " + Gov.Name(owner) + " clan";
            if (settlement.MapFaction is Kingdom realm) text += " (" + Gov.Name(realm) + ")";
            return text + ".";
        }

        private static string DescribeRealm(Kingdom kingdom)
        {
            if (kingdom == null) return "";
            var ruler = kingdom.RulingClan?.Leader;
            return Gov.Name(kingdom) + (ruler != null ? ", ruled by " + ruler.Name : "") + ": " + kingdom.Clans.Count + " clans, " +
                   kingdom.Fiefs.Count + " towns and castles.";
        }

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
        public string SubtitleText
        {
            get => _subtitleText;
            set
            {
                if (value == _subtitleText) return;
                _subtitleText = value;
                OnPropertyChangedWithValue(value, nameof(SubtitleText));
            }
        }

        [DataSourceProperty]
        public string SettlementTabText
        {
            get => _settlementTabText;
            set
            {
                if (value == _settlementTabText) return;
                _settlementTabText = value;
                OnPropertyChangedWithValue(value, nameof(SettlementTabText));
            }
        }

        [DataSourceProperty]
        public string RealmTabText
        {
            get => _realmTabText;
            set
            {
                if (value == _realmTabText) return;
                _realmTabText = value;
                OnPropertyChangedWithValue(value, nameof(RealmTabText));
            }
        }

        [DataSourceProperty]
        public bool HasSettlementTab
        {
            get => _hasSettlementTab;
            set
            {
                if (value == _hasSettlementTab) return;
                _hasSettlementTab = value;
                OnPropertyChangedWithValue(value, nameof(HasSettlementTab));
            }
        }

        [DataSourceProperty]
        public bool HasRealmTab
        {
            get => _hasRealmTab;
            set
            {
                if (value == _hasRealmTab) return;
                _hasRealmTab = value;
                OnPropertyChangedWithValue(value, nameof(HasRealmTab));
            }
        }

        [DataSourceProperty]
        public bool IsSettlementPage
        {
            get => _isSettlementPage;
            set
            {
                if (value == _isSettlementPage) return;
                _isSettlementPage = value;
                OnPropertyChangedWithValue(value, nameof(IsSettlementPage));
            }
        }

        [DataSourceProperty]
        public bool IsRealmPage
        {
            get => _isRealmPage;
            set
            {
                if (value == _isRealmPage) return;
                _isRealmPage = value;
                OnPropertyChangedWithValue(value, nameof(IsRealmPage));
            }
        }

        [DataSourceProperty]
        public string EmptyText
        {
            get => _emptyText;
            set
            {
                if (value == _emptyText) return;
                _emptyText = value;
                OnPropertyChangedWithValue(value, nameof(EmptyText));
            }
        }

        [DataSourceProperty]
        public bool HasEmptyText
        {
            get => _hasEmptyText;
            set
            {
                if (value == _hasEmptyText) return;
                _hasEmptyText = value;
                OnPropertyChangedWithValue(value, nameof(HasEmptyText));
            }
        }

        [DataSourceProperty]
        public string StatusText
        {
            get => _statusText;
            set
            {
                if (value == _statusText) return;
                _statusText = value;
                OnPropertyChangedWithValue(value, nameof(StatusText));
            }
        }

        [DataSourceProperty]
        public MBBindingList<GovSectionVM> Sections
        {
            get => _sections;
            set
            {
                if (value == _sections) return;
                _sections = value;
                OnPropertyChangedWithValue(value, nameof(Sections));
            }
        }
    }

    /// <summary>One section: a heading and its rows.</summary>
    internal sealed class GovSectionVM : ViewModel
    {
        private readonly GovernanceVM _owner;
        private string _titleText;
        private MBBindingList<GovRowVM> _rows = new MBBindingList<GovRowVM>();

        public GovSectionVM(GovernanceVM owner, GovernanceSection section, List<PanelItem> items)
        {
            _owner = owner;
            Id = section.Id;
            var rows = new MBBindingList<GovRowVM>();
            foreach (var item in items) rows.Add(new GovRowVM(owner, section.Id, item));
            Rows = rows;
            TitleText = section.Title ?? section.Id;
        }

        public string Id { get; }

        public void Update(GovernanceSection section, List<PanelItem> items)
        {
            TitleText = section.Title ?? section.Id;
            for (var i = 0; i < items.Count && i < Rows.Count; i++) Rows[i].Update(items[i]);
        }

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
        public MBBindingList<GovRowVM> Rows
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

    /// <summary>Extra drawing for a meter: zone bands and a target mark (fractions 0..1). Attached by a section.</summary>
    internal sealed class MeterMarks
    {
        public float RebellionLine;
        public float UnrestLine;
        public float ContentFrom;
        public float Target = -1f;

        private static readonly ConditionalWeakTable<PanelItem, MeterMarks> Table = new ConditionalWeakTable<PanelItem, MeterMarks>();

        public static void Attach(PanelItem item, MeterMarks marks)
        {
            if (item == null || marks == null) return;
            Table.Remove(item);
            Table.Add(item, marks);
        }

        public static MeterMarks Of(PanelItem item) => item != null && Table.TryGetValue(item, out var marks) ? marks : null;
    }

    /// <summary>
    /// One row. Every kind's widgets are in the prefab; the flags show one. A slider commits once, when the player
    /// lets go of it (a quarter second later; the mouse wheel does not move it), and shows the formatted value meanwhile.
    /// </summary>
    internal sealed class GovRowVM : ViewModel
    {
        public const float MeterWidth = 480f;
        private const float CommitDelay = 0.25f;

        private readonly GovernanceVM _owner;
        private readonly string _sectionId;
        private PanelItem _item;
        private int _steps;
        private float _stepSize;
        private bool _pending;
        private bool _announced;
        private float _lastChange;
        private float _now;

        private bool _isText;
        private bool _isLine;
        private bool _isMeter;
        private bool _isSlider;
        private bool _isButton;
        private bool _isToneNeutral;
        private bool _isToneGood;
        private bool _isToneWarning;
        private bool _isToneBad;
        private bool _isEnabled;
        private bool _showDisabledHint;
        private bool _hasHint;
        private string _labelText;
        private string _valueText;
        private HintViewModel _hint;
        private HintViewModel _disabledHint;
        private string _hintSource;
        private string _disabledSource;
        private float _meterFillOffset;
        private bool _showZones;
        private float _zoneRebellionWidth;
        private float _zoneUnrestX;
        private float _zoneUnrestWidth;
        private float _zoneContentX;
        private float _zoneContentWidth;
        private bool _showMarker;
        private float _markerOffset;
        private int _sliderMax;
        private int _sliderValue;

        public GovRowVM(GovernanceVM owner, string sectionId, PanelItem item)
        {
            _owner = owner;
            _sectionId = sectionId;
            Update(item);
        }

        /// <summary>A slider is being dragged or waits to commit: the window doesn't rebuild meanwhile.</summary>
        public bool IsBusy => _pending;

        public void Update(PanelItem item)
        {
            _item = item ?? new PanelItem();
            IsText = _item.Kind == PanelItemKind.Text;
            IsLine = _item.Kind == PanelItemKind.Line;
            IsMeter = _item.Kind == PanelItemKind.Meter;
            IsSlider = _item.Kind == PanelItemKind.Slider;
            IsButton = _item.Kind == PanelItemKind.Button;
            IsToneNeutral = _item.Tone == PanelTone.Neutral;
            IsToneGood = _item.Tone == PanelTone.Good;
            IsToneWarning = _item.Tone == PanelTone.Warning;
            IsToneBad = _item.Tone == PanelTone.Bad;
            LabelText = _item.Label ?? "";
            IsEnabled = _item.Enabled;
            var controls = IsSlider || IsButton;
            ShowDisabledHint = controls && !_item.Enabled;
            var tooltip = TooltipOf(_item);
            HasHint = !string.IsNullOrEmpty(tooltip);
            SetHint(tooltip);
            SetDisabledHint(string.IsNullOrEmpty(_item.DisabledReason) ? "Not available here." : _item.DisabledReason);

            if (IsMeter) UpdateMeter();
            if (IsSlider)
            {
                if (!_pending) UpdateSlider();
            }
            else
            {
                ValueText = _item.Value ?? "";
            }
        }

        public void Tick(float now)
        {
            _now = now;
            if (IsSlider && !_announced)
            {
                // Once the widget is bound: send the range and position again, so a slider whose bindings were
                // applied value-first (clamped to an unset maximum) shows the right position. Echoes are ignored.
                _announced = true;
                OnPropertyChangedWithValue(_sliderMax, nameof(SliderMax));
                OnPropertyChangedWithValue(_sliderValue, nameof(SliderValue));
            }

            if (!_pending) return;
            if (Input.IsKeyDown(InputKey.LeftMouseButton) || now - _lastChange < CommitDelay) return;
            _pending = false;
            var value = ValueAt(_sliderValue);
            if (Math.Abs(value - _item.Current) < 1e-4f) return;
            try
            {
                _item.Commit?.Invoke(value);
                _item.Current = value;
            }
            catch (Exception ex)
            {
                Log.Error(GovernanceWindowFeature.FeatureId, ex, "slider " + _sectionId + "/" + _item.Id);
            }

            _owner.MarkDirty();
        }

        public void ExecuteButton()
        {
            if (!IsButton || !_item.Enabled || _item.Execute == null) return;
            var item = _item;
            if (!string.IsNullOrEmpty(item.ConfirmText))
            {
                InformationManager.ShowInquiry(new InquiryData(item.Label, item.ConfirmText, true, true, "Yes", "No",
                    () => Run(item), null), true);
                return;
            }

            Run(item);
        }

        public void ExecuteBeginHint() => Hint?.ExecuteBeginHint();

        public void ExecuteEndHint() => Hint?.ExecuteEndHint();

        private void Run(PanelItem item)
        {
            try
            {
                item.Execute?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error(GovernanceWindowFeature.FeatureId, ex, "button " + _sectionId + "/" + item.Id);
            }

            _owner.MarkDirty();
        }

        private void UpdateMeter()
        {
            var fraction = Math.Max(0f, Math.Min(1f, _item.Fraction));
            MeterFillOffset = (fraction - 1f) * MeterWidth;
            var marks = MeterMarks.Of(_item);
            ShowZones = marks != null;
            if (marks != null)
            {
                var rebellion = Clamp01(marks.RebellionLine);
                var unrest = Math.Max(rebellion, Clamp01(marks.UnrestLine));
                var content = Math.Max(unrest, Clamp01(marks.ContentFrom));
                ZoneRebellionWidth = rebellion * MeterWidth;
                ZoneUnrestX = rebellion * MeterWidth;
                ZoneUnrestWidth = (unrest - rebellion) * MeterWidth;
                ZoneContentX = content * MeterWidth;
                ZoneContentWidth = (1f - content) * MeterWidth;
            }

            ShowMarker = marks != null && marks.Target >= 0f;
            MarkerOffset = marks != null ? Clamp01(marks.Target) * MeterWidth - 2f : 0f;
        }

        private void UpdateSlider()
        {
            var range = _item.Max - _item.Min;
            if (_item.Step > 0f && range > 0f)
            {
                _steps = Math.Max(1, (int)Math.Round(range / _item.Step));
                _stepSize = range / _steps;
            }
            else
            {
                _steps = 100;
                _stepSize = range > 0f ? range / 100f : 0f;
            }

            SliderMax = _steps;
            var index = _stepSize > 0f ? (int)Math.Round((_item.Current - _item.Min) / _stepSize) : 0;
            _sliderValue = Math.Max(0, Math.Min(_steps, index));
            OnPropertyChangedWithValue(_sliderValue, nameof(SliderValue));
            ValueText = Format(ValueAt(_sliderValue));
        }

        private float ValueAt(int index) => _item.Min + index * _stepSize;

        private string Format(float value)
        {
            try
            {
                if (_item.Format != null) return _item.Format(value);
            }
            catch (Exception ex)
            {
                Log.Debug("[" + GovernanceWindowFeature.FeatureId + "] format " + _item.Id + ": " + ex.Message);
            }

            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string TooltipOf(PanelItem item)
        {
            if (!string.IsNullOrEmpty(item.Tooltip)) return item.Tooltip;
            switch (item.Kind)
            {
                case PanelItemKind.Line:
                case PanelItemKind.Meter:
                    return string.IsNullOrEmpty(item.Value) ? item.Label : item.Label + ": " + item.Value;
                case PanelItemKind.Slider:
                    return item.Label;
                case PanelItemKind.Button:
                    return item.Label;
                default:
                    return null;
            }
        }

        private void SetHint(string text)
        {
            if (text == _hintSource && Hint != null) return;
            _hintSource = text;
            Hint = new HintViewModel(new TextObject("{=!}" + (text ?? "")));
        }

        private void SetDisabledHint(string text)
        {
            if (text == _disabledSource && DisabledHint != null) return;
            _disabledSource = text;
            DisabledHint = new HintViewModel(new TextObject("{=!}" + (text ?? "")));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        [DataSourceProperty]
        public bool IsText
        {
            get => _isText;
            set
            {
                if (value == _isText) return;
                _isText = value;
                OnPropertyChangedWithValue(value, nameof(IsText));
            }
        }

        [DataSourceProperty]
        public bool IsLine
        {
            get => _isLine;
            set
            {
                if (value == _isLine) return;
                _isLine = value;
                OnPropertyChangedWithValue(value, nameof(IsLine));
            }
        }

        [DataSourceProperty]
        public bool IsMeter
        {
            get => _isMeter;
            set
            {
                if (value == _isMeter) return;
                _isMeter = value;
                OnPropertyChangedWithValue(value, nameof(IsMeter));
            }
        }

        [DataSourceProperty]
        public bool IsSlider
        {
            get => _isSlider;
            set
            {
                if (value == _isSlider) return;
                _isSlider = value;
                OnPropertyChangedWithValue(value, nameof(IsSlider));
            }
        }

        [DataSourceProperty]
        public bool IsButton
        {
            get => _isButton;
            set
            {
                if (value == _isButton) return;
                _isButton = value;
                OnPropertyChangedWithValue(value, nameof(IsButton));
            }
        }

        [DataSourceProperty]
        public bool IsToneNeutral
        {
            get => _isToneNeutral;
            set
            {
                if (value == _isToneNeutral) return;
                _isToneNeutral = value;
                OnPropertyChangedWithValue(value, nameof(IsToneNeutral));
            }
        }

        [DataSourceProperty]
        public bool IsToneGood
        {
            get => _isToneGood;
            set
            {
                if (value == _isToneGood) return;
                _isToneGood = value;
                OnPropertyChangedWithValue(value, nameof(IsToneGood));
            }
        }

        [DataSourceProperty]
        public bool IsToneWarning
        {
            get => _isToneWarning;
            set
            {
                if (value == _isToneWarning) return;
                _isToneWarning = value;
                OnPropertyChangedWithValue(value, nameof(IsToneWarning));
            }
        }

        [DataSourceProperty]
        public bool IsToneBad
        {
            get => _isToneBad;
            set
            {
                if (value == _isToneBad) return;
                _isToneBad = value;
                OnPropertyChangedWithValue(value, nameof(IsToneBad));
            }
        }

        [DataSourceProperty]
        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (value == _isEnabled) return;
                _isEnabled = value;
                OnPropertyChangedWithValue(value, nameof(IsEnabled));
            }
        }

        [DataSourceProperty]
        public bool ShowDisabledHint
        {
            get => _showDisabledHint;
            set
            {
                if (value == _showDisabledHint) return;
                _showDisabledHint = value;
                OnPropertyChangedWithValue(value, nameof(ShowDisabledHint));
            }
        }

        /// <summary>The row has a tooltip (rows without one show no empty hover box).</summary>
        [DataSourceProperty]
        public bool HasHint
        {
            get => _hasHint;
            set
            {
                if (value == _hasHint) return;
                _hasHint = value;
                OnPropertyChangedWithValue(value, nameof(HasHint));
            }
        }

        [DataSourceProperty]
        public string LabelText
        {
            get => _labelText;
            set
            {
                if (value == _labelText) return;
                _labelText = value;
                OnPropertyChangedWithValue(value, nameof(LabelText));
            }
        }

        [DataSourceProperty]
        public string ValueText
        {
            get => _valueText;
            set
            {
                if (value == _valueText) return;
                _valueText = value;
                OnPropertyChangedWithValue(value, nameof(ValueText));
            }
        }

        [DataSourceProperty]
        public HintViewModel Hint
        {
            get => _hint;
            set
            {
                if (value == _hint) return;
                _hint = value;
                OnPropertyChangedWithValue(value, nameof(Hint));
            }
        }

        [DataSourceProperty]
        public HintViewModel DisabledHint
        {
            get => _disabledHint;
            set
            {
                if (value == _disabledHint) return;
                _disabledHint = value;
                OnPropertyChangedWithValue(value, nameof(DisabledHint));
            }
        }

        [DataSourceProperty]
        public float MeterFillOffset
        {
            get => _meterFillOffset;
            set
            {
                if (Math.Abs(value - _meterFillOffset) < 0.01f) return;
                _meterFillOffset = value;
                OnPropertyChangedWithValue(value, nameof(MeterFillOffset));
            }
        }

        [DataSourceProperty]
        public bool ShowZones
        {
            get => _showZones;
            set
            {
                if (value == _showZones) return;
                _showZones = value;
                OnPropertyChangedWithValue(value, nameof(ShowZones));
            }
        }

        [DataSourceProperty]
        public float ZoneRebellionWidth
        {
            get => _zoneRebellionWidth;
            set
            {
                if (Math.Abs(value - _zoneRebellionWidth) < 0.01f) return;
                _zoneRebellionWidth = value;
                OnPropertyChangedWithValue(value, nameof(ZoneRebellionWidth));
            }
        }

        [DataSourceProperty]
        public float ZoneUnrestX
        {
            get => _zoneUnrestX;
            set
            {
                if (Math.Abs(value - _zoneUnrestX) < 0.01f) return;
                _zoneUnrestX = value;
                OnPropertyChangedWithValue(value, nameof(ZoneUnrestX));
            }
        }

        [DataSourceProperty]
        public float ZoneUnrestWidth
        {
            get => _zoneUnrestWidth;
            set
            {
                if (Math.Abs(value - _zoneUnrestWidth) < 0.01f) return;
                _zoneUnrestWidth = value;
                OnPropertyChangedWithValue(value, nameof(ZoneUnrestWidth));
            }
        }

        [DataSourceProperty]
        public float ZoneContentX
        {
            get => _zoneContentX;
            set
            {
                if (Math.Abs(value - _zoneContentX) < 0.01f) return;
                _zoneContentX = value;
                OnPropertyChangedWithValue(value, nameof(ZoneContentX));
            }
        }

        [DataSourceProperty]
        public float ZoneContentWidth
        {
            get => _zoneContentWidth;
            set
            {
                if (Math.Abs(value - _zoneContentWidth) < 0.01f) return;
                _zoneContentWidth = value;
                OnPropertyChangedWithValue(value, nameof(ZoneContentWidth));
            }
        }

        [DataSourceProperty]
        public bool ShowMarker
        {
            get => _showMarker;
            set
            {
                if (value == _showMarker) return;
                _showMarker = value;
                OnPropertyChangedWithValue(value, nameof(ShowMarker));
            }
        }

        [DataSourceProperty]
        public float MarkerOffset
        {
            get => _markerOffset;
            set
            {
                if (Math.Abs(value - _markerOffset) < 0.01f) return;
                _markerOffset = value;
                OnPropertyChangedWithValue(value, nameof(MarkerOffset));
            }
        }

        [DataSourceProperty]
        public int SliderMax
        {
            get => _sliderMax;
            set
            {
                if (value == _sliderMax) return;
                _sliderMax = value;
                OnPropertyChangedWithValue(value, nameof(SliderMax));
            }
        }

        /// <summary>Slider position (0..SliderMax). Set by the slider widget while the player drags it.</summary>
        [DataSourceProperty]
        public int SliderValue
        {
            get => _sliderValue;
            set
            {
                if (value == _sliderValue) return;
                _sliderValue = Math.Max(0, Math.Min(_steps, value));
                OnPropertyChangedWithValue(_sliderValue, nameof(SliderValue));
                if (!IsSlider || !_item.Enabled) return;
                _pending = true;
                _lastChange = _now;
                ValueText = Format(ValueAt(_sliderValue));
            }
        }
    }
}
