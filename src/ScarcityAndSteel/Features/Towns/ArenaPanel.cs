using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Helpers;
using SandBox.View.Map;
using SandBox.View.Menu;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// The tournament list beside the arena's menu (towns.arena_info): its own small layer (movie SnsArenaPanel) on the
    /// campaign map, added while the arena's menu is open and removed as soon as it is not. The layer takes only the
    /// mouse, and only over the panel (the movie's root takes no events), so the menu keeps its options, the keyboard and
    /// every click elsewhere. It is hidden while the Esc menu, the encyclopedia or one of the game's own windows over the
    /// menu (the tournament leaderboard, the recruit or town management screens) is open. The list refreshes every second, and at
    /// once after a Track / Untrack. Purely local UI on machines with a player; the one change is the player's own map
    /// tracker.
    /// </summary>
    internal static class ArenaPanel
    {
        public const string MovieName = "SnsArenaPanel";
        private const string LayerName = "ScarcityAndSteelArenaPanel";
        // Above the map's town and party names (MapNameplateLayer, 90), which would otherwise draw over the panel and take
        // its clicks; below the menu and the map notifications (100), the menu's overlay (202), the game's popups and the
        // mod's windows.
        private const int LayerOrder = 95;
        private const double RefreshSeconds = 1;

        private static readonly FieldInfo MenuViewContextField = AccessTools.Field(typeof(MapScreen), "_menuViewContext");

        /// <summary>The game's own windows that open over the menu; the panel hides while one is open.</summary>
        private static readonly FieldInfo[] ViewsOverMenu = new[]
            {
                "_menuTournamentLeaderboard", "_menuTroopSelection", "_menuCharacterDeveloper", "_menuRecruitVolunteers",
                "_menuTownManagement",
            }
            .Select(name => AccessTools.Field(typeof(MenuViewContext), name))
            .Where(field => field != null)
            .ToArray();

        private static ScreenBase _screen;
        private static GauntletLayer _layer;
        private static GauntletMovieIdentifier _movie;
        private static ArenaPanelVM _viewModel;
        private static bool _failed;
        private static bool? _playerChoice;
        private static DateTime _nextRefreshUtc;

        /// <summary>The panel is on screen.</summary>
        public static bool IsShown => _layer != null && _viewModel != null && _viewModel.IsShown;

        /// <summary>The panel's view model while it is up (for the autotest), else null.</summary>
        internal static ArenaPanelVM ViewModel => _viewModel;

        /// <summary>The panel's layer takes the mouse and nothing else, so the menu keeps the keyboard (for the autotest).</summary>
        internal static bool TakesOnlyTheMouse => _layer != null && _layer.InputRestrictions.InputUsageMask == InputUsageMask.Mouse;

        /// <summary>For the autotest's log: the layer, its input, the rows and the screen's layers with their orders.</summary>
        internal static string State()
        {
            var layer = _layer;
            if (layer == null) return "no layer: " + (Unwanted(ScreenManager.TopScreen) ?? "wanted, not added yet");
            var text = new StringBuilder();
            text.Append("layer order ").Append(layer.InputRestrictions.Order)
                .Append(", input ").Append(layer.InputRestrictions.InputUsageMask)
                .Append(", active ").Append(layer.IsActive)
                .Append(", panel shown ").Append(_viewModel?.IsShown)
                .Append(", ").Append(_viewModel?.Rows?.Count ?? 0).Append(" row(s)");
            var screen = _screen;
            if (screen != null)
            {
                text.Append("; screen layers:");
                foreach (var each in screen.Layers)
                    text.Append(' ').Append(each.Name).Append('/').Append(each.InputRestrictions.Order).Append(each.IsActive ? string.Empty : "(inactive)");
            }

            return text.ToString();
        }

        /// <summary>Whether the player wants the list in the arena's menu: their last choice, else the setting.</summary>
        internal static bool Wanted => _playerChoice ?? Settings.On(K.TownsArenaInfoShow);

        /// <summary>The arena option: shows the list, or hides it.</summary>
        internal static void Toggle()
        {
            _playerChoice = !Wanted;
            _nextRefreshUtc = DateTime.MinValue;
        }

        /// <summary>The panel's Hide button.</summary>
        internal static void Hide() => _playerChoice = false;

        /// <summary>New campaign, load or the end of one: the setting decides again, and a broken panel may try again.</summary>
        public static void Reset()
        {
            Remove();
            _failed = false;
            _playerChoice = null;
        }

        /// <summary>Called every frame: shows the panel in the arena's menu, removes it everywhere else.</summary>
        public static void Tick()
        {
            if (_layer == null && _failed) return;
            try
            {
                var top = ScreenManager.TopScreen;
                var wanted = Unwanted(top) == null;
                if (_layer != null && (!wanted || top != _screen || _screen.IsFinalized || !_screen.HasLayer(_layer))) Remove();
                if (wanted && _layer == null)
                {
                    Show(top);
                    _nextRefreshUtc = DateTime.MinValue;
                }

                if (_viewModel == null) return;
                _viewModel.IsShown = !Covered(top as MapScreen);
                if (DateTime.UtcNow >= _nextRefreshUtc) Refresh();
            }
            catch (Exception ex)
            {
                // A broken panel must not cost the arena's menu: drop it and stop trying until the next campaign.
                _failed = true;
                Log.Error(ArenaInfoFeature.FeatureId, ex, "tournament list panel");
                Remove();
            }
        }

        /// <summary>Why the panel is not wanted now, or null when it is (also for the autotest's log).</summary>
        internal static string Unwanted(ScreenBase top)
        {
            if (top == null || top.IsFinalized) return "no screen";
            if (!(top is MapScreen map)) return "top screen is " + top.GetType().Name;
            if (!NetworkRole.HasLocalPlayer) return "no local player";
            if (Campaign.Current == null || MobileParty.MainParty == null) return "no campaign";
            if (!Settings.On(K.TownsArenaInfo)) return K.TownsArenaInfo + " is off";
            if (!Wanted) return "hidden";
            if (!(Game.Current?.GameStateManager?.ActiveState is MapState)) return "not on the map";
            if (!map.IsInMenu) return "no menu";
            if (Campaign.Current.CurrentMenuContext?.GameMenu?.StringId != ArenaMenuOption.ArenaMenuId) return "not the arena's menu";
            var here = Settlement.CurrentSettlement;
            return here != null && here.IsTown ? null : "not in a town";
        }

        /// <summary>The Esc menu, the encyclopedia or one of the game's own windows over the menu is open: the panel steps aside.</summary>
        private static bool Covered(MapScreen map)
        {
            if (map == null) return false;
            if (map.IsEscapeMenuOpened) return true;
            if (map.EncyclopediaScreenManager?.IsEncyclopediaOpen == true) return true;
            var context = MenuViewContextField?.GetValue(map);
            if (context == null) return false;
            foreach (var field in ViewsOverMenu)
            {
                if (field.GetValue(context) != null) return true;
            }

            return false;
        }

        private static void Show(ScreenBase screen)
        {
            var layer = new GauntletLayer(LayerName, LayerOrder);
            var viewModel = new ArenaPanelVM();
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
                Log.Debug("Arena info: removing the tournament list: " + ex.Message);
            }

            try
            {
                viewModel?.OnFinalize();
            }
            catch (Exception ex)
            {
                Log.Debug("Arena info: finalizing the tournament list: " + ex.Message);
            }
        }

        /// <summary>Reads the tournaments again and updates the panel (rows kept in place while the towns stay the same).</summary>
        internal static void Refresh()
        {
            _nextRefreshUtc = DateTime.UtcNow.AddSeconds(RefreshSeconds);
            var viewModel = _viewModel;
            if (viewModel == null) return;
            var here = Settlement.CurrentSettlement;
            viewModel.Update(ArenaList.Order(Collect(here)));
        }

        /// <summary>
        /// Track or Untrack on a town's row: tracks it with the game's own map tracker, or stops tracking it, exactly as
        /// the encyclopedia's and the map's own Track / Untrack do. Local only. The town the player is in can only be
        /// untracked.
        /// </summary>
        internal static void ToggleTrack(string townId)
        {
            try
            {
                var settlement = string.IsNullOrEmpty(townId) ? null : Settlement.Find(townId);
                var tracker = Campaign.Current?.VisualTrackerManager;
                if (settlement == null || tracker == null) return;
                var name = settlement.Name?.ToString() ?? settlement.StringId;
                if (tracker.CheckTracked(settlement))
                {
                    // The tracker counts its trackers and this takes one off, so a town a quest also tracks stays marked.
                    tracker.RemoveTrackedObject(settlement);
                    Message(ArenaList.UntrackedMessage(name, tracker.CheckTracked(settlement)), Colors.White);
                }
                else if (settlement != Settlement.CurrentSettlement)
                {
                    tracker.RegisterObject(settlement);
                    Message(ArenaList.TrackedMessage(name, ListingFor(settlement)), Colors.Green);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "tracking a town");
            }

            // Show the new state on the next frame, once this click has been handled.
            _nextRefreshUtc = DateTime.MinValue;
        }

        /// <summary>How many towns other than <paramref name="here"/> hold a tournament (the arena option's number).</summary>
        internal static int CountElsewhere(Settlement here)
        {
            var tournaments = Campaign.Current?.TournamentManager;
            if (tournaments == null) return 0;
            var count = 0;
            foreach (var town in Town.AllTowns)
            {
                var settlement = town?.Settlement;
                if (settlement != null && settlement != here && tournaments.GetTournamentGame(town) != null) count++;
            }

            return count;
        }

        private static List<ArenaListing> Collect(Settlement here)
        {
            var result = new List<ArenaListing>();
            var campaign = Campaign.Current;
            var tournaments = campaign?.TournamentManager;
            if (tournaments == null) return result;
            var party = MobileParty.MainParty;
            var navigation = Navigation(party);
            var speed = Speed(party);
            var tracker = campaign.VisualTrackerManager;
            var mine = Hero.MainHero?.MapFaction;
            var fullLength = Settings.On(K.TownsTournaments);
            foreach (var town in Town.AllTowns)
            {
                var settlement = town?.Settlement;
                if (settlement == null) continue;
                var tournament = tournaments.GetTournamentGame(town);
                if (tournament == null) continue;
                result.Add(Listing(settlement, tournament, here, party, navigation, speed, tracker, mine, fullLength));
            }

            return result;
        }

        /// <summary>The listing of one town for the message after tracking it; null when it holds no tournament now.</summary>
        private static ArenaListing ListingFor(Settlement settlement)
        {
            var campaign = Campaign.Current;
            var town = settlement?.Town;
            var tournament = town == null ? null : campaign?.TournamentManager?.GetTournamentGame(town);
            if (tournament == null) return null;
            var party = MobileParty.MainParty;
            return Listing(settlement, tournament, Settlement.CurrentSettlement, party, Navigation(party), Speed(party),
                campaign.VisualTrackerManager, Hero.MainHero?.MapFaction, Settings.On(K.TownsTournaments));
        }

        private static ArenaListing Listing(Settlement settlement, TournamentGame tournament, Settlement here, MobileParty party,
            MobileParty.NavigationType navigation, double speed, VisualTrackerManager tracker, IFaction mine, bool fullLength)
        {
            var isHere = here != null && settlement == here;
            var distance = isHere ? 0d : Distance(here, party, settlement, navigation);
            var faction = settlement.MapFaction;
            return new ArenaListing
            {
                TownId = settlement.StringId,
                TownName = settlement.Name?.ToString(),
                PrizeName = TournamentPrizeSet.Names(tournament, out var prizeCount),
                PrizeCount = prizeCount,
                IsHere = isHere,
                IsTracked = tracker != null && tracker.CheckTracked(settlement),
                Distance = distance,
                TravelHours = isHere ? 0 : ArenaList.TravelHours(distance, speed),
                DaysLeft = ArenaList.DaysLeft(tournament.CreationTime.ElapsedDaysUntilNow, tournament.RemoveTournamentAfterDays),
                // Our tournament model never ends one early while towns.tournaments is on (TournamentsFeature).
                RunsFullLength = fullLength,
                FactionName = faction?.Name?.ToString(),
                AtWar = mine != null && faction != null && mine != faction && FactionManager.IsAtWarAgainstFaction(mine, faction),
            };
        }

        /// <summary>
        /// The path distance the game's own menus use (DistanceHelper, from the settlement distance cache when the party
        /// is in a town), for the party's way of travel. NaN when unknown.
        /// </summary>
        private static double Distance(Settlement here, MobileParty party, Settlement target, MobileParty.NavigationType navigation)
        {
            try
            {
                if (here != null) return DistanceHelper.FindClosestDistanceFromSettlementToSettlement(here, target, navigation);
                if (party != null) return DistanceHelper.FindClosestDistanceFromMobilePartyToSettlement(party, target, navigation);
            }
            catch (Exception ex)
            {
                Log.Debug("Arena info: no distance to " + target?.StringId + " (" + ex.Message + ").");
            }

            return double.NaN;
        }

        private static MobileParty.NavigationType Navigation(MobileParty party)
        {
            var navigation = party?.NavigationCapability ?? MobileParty.NavigationType.Default;
            return navigation == MobileParty.NavigationType.None ? MobileParty.NavigationType.Default : navigation;
        }

        /// <summary>The party's map speed (map units an hour), as the game's "distance by time" texts use it; NaN when unknown.</summary>
        private static double Speed(MobileParty party)
        {
            try
            {
                return party != null && party.IsActive ? party.Speed : double.NaN;
            }
            catch (Exception ex)
            {
                Log.Debug("Arena info: no party speed (" + ex.Message + ").");
                return double.NaN;
            }
        }

        private static void Message(string text, Color color) => InformationManager.DisplayMessage(new InformationMessage(text, color));
    }

    /// <summary>Data source of SnsArenaPanel.xml: the title, the summary line, the towns and the Hide button.</summary>
    internal sealed class ArenaPanelVM : ViewModel
    {
        private string _titleText;
        private string _summaryText;
        private string _hideText;
        private bool _isShown = true;
        private BasicTooltipViewModel _hideHint;
        private MBBindingList<ArenaRowVM> _rows;

        public ArenaPanelVM()
        {
            TitleText = ArenaList.PanelTitle;
            HideText = ArenaList.HideButton;
            HideHint = new BasicTooltipViewModel(() => ArenaList.HideHint);
            SummaryText = string.Empty;
            Rows = new MBBindingList<ArenaRowVM>();
        }

        /// <summary>Shows <paramref name="listings"/> (already in order); rows stay in place while the towns don't change.</summary>
        internal void Update(List<ArenaListing> listings)
        {
            listings = listings ?? new List<ArenaListing>();
            SummaryText = ArenaList.Summary(ArenaList.CountElsewhere(listings), listings.Any(l => l.IsHere), listings.Count(l => l.IsTracked));
            var same = Rows.Count == listings.Count;
            for (var i = 0; same && i < listings.Count; i++) same = Rows[i].TownId == listings[i].TownId;
            if (same)
            {
                for (var i = 0; i < listings.Count; i++) Rows[i].Update(listings[i]);
                return;
            }

            Rows.Clear();
            foreach (var listing in listings) Rows.Add(new ArenaRowVM(listing));
        }

        public void ExecuteHide()
        {
            ArenaPanel.Hide();
            IsShown = false;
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

        [DataSourceProperty]
        public string HideText
        {
            get => _hideText;
            set
            {
                if (value == _hideText) return;
                _hideText = value;
                OnPropertyChangedWithValue(value, nameof(HideText));
            }
        }

        /// <summary>False while the Esc menu or a game window is over the menu (the panel would cover it).</summary>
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
        public BasicTooltipViewModel HideHint
        {
            get => _hideHint;
            set
            {
                if (value == _hideHint) return;
                _hideHint = value;
                OnPropertyChangedWithValue(value, nameof(HideHint));
            }
        }

        [DataSourceProperty]
        public MBBindingList<ArenaRowVM> Rows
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

    /// <summary>One town of the panel: its line, its prize, its tooltip and its Track / Untrack button.</summary>
    internal sealed class ArenaRowVM : ViewModel
    {
        private ArenaListing _listing;
        private string _nameText;
        private string _prizeText;
        private string _trackText;
        private bool _isTracked;
        private bool _canToggle;
        private BasicTooltipViewModel _hint;

        public ArenaRowVM(ArenaListing listing)
        {
            Hint = new BasicTooltipViewModel(() => ArenaList.Hint(_listing));
            Update(listing);
        }

        public string TownId => _listing?.TownId;

        internal void Update(ArenaListing listing)
        {
            _listing = listing;
            NameText = ArenaList.RowName(listing);
            PrizeText = ArenaList.PrizeLine(listing);
            IsTracked = listing != null && listing.IsTracked;
            TrackText = ArenaList.TrackLabel(IsTracked);
            // The town the player is in can only be untracked.
            CanToggle = listing != null && (!listing.IsHere || listing.IsTracked);
        }

        public void ExecuteToggleTrack() => ArenaPanel.ToggleTrack(TownId);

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
        public string PrizeText
        {
            get => _prizeText;
            set
            {
                if (value == _prizeText) return;
                _prizeText = value;
                OnPropertyChangedWithValue(value, nameof(PrizeText));
            }
        }

        [DataSourceProperty]
        public string TrackText
        {
            get => _trackText;
            set
            {
                if (value == _trackText) return;
                _trackText = value;
                OnPropertyChangedWithValue(value, nameof(TrackText));
            }
        }

        [DataSourceProperty]
        public bool IsTracked
        {
            get => _isTracked;
            set
            {
                if (value == _isTracked) return;
                _isTracked = value;
                OnPropertyChangedWithValue(value, nameof(IsTracked));
            }
        }

        [DataSourceProperty]
        public bool CanToggle
        {
            get => _canToggle;
            set
            {
                if (value == _canToggle) return;
                _canToggle = value;
                OnPropertyChangedWithValue(value, nameof(CanToggle));
            }
        }

        [DataSourceProperty]
        public BasicTooltipViewModel Hint
        {
            get => _hint;
            set
            {
                if (value == _hint) return;
                _hint = value;
                OnPropertyChangedWithValue(value, nameof(Hint));
            }
        }
    }
}
