using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>
    /// Food &amp; stockpiles: registers the decorated food model, the behaviour that owns the food state, the
    /// SnsNet requests and query, and the Governance window section. Each part checks its own toggle when it runs.
    /// </summary>
    public sealed class FoodFeature : Feature
    {
        public override string Id => FoodGame.FeatureId;

        public override void OnLoad(Harmony harmony)
        {
            GovernancePanels.Register(new FoodGovernanceSection());
        }

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsSettlementFoodModel());
            starter.AddBehavior(new FoodCampaignBehavior());
            FoodQueries.Register();
        }

        public override void OnGameEnd(Game game)
        {
            FoodCampaignBehavior.Forget();
            FoodView.Forget();
            FoodQueries.Forget();
            FoodGame.Forget();
            WorldFood.Forget();
        }

        public override string Describe() => FoodCampaignBehavior.Instance?.Describe();
    }

    /// <summary>Villages grow most of their town's or castle's food (runs in the food model).</summary>
    public sealed class FoodVillagesFeature : Feature
    {
        public override string Id => "food.villages";

        public override string ToggleKey => K.FoodVillages;
    }

    /// <summary>Looted villages' fields recover slowly (food model; loot days kept by the behaviour).</summary>
    public sealed class FoodRaidRecoveryFeature : Feature
    {
        public override string Id => "food.raid_recovery";

        public override string ToggleKey => K.FoodRaidRecovery;
    }

    /// <summary>Survivors of looted villages flee to a town, eat its food and settle (behaviour and food model).</summary>
    public sealed class FoodRefugeesFeature : Feature
    {
        public override string Id => "food.refugees";

        public override string ToggleKey => K.FoodRefugees;
    }

    /// <summary>Townsfolk hoard food when approval is low (behaviour plans it, food model applies it).</summary>
    public sealed class FoodHoardingFeature : Feature
    {
        public override string Id => "food.hoarding";

        public override string ToggleKey => K.FoodHoarding;
    }

    /// <summary>The requisition decree (request "food.requisition").</summary>
    public sealed class FoodRequisitionFeature : Feature
    {
        public override string Id => "food.requisition";

        public override string ToggleKey => K.FoodRequisition;
    }

    /// <summary>Livestock reserve: filled by villages, eats fodder, meat spoils (behaviour and food model).</summary>
    public sealed class FoodLivestockFeature : Feature
    {
        public override string Id => "food.livestock";

        public override string ToggleKey => K.FoodLivestock;
    }

    /// <summary>Slaughtering livestock for meat (request "food.slaughter").</summary>
    public sealed class FoodSlaughterFeature : Feature
    {
        public override string Id => "food.slaughter";

        public override string ToggleKey => K.FoodSlaughter;
    }

    /// <summary>AI owners requisition and slaughter when besieged or short of food (behaviour, authority).</summary>
    public sealed class FoodAiFeature : Feature
    {
        public override string Id => "food.ai_decisions";

        public override string ToggleKey => K.FoodAiDecisions;
    }

    /// <summary>The "Food &amp; stockpiles" section of the Governance window.</summary>
    public sealed class FoodPanelFeature : Feature
    {
        public override string Id => "food.panel";

        public override string ToggleKey => K.FoodPanel;
    }

    /// <summary>Console: <c>sns.food</c> (every town and castle) and <c>sns.food &lt;part of a name or id&gt;</c>.</summary>
    public static class FoodCommands
    {
        [CommandLineFunctionality.CommandLineArgumentFunction("food", "sns")]
        public static string Food(List<string> args)
        {
            var behavior = FoodCampaignBehavior.Instance;
            if (behavior == null) return "No campaign is running.";
            return behavior.Report(args == null || args.Count == 0 ? null : string.Join(" ", args));
        }
    }
}
