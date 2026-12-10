using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Co-op "march together" (docs/features/coop.md, CO12-CO18). A player who starts Coop's conversation with the other
    /// player's party picks "Let's march together"; afterwards their own game orders their own party to follow the
    /// other party whenever it has nothing else to do, moves it to the leader's nearby field battles once (the join
    /// menu decides), and stops on war, armies, sieges or "I will go my own way now." Runs only on co-op clients with
    /// a player; no Harmony patch, nothing saved, nothing sent to the server except the player's own orders (through
    /// Coop, as for every click) and a plain direct chat line telling the leader.
    /// </summary>
    public sealed class CoopMarchFeature : Feature
    {
        internal const string FeatureId = "coop.march";

        public override string Id => FeatureId;
        public override string ToggleKey => K.CoopMarch;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            CoopMarch.EndSession();
            starter.AddBehavior(new CoopMarchBehavior());
        }

        public override void OnApplicationTick(float dt)
        {
            if (CoopMarch.Active)
            {
                CoopMarch.Tick(dt);
                return;
            }

            CoopMarch.TickIdle(dt);

            // Once per campaign on a co-op client: say in the log if Coop's conversation token is missing.
            if (NetworkRole.IsCoopClient && Campaign.Current?.GameStarted == true && Settings.On(K.CoopMarch)
                && Game.Current?.GameStateManager?.ActiveState is MapState)
                CoopDialogState.CheckTokensOnce();
        }

        public override void OnGameEnd(Game game) => CoopMarch.EndSession();

        public override string Describe()
            => NetworkRole.IsCoopClient
                ? CoopMarch.Status + (CoopDialogState.Found ? "" : "; Coop's conversation state not found")
                : "co-op clients only (this game is " + NetworkRole.Name + ")";
    }

    /// <summary>Adds the march lines to Coop's player conversation on machines with a player. Saves nothing.</summary>
    internal sealed class CoopMarchBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
            => CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnSessionLaunched(CampaignGameStarter starter)
        {
            if (!NetworkRole.HasLocalPlayer || !NetworkRole.CoopEnabled) return;
            try
            {
                CoopMarch.AddDialogLines(starter);
            }
            catch (Exception ex)
            {
                Log.Error(CoopMarchFeature.FeatureId, ex, "dialogue lines");
            }
        }
    }
}
