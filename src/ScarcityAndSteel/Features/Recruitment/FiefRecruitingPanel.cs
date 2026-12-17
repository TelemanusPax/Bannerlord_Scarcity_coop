using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SandBox.GauntletUI;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// The "Recruiting by lords" panel on the right of the Clan screen's Fiefs page, below the governor (DECISIONS RE45):
    /// Allow and Deny for all the clan's fiefs, and for the selected fief's town and villages one by one.
    /// Native Gauntlet only: its own small layer (movie SnsFiefRecruiting) on the Clan screen, added while the Fiefs page
    /// is in front and removed as soon as it is not. The layer takes only the mouse, and only over the panel (the movie's
    /// root takes no events), so the screen keeps its keyboard and every click elsewhere. The panel hides while the
    /// screen's own selection popup (governors, members) is open. Local UI; a choice travels through
    /// <see cref="FiefRecruiting.Choose"/>.
    /// </summary>
    internal static class FiefRecruitingPanel
    {
        public const string MovieName = "SnsFiefRecruiting";
        private const string LayerName = "ScarcityAndSteelFiefRecruiting";
        private const int LayerOrder = 50; // above the Clan screen's own layer, below the mod's windows (1000)
        private const double RefreshSeconds = 0.25;

        private static readonly System.Reflection.PropertyInfo DataSource = AccessTools.Property(typeof(GauntletClanScreen), "_dataSource");

        private static ScreenBase _screen;
        private static GauntletLayer _layer;
        private static GauntletMovieIdentifier _movie;
        private static FiefRecruitingVM _viewModel;
        private static bool _failed;
        private static DateTime _nextRefreshUtc;

        /// <summary>The panel's view model while it is up (for the autotest), else null.</summary>
        internal static FiefRecruitingVM ViewModel => _viewModel;

        public static bool IsShown => _viewModel != null && _viewModel.IsShown;

        /// <summary>Called every frame: shows the panel on the Clan screen's Fiefs page, removes it everywhere else.</summary>
        public static void Tick()
        {
            if (_layer == null && _failed) return;
            try
            {
                var top = ScreenManager.TopScreen;
                var wanted = Unwanted(top, out var clanScreen) == null;
                if (_layer != null && (!wanted || top != _screen || _screen.IsFinalized || !_screen.HasLayer(_layer))) Remove();
                if (wanted && _layer == null)
                {
                    Show(top);
                    _nextRefreshUtc = DateTime.MinValue;
                }

                if (_viewModel == null) return;
                _viewModel.IsShown = clanScreen.CardSelectionPopup == null || !clanScreen.CardSelectionPopup.IsVisible;
                if (DateTime.UtcNow >= _nextRefreshUtc) Refresh(clanScreen);
            }
            catch (Exception ex)
            {
                // A broken panel must not cost the Clan screen: drop it and stop trying until the next campaign.
                _failed = true;
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "fiefs page panel");
                Remove();
            }
        }

        /// <summary>New campaign, load or the end of one: a broken panel may try again.</summary>
        public static void Reset()
        {
            Remove();
            _failed = false;
        }

        /// <summary>The game's view model of the Clan screen, or null.</summary>
        internal static ClanManagementVM ClanScreenOf(ScreenBase screen)
            => screen is GauntletClanScreen ? DataSource?.GetValue(screen) as ClanManagementVM : null;

        /// <summary>Why the panel is not wanted now, or null when it is (then <paramref name="clanScreen"/> is the screen's view model).</summary>
        internal static string Unwanted(ScreenBase top, out ClanManagementVM clanScreen)
        {
            clanScreen = null;
            if (top == null || top.IsFinalized) return "no screen";
            if (!(top is GauntletClanScreen)) return "top screen is " + top.GetType().Name;
            if (Campaign.Current == null || Hero.MainHero?.Clan == null) return "no campaign";
            if (!Settings.On(K.RecruitLordAccess)) return K.RecruitLordAccess + " is off";
            var found = ClanScreenOf(top);
            if (found == null) return "the Clan screen can't be read";
            if (!found.IsFiefsSelected) return "another page is open";
            clanScreen = found;
            return null;
        }

        /// <summary>The panel again from what applies now (after a choice, and a few times a second for the selected fief).</summary>
        internal static void Refresh(ClanManagementVM clanScreen = null)
        {
            _nextRefreshUtc = DateTime.UtcNow.AddSeconds(RefreshSeconds);
            var viewModel = _viewModel;
            if (viewModel == null) return;
            clanScreen = clanScreen ?? ClanScreenOf(_screen);
            viewModel.Update(Hero.MainHero?.Clan, clanScreen?.ClanFiefs?.CurrentSelectedFief?.Settlement);
        }

        private static void Show(ScreenBase screen)
        {
            var layer = new GauntletLayer(LayerName, LayerOrder);
            var viewModel = new FiefRecruitingVM();
            try
            {
                var movie = layer.LoadMovie(MovieName, viewModel);
                layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
                screen.AddLayer(layer);
                _screen = screen;
                _layer = layer;
                _movie = movie;
                _viewModel = viewModel;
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
            if (layer == null) return;
            try
            {
                layer.InputRestrictions.ResetInputRestrictions();
                if (movie != null) layer.ReleaseMovie(movie);
                if (screen != null && !screen.IsFinalized && screen.HasLayer(layer)) screen.RemoveLayer(layer);
            }
            catch (Exception ex)
            {
                Log.Debug("Fiefs page panel: removing it: " + ex.Message);
            }

            try
            {
                viewModel?.OnFinalize();
            }
            catch (Exception ex)
            {
                Log.Debug("Fiefs page panel: finalizing it: " + ex.Message);
            }
        }
    }

    /// <summary>Data source of SnsFiefRecruiting.xml: the row for all the clan's fiefs and the selected fief's rows.</summary>
    internal sealed class FiefRecruitingVM : ViewModel
    {
        // The prefab's sizes: a row and its margin (72), and how many fit above the screen's bar; more of them scroll.
        // Middle-earth's row of realms, clans and lords takes the room of one.
        private const float RowHeight = 72;
        private static int RowsShown => GameWorld.MiddleEarth ? 4 : 5;

        private string _titleText = "Recruiting by lords";
        private string _summaryText = string.Empty;
        private string _fiefText = string.Empty;
        private bool _isShown = true;
        private bool _hasFief;
        private float _rowsHeight;
        private HintViewModel _titleHint;
        private FiefRecruitingRowVM _allRow;
        private RecruitAllowRowVM _allowRow;
        private bool _hasAllowRow;
        private MBBindingList<FiefRecruitingRowVM> _rows;

        public FiefRecruitingVM()
        {
            TitleHint = new HintViewModel(new TaleWorlds.Localization.TextObject("{=!}" + (GameWorld.MiddleEarth
                ? "Your fiefs are denied until you allow them.\n"
                  + "Allow: the lords of the fief's realm (not its mercenaries) recruit here, and others whose relation with you or the realm's ruler is above "
                  + Settings.Int(K.RecruitRightsRealmRelation) + ".\n"
                  + "Deny: only your own clan does, and those you allow by name.\n"
                  + "Lords, clans, realms: whom you allow by name in all your fiefs, open or denied, unless at war with them.\n"
                  + "Another player still may where you have granted them recruiting rights.\n"
                  + "Fiefs you win later follow \"All my fiefs\"."
                : "Allow: other clans recruit here as usual.\n"
                  + "Deny: only your own clan does. Lords of other clans, your realm's too, get no volunteers, and neither they nor other clans' caravans hire in the tavern.\n"
                  + "Another player still may where you have granted them recruiting rights.\n"
                  + "Fiefs you win later follow \"All my fiefs\".")));
            AllRow = new FiefRecruitingRowVM(FiefRecruitingTable.AllFiefs, "All my fiefs");
            AllowRow = new RecruitAllowRowVM();
            HasAllowRow = GameWorld.MiddleEarth;
            Rows = new MBBindingList<FiefRecruitingRowVM>();
        }

        /// <summary>Shows what <paramref name="clan"/> has chosen, with the rows of <paramref name="fief"/> (a town or castle, or null).</summary>
        internal void Update(Clan clan, Settlement fief)
        {
            if (clan == null) return;
            var table = FiefRecruiting.Table;
            var canChange = clan.Leader == Hero.MainHero && SnsNet.Available;
            SummaryText = !canChange
                ? clan.Leader != Hero.MainHero ? "Only the leader of your clan can change this." : "The host's game can't be reached from here (see the mod's log)."
                : GameWorld.MiddleEarth ? "Nobody else recruits in your fiefs until you allow them."
                : "Deny keeps the recruits there for your own clan.";

            var defaultClosed = FiefRecruiting.DefaultClosed(clan);
            var own = clan.Settlements.Where(PartnerRights.IsFief).Select(s => s.StringId);
            AllRow.Update(clan, table.StateOf(clan.StringId, own, defaultClosed), canChange);
            if (HasAllowRow) AllowRow.Update(clan, canChange);

            var places = PlacesOf(clan, fief);
            HasFief = places.Count > 0;
            FiefText = fief?.Name?.ToString() ?? string.Empty;
            var same = Rows.Count == places.Count;
            for (var i = 0; same && i < places.Count; i++) same = Rows[i].SettlementId == places[i].StringId;
            if (!same)
            {
                Rows.Clear();
                foreach (var place in places) Rows.Add(new FiefRecruitingRowVM(place.StringId, place.Name?.ToString() ?? place.StringId));
            }

            RowsHeight = RowHeight * Math.Min(Rows.Count, RowsShown);
            foreach (var row in Rows)
                row.Update(clan, table.IsClosed(clan.StringId, row.SettlementId, defaultClosed) ? FiefAccessState.Closed : FiefAccessState.Open, canChange);
        }

        /// <summary>Where recruits are offered in a town or castle: the place itself where it has any (a castle only in Middle-earth) and its villages.</summary>
        internal static List<Settlement> PlacesOf(Clan clan, Settlement fief)
        {
            var places = new List<Settlement>();
            if (fief == null || fief.OwnerClan != clan) return places;
            if (PartnerRights.IsFief(fief)) places.Add(fief);
            foreach (var village in fief.BoundVillages)
                if (village?.Settlement != null) places.Add(village.Settlement);
            return places;
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            AllRow?.OnFinalize();
            AllowRow?.OnFinalize();
            foreach (var row in Rows) row.OnFinalize();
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

        /// <summary>The selected fief's name, over the rows of its town and villages.</summary>
        [DataSourceProperty]
        public string FiefText
        {
            get => _fiefText;
            set
            {
                if (value == _fiefText) return;
                _fiefText = value;
                OnPropertyChangedWithValue(value, nameof(FiefText));
            }
        }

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

        [DataSourceProperty]
        public bool HasFief
        {
            get => _hasFief;
            set
            {
                if (value == _hasFief) return;
                _hasFief = value;
                OnPropertyChangedWithValue(value, nameof(HasFief));
            }
        }

        /// <summary>The height of the selected fief's rows: as many as there are, up to <see cref="RowsShown"/>.</summary>
        [DataSourceProperty]
        public float RowsHeight
        {
            get => _rowsHeight;
            set
            {
                if (Math.Abs(value - _rowsHeight) < 0.5f) return;
                _rowsHeight = value;
                OnPropertyChangedWithValue(value, nameof(RowsHeight));
            }
        }

        /// <summary>Where the panel begins: below the governor's name, which takes a line more in Middle-earth.</summary>
        [DataSourceProperty]
        public float PanelTop => GameWorld.MiddleEarth ? 428 : 412;

        [DataSourceProperty]
        public HintViewModel TitleHint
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
        public FiefRecruitingRowVM AllRow
        {
            get => _allRow;
            set
            {
                if (value == _allRow) return;
                _allRow = value;
                OnPropertyChangedWithValue(value, nameof(AllRow));
            }
        }

        /// <summary>Middle-earth: the realms, clans and lords the clan allows in all its fiefs.</summary>
        [DataSourceProperty]
        public RecruitAllowRowVM AllowRow
        {
            get => _allowRow;
            set
            {
                if (value == _allowRow) return;
                _allowRow = value;
                OnPropertyChangedWithValue(value, nameof(AllowRow));
            }
        }

        [DataSourceProperty]
        public bool HasAllowRow
        {
            get => _hasAllowRow;
            set
            {
                if (value == _hasAllowRow) return;
                _hasAllowRow = value;
                OnPropertyChangedWithValue(value, nameof(HasAllowRow));
            }
        }

        [DataSourceProperty]
        public MBBindingList<FiefRecruitingRowVM> Rows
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

    /// <summary>One row (SnsFiefRecruitingRow.xml): a name, how it stands, Allow and Deny.</summary>
    internal sealed class FiefRecruitingRowVM : ViewModel
    {
        private Clan _clan;
        private string _nameText;
        private string _stateText = string.Empty;
        private string _allowText = "Allow";
        private string _denyText = "Deny";
        private bool _isAllowed;
        private bool _isDenied;
        private bool _canChange;

        public FiefRecruitingRowVM(string settlementId, string name)
        {
            SettlementId = settlementId;
            _nameText = name;
        }

        /// <summary>The town or village, or <see cref="FiefRecruitingTable.AllFiefs"/>.</summary>
        internal string SettlementId { get; }

        internal void Update(Clan clan, FiefAccessState state, bool canChange)
        {
            _clan = clan;
            IsAllowed = state == FiefAccessState.Open;
            IsDenied = state == FiefAccessState.Closed;
            StateText = state == FiefAccessState.Open ? "allowed" : state == FiefAccessState.Closed ? "denied" : "some denied";
            CanChange = canChange;
        }

        public void ExecuteAllow() => Choose(false);

        public void ExecuteDeny() => Choose(true);

        private void Choose(bool closed)
        {
            try
            {
                FiefRecruiting.Choose(_clan, SettlementId, closed);
                FiefRecruitingPanel.Refresh();
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "choice");
            }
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
        public string StateText
        {
            get => _stateText;
            set
            {
                if (value == _stateText) return;
                _stateText = value;
                OnPropertyChangedWithValue(value, nameof(StateText));
            }
        }

        [DataSourceProperty]
        public string AllowText
        {
            get => _allowText;
            set
            {
                if (value == _allowText) return;
                _allowText = value;
                OnPropertyChangedWithValue(value, nameof(AllowText));
            }
        }

        [DataSourceProperty]
        public string DenyText
        {
            get => _denyText;
            set
            {
                if (value == _denyText) return;
                _denyText = value;
                OnPropertyChangedWithValue(value, nameof(DenyText));
            }
        }

        [DataSourceProperty]
        public bool IsAllowed
        {
            get => _isAllowed;
            set
            {
                if (value == _isAllowed) return;
                _isAllowed = value;
                OnPropertyChangedWithValue(value, nameof(IsAllowed));
            }
        }

        [DataSourceProperty]
        public bool IsDenied
        {
            get => _isDenied;
            set
            {
                if (value == _isDenied) return;
                _isDenied = value;
                OnPropertyChangedWithValue(value, nameof(IsDenied));
            }
        }

        [DataSourceProperty]
        public bool CanChange
        {
            get => _canChange;
            set
            {
                if (value == _canChange) return;
                _canChange = value;
                OnPropertyChangedWithValue(value, nameof(CanChange));
            }
        }
    }
}
