using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// Auto-resolved siege assaults: one defender is worth siege.autoresolve.defender_ratio attackers of the same kind
    /// (<see cref="SiegeSimulationModel"/>). Registered for every campaign; the toggle is read at every simulated hit.
    /// </summary>
    public sealed class SiegeAutoResolveFeature : Feature
    {
        internal const string FeatureId = "siege.autoresolve";

        public override string Id => FeatureId;

        public override string ToggleKey => K.SiegeAutoResolve;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SiegeSimulationModel());
        }

        public override void OnGameEnd(Game game) => SiegeSimulationModel.Forget();

        public override string Describe()
        {
            return "siege auto-resolve " + (Enabled ? "on" : "off") + ": 1 defender = " +
                   SiegeBalance.Multiplier(Settings.Double(K.SiegeAutoResolveRatio)).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) +
                   " attackers";
        }
    }
}
