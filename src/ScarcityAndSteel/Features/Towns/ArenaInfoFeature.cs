using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// "EZ Arena Info" (towns.arena_info): choosing "Go to the arena" in a town lists every town holding a tournament,
    /// nearest first, with the travel time at the party's speed, the prize and "you are here" for the town the player is
    /// in. Picking a town tracks it on the campaign map with the game's own tracker; picking a tracked town stops it. The
    /// arena menu's "Tournaments elsewhere (N)" option opens the list again.
    ///
    /// UI only, on machines with a player; nothing is changed but the local map tracker. The list reads the game's
    /// tournament list, which Coop v0.1.8 keeps in step with the host's on each player's game (TournamentStateSyncHandler:
    /// the host's full list, prizes included, when a player's campaign is ready and whenever a tournament is added or
    /// removed or its prize changes).
    /// </summary>
    public sealed class ArenaInfoFeature : Feature
    {
        internal const string FeatureId = "towns.arena_info";

        public override string Id => FeatureId;

        public override string ToggleKey => K.TownsArenaInfo;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddBehavior(new ArenaInfoBehavior());

        public override void OnGameEnd(Game game) => ArenaInfoPopup.Reset();

        public override string Describe()
            => !Settings.On(K.TownsArenaInfo) ? "tournament list at the arena off"
                : "tournament list at the arena" + (Settings.On(K.TownsArenaInfoPopup) ? ", shown on going to the arena" : ", arena option only");
    }

    /// <summary>
    /// Listens for "Go to the arena" and for the player leaving the arena's menu, and adds the arena option. Registered on
    /// every machine; it acts only where there is a player. Saves nothing.
    /// </summary>
    internal sealed class ArenaInfoBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            // After session launch: the arena's menu gets its options from the game's own behaviours during session
            // launch (town_arena_back among them), so only then can ours go just above "Back to town center".
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.GameMenuOptionSelectedEvent.AddNonSerializedListener(this, OnMenuOptionSelected);
            CampaignEvents.GameMenuOpened.AddNonSerializedListener(this, OnMenuOpened);
            CampaignEvents.OnSettlementLeftEvent.AddNonSerializedListener(this, OnSettlementLeft);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            ArenaInfoPopup.Reset();
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                ArenaInfoPopup.AddMenuOption(starter);
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "arena menu option");
            }
        }

        /// <summary>
        /// The game raises this after an option's consequence has run (GameMenu.RunMenuOptionConsequence), so after "Go to
        /// the arena" the arena's menu is already open. Only the player's own choice raises it: coming back to the arena's
        /// menu from a fight, the tournament screens, a conversation or a loaded save does not.
        /// </summary>
        private static void OnMenuOptionSelected(GameMenu menu, GameMenuOption option)
        {
            try
            {
                if (menu?.StringId == ArenaInfoPopup.TownMenuId && option?.IdString == ArenaInfoPopup.GoToArenaOptionId)
                    ArenaInfoPopup.OnWentToArena();
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "going to the arena");
            }
        }

        /// <summary>Any other menu opening (the town centre, the tournament screens, leaving) ends the arena visit.</summary>
        private static void OnMenuOpened(MenuCallbackArgs args)
        {
            try
            {
                if (args?.MenuContext?.GameMenu?.StringId != ArenaInfoPopup.ArenaMenuId) ArenaInfoPopup.LeftArena();
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "menu opened");
            }
        }

        private static void OnSettlementLeft(MobileParty party, Settlement settlement)
        {
            if (party != null && party == MobileParty.MainParty) ArenaInfoPopup.LeftArena();
        }
    }

    /// <summary>The tournament list: gathering it, the game's selection popup, tracking and the arena option.</summary>
    internal static class ArenaInfoPopup
    {
        internal const string TownMenuId = "town";
        internal const string ArenaMenuId = "town_arena";
        internal const string GoToArenaOptionId = "town_arena";
        private const string BackOptionId = "town_arena_back";
        private const string OptionId = "sns_arena_info";
        private const string CountVariable = "SNS_ARENA_ELSEWHERE";

        private static readonly ArenaVisitGate Gate = new ArenaVisitGate();

        private struct Entry
        {
            public Settlement Settlement;
            public ArenaListing Listing;
        }

        internal static void Reset() => Gate.Leave();

        internal static void LeftArena() => Gate.Leave();

        /// <summary>"Tournaments elsewhere (N)", just above the arena's "Back to town center".</summary>
        internal static void AddMenuOption(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption(ArenaMenuId, OptionId, "{=!}Tournaments elsewhere ({" + CountVariable + "})",
                OptionCondition, OptionConsequence, false, IndexOf(starter, ArenaMenuId, BackOptionId));
        }

        /// <summary>The player chose "Go to the arena": the list pops up once per visit (setting popup_on_enter).</summary>
        internal static void OnWentToArena()
        {
            if (!NetworkRole.HasLocalPlayer || !Settings.On(K.TownsArenaInfo) || !Settings.On(K.TownsArenaInfoPopup)) return;
            var here = Settlement.CurrentSettlement;
            if (here == null || !here.IsTown) return;
            // The arena's menu must be what the player now sees (not a scene that opened instead).
            if (CurrentMenuId() != ArenaMenuId || !(Game.Current?.GameStateManager?.ActiveState is MapState)) return;
            if (!Gate.TryEnter(here.StringId)) return;
            Show(here, false);
        }

        private static bool OptionCondition(MenuCallbackArgs args)
        {
            try
            {
                if (!NetworkRole.HasLocalPlayer || !Settings.On(K.TownsArenaInfo)) return false;
                var here = Settlement.CurrentSettlement;
                if (here == null || !here.IsTown) return false;
                var elsewhere = CountElsewhere(here);
                MBTextManager.SetTextVariable(CountVariable, elsewhere);
                args.optionLeaveType = GameMenuOption.LeaveType.Leaderboard;
                args.Tooltip = new TextObject("{=!}" + ArenaList.OptionTooltip(elsewhere));
                if (elsewhere == 0) args.IsEnabled = false;
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "arena option");
                return false;
            }
        }

        private static void OptionConsequence(MenuCallbackArgs args)
        {
            try
            {
                var here = Settlement.CurrentSettlement;
                if (here != null) Show(here, true);
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "tournament list");
            }
        }

        private static void Show(Settlement here, bool fromOption)
        {
            var entries = Collect(here);
            var listings = ArenaList.Order(entries.Select(e => e.Listing));
            var elsewhere = ArenaList.CountElsewhere(listings);
            if (elsewhere == 0)
            {
                if (fromOption) Message(ArenaList.NoneElsewhere, Colors.White);
                return;
            }

            var settlements = new Dictionary<string, Settlement>(StringComparer.Ordinal);
            foreach (var entry in entries) settlements[entry.Listing.TownId] = entry.Settlement;
            var elements = new List<InquiryElement>(listings.Count);
            foreach (var listing in listings)
            {
                if (!settlements.TryGetValue(listing.TownId, out var settlement)) continue;
                // No picture (null keeps the whole width for the two lines). The player's own town can only be untracked.
                elements.Add(new InquiryElement(settlement, ArenaList.Title(listing), null, !listing.IsHere || listing.IsTracked,
                    ArenaList.Hint(listing)));
            }

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(ArenaList.PopupTitle,
                ArenaList.Description(elsewhere, listings.Any(l => l.IsHere)), elements, true, 1, 1, ArenaList.TrackButton,
                ArenaList.CloseButton, OnChosen, _ => { }));
        }

        /// <summary>Tracks the picked town on the map with the game's own tracker, or stops tracking it (local only).</summary>
        private static void OnChosen(List<InquiryElement> chosen)
        {
            try
            {
                var settlement = chosen != null && chosen.Count > 0 ? chosen[0]?.Identifier as Settlement : null;
                var tracker = Campaign.Current?.VisualTrackerManager;
                if (settlement == null || tracker == null) return;
                var name = settlement.Name?.ToString() ?? settlement.StringId;
                if (tracker.CheckTracked(settlement))
                {
                    // As the encyclopedia's and the map's own Untrack do: the tracker counts its trackers and this takes
                    // one off, so a town a quest also tracks stays marked.
                    tracker.RemoveTrackedObject(settlement);
                    Message(ArenaList.UntrackedMessage(name, tracker.CheckTracked(settlement)), Colors.White);
                    return;
                }

                tracker.RegisterObject(settlement);
                Message(ArenaList.TrackedMessage(name, ListingFor(settlement)), Colors.Green);
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "tracking a town");
            }
        }

        private static List<Entry> Collect(Settlement here)
        {
            var result = new List<Entry>();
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
                result.Add(new Entry
                {
                    Settlement = settlement,
                    Listing = Listing(settlement, tournament, here, party, navigation, speed, tracker, mine, fullLength),
                });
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
                PrizeName = tournament.Prize?.Name?.ToString(),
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

        private static int CountElsewhere(Settlement here)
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

        private static string CurrentMenuId() => Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId;

        private static int IndexOf(CampaignGameStarter starter, string menuId, string optionId)
        {
            try
            {
                var options = starter.GetPresumedGameMenu(menuId)?.MenuOptions;
                if (options == null) return -1;
                var i = 0;
                foreach (var option in options)
                {
                    if (option?.IdString == optionId) return i;
                    i++;
                }
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "menu index");
            }

            return -1;
        }

        private static void Message(string text, Color color) => InformationManager.DisplayMessage(new InformationMessage(text, color));
    }
}
