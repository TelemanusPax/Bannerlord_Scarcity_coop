using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Horse charges for every horse on both sides: registers the damage-model decorator (horse vulnerability,
    /// knockdown/push-back, weight and speed) for campaign and custom battle. Charge impact is a Harmony postfix
    /// (<see cref="ChargeImpactPatch"/>). Toggles are read at hit time, so the decorator is always registered.
    /// </summary>
    public sealed class CavalryCombatFeature : Feature
    {
        private static bool _registered;

        public override string Id => CavalryIds.Combat;

        public override void OnGameStart(Game game, IGameStarter starter)
        {
            _registered = false;
            if (game == null || starter == null) return;

            // Multiplayer game types are not a target of this mod; campaign (incl. Coop) and custom battle are.
            var typeName = game.GameType?.GetType().Name ?? string.Empty;
            if (typeName.IndexOf("Multiplayer", System.StringComparison.OrdinalIgnoreCase) >= 0) return;

            var hasBase = false;
            foreach (var model in starter.Models)
            {
                if (model is AgentApplyDamageModel)
                {
                    hasBase = true;
                    break;
                }
            }

            if (!hasBase)
            {
                Log.Warn("cavalry: no damage model registered before ours in " + typeName + "; horse charge changes are off for this game.");
                return;
            }

            starter.AddModel<AgentApplyDamageModel>(new CavalryDamageModel());
            _registered = true;
        }

        public override string Describe()
        {
            return "damage model " + (_registered ? "on" : "not registered") +
                   "; impact " + OnOff(K.CavImpact) + ", knockdown " + OnOff(K.CavKnockdown) + ", weight " + OnOff(K.CavWeight) +
                   ", horse damage " + OnOff(K.CavHorseDamage) + ", fear " + OnOff(K.CavFear);
        }

        private static string OnOff(string key) => Settings.On(key) ? "on" : "off";
    }
}
