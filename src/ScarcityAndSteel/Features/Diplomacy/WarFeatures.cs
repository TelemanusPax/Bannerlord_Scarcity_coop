using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// War and diplomacy (docs/features/diplomacy.md): war exhaustion, war goals (claims), "Reunify the Empire", AI
    /// war and peace decisions, the Wars and War goals sections and the war messages. Registers the ledger behaviour,
    /// the diplomacy and alliance model decorators, the "war.state" query and the sections on every machine; each
    /// part reads its own toggle at run time (the features below carry them for sns.status).
    /// </summary>
    public sealed class WarFeature : Feature
    {
        public override string Id => WarState.FeatureId;

        public override void OnLoad(Harmony harmony)
        {
            GovernancePanels.Register(new WarsSection());
            GovernancePanels.Register(new WarGoalsSection());
            SnsNet.StateReceived -= WarBehavior.OnStateReceived;
            SnsNet.StateReceived += WarBehavior.OnStateReceived;
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddBehavior(new WarBehavior());
            starter.AddModel(new SnsDiplomacyModel());
            starter.AddModel(new SnsAllianceModel());
            SnsNet.OnQuery(WarState.QueryTopic, WarBehavior.AnswerState);
        }

        public override void OnGameEnd(Game game)
        {
            WarBehavior.Forget();
        }

        public override void OnApplicationTick(float dt) => WarBehavior.Instance?.PlayerTick();

        public override string Describe() => WarBehavior.Instance?.Describe() ?? "no campaign running";
    }

    /// <summary>War exhaustion (0 to 100 per kingdom per war), from the game's own war statistics.</summary>
    public sealed class WarExhaustionFeature : Feature
    {
        public override string Id => "war.exhaustion";

        public override string ToggleKey => K.WarExhaustion;
    }

    /// <summary>War goals: claims chosen when a war starts; peace terms follow the claims taken.</summary>
    public sealed class WarClaimsFeature : Feature
    {
        public override string Id => "war.claims";

        public override string ToggleKey => K.WarClaims;
    }

    /// <summary>"Reunify the Empire": the three empire kingdoms claim every imperial town and stay hostile.</summary>
    public sealed class WarReunifyFeature : Feature
    {
        public override string Id => "war.reunify";

        public override string ToggleKey => K.WarReunify;
    }

    /// <summary>AI war and peace decisions weigh exhaustion and war goals.</summary>
    public sealed class WarAiFeature : Feature
    {
        public override string Id => "war.ai";

        public override string ToggleKey => K.WarAi;
    }

    /// <summary>Messages when wars start and end.</summary>
    public sealed class WarMessagesFeature : Feature
    {
        public override string Id => "war.messages";

        public override string ToggleKey => K.WarMessages;
    }

    /// <summary>Console: <c>sns.wars</c> lists every tracked war with exhaustion and claims, and the reunify goal.</summary>
    public static class WarCommands
    {
        [CommandLineFunctionality.CommandLineArgumentFunction("wars", "sns")]
        public static string Wars(List<string> args)
        {
            var behavior = WarBehavior.Instance;
            if (behavior == null) return "No campaign is running.";
            return behavior.Report();
        }
    }
}
