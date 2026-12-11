using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Towns;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// "EZ Arena Info" (towns.arena_info): while the player is in a town's arena menu, a panel beside the menu lists every
    /// town holding a tournament, nearest first, with the travel time at the party's speed, the prize and "you are here"
    /// for the town the player is in, and a Track / Untrack button on every town (any number can be tracked). The panel
    /// takes no keyboard and only the clicks on itself, so the menu stays usable (DECISIONS TW11-TW13). The arena menu's
    /// "Tournaments elsewhere (N)" option shows or hides it.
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

        public override void OnApplicationTick(float dt) => ArenaPanel.Tick();

        public override void OnGameEnd(Game game) => ArenaPanel.Reset();

        public override string Describe()
            => !Settings.On(K.TownsArenaInfo) ? "tournament list at the arena off"
                : "tournament list beside the arena's menu" + (Settings.On(K.TownsArenaInfoShow) ? ", shown until hidden" : ", hidden until asked for");
    }

    /// <summary>Adds the arena option at session launch. Registered on every machine; it acts only where there is a player. Saves nothing.</summary>
    internal sealed class ArenaInfoBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            // After session launch: the arena's menu gets its options from the game's own behaviours during session
            // launch (town_arena_back among them), so only then can ours go just above "Back to town center".
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            ArenaPanel.Reset();
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                ArenaMenuOption.Add(starter);
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "arena menu option");
            }
        }
    }

    /// <summary>"Tournaments elsewhere (N)" in the arena's menu, just above "Back to town center": shows or hides the panel.</summary>
    internal static class ArenaMenuOption
    {
        internal const string ArenaMenuId = "town_arena";
        private const string BackOptionId = "town_arena_back";
        private const string OptionId = "sns_arena_info";
        private const string CountVariable = "SNS_ARENA_ELSEWHERE";

        internal static void Add(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption(ArenaMenuId, OptionId, "{=!}Tournaments elsewhere ({" + CountVariable + "})",
                Condition, Consequence, false, IndexOf(starter, ArenaMenuId, BackOptionId));
        }

        private static bool Condition(MenuCallbackArgs args)
        {
            try
            {
                if (!NetworkRole.HasLocalPlayer || !Settings.On(K.TownsArenaInfo)) return false;
                var here = Settlement.CurrentSettlement;
                if (here == null || !here.IsTown) return false;
                var elsewhere = ArenaPanel.CountElsewhere(here);
                MBTextManager.SetTextVariable(CountVariable, elsewhere);
                args.optionLeaveType = GameMenuOption.LeaveType.Leaderboard;
                args.Tooltip = new TextObject("{=!}" + ArenaList.OptionTooltip(elsewhere));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "arena option");
                return false;
            }
        }

        private static void Consequence(MenuCallbackArgs args)
        {
            try
            {
                ArenaPanel.Toggle();
            }
            catch (Exception ex)
            {
                Log.Error(ArenaInfoFeature.FeatureId, ex, "showing or hiding the tournament list");
            }
        }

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
    }
}
