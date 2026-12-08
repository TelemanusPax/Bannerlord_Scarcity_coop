using System.Collections.Generic;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>"Culture is a mixture" (spec section 9): registers the behaviour that owns and advances the mixture.</summary>
    public sealed class CultureMixtureFeature : Feature
    {
        public override string Id => CultureMixtureBehavior.FeatureId;

        public override string ToggleKey => K.CultureMixture;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddBehavior(new CultureMixtureBehavior());
        }

        public override void OnGameEnd(Game game)
        {
            CultureMixtureBehavior.Forget();
        }

        public override string Describe() => CultureMixtureBehavior.Instance?.Describe();
    }

    /// <summary>"The notables come over" (runs inside the daily mixture step) and their recruits with them.</summary>
    public sealed class CultureNotablesFeature : Feature
    {
        public override string Id => "culture.notables";

        public override string ToggleKey => K.CultureNotables;

        public override string Describe() =>
            "recruits change with their notable: " + (Settings.On(K.CultureNotablesRecruits) ? "on" : "off");
    }

    /// <summary>"The people change": settlements show (and populate with) their leading culture.</summary>
    public sealed class CulturePopulationFeature : Feature
    {
        public override string Id => "culture.population";

        public override string ToggleKey => K.CulturePopulation;
    }

    /// <summary>"The stones stay": scenes and backgrounds keep the builders' culture.</summary>
    public sealed class CultureStonesFeature : Feature
    {
        public override string Id => "culture.stones";

        public override string ToggleKey => K.CultureStones;
    }

    /// <summary>"Visible on the map": the nameplate shows the mixture.</summary>
    public sealed class CultureNameplateFeature : Feature
    {
        public override string Id => "culture.nameplate";

        public override string ToggleKey => K.CultureNameplate;
    }

    /// <summary>Console: <c>sns.culture</c> (overview and fingerprint) and <c>sns.culture &lt;settlement&gt;</c>.</summary>
    public static class CultureCommands
    {
        [CommandLineFunctionality.CommandLineArgumentFunction("culture", "sns")]
        public static string Culture(List<string> args)
        {
            var behavior = CultureMixtureBehavior.Instance;
            if (behavior == null) return "No campaign is running.";
            return behavior.Report(args == null ? null : string.Join(" ", args));
        }
    }
}
