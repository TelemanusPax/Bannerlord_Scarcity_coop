using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// Siege defence in battle: in a siege assault the besieged side fights with siege.defender.health_mult x health and
    /// deals siege.defender.damage_mult x damage to the attackers (<see cref="SiegeDefenceMissionLogic"/>,
    /// <see cref="SiegeDefenceDamageModel"/>). Campaign and custom battle, every machine. Toggles and numbers are read
    /// when an agent is built or a hit lands, so the model and the mission logic are always registered.
    /// </summary>
    public sealed class SiegeDefenceFeature : Feature
    {
        internal const string FeatureId = "siege.defence";

        private static bool _registered;

        public override string Id => FeatureId;

        public override string ToggleKey => K.SiegeDefence;

        /// <summary>After the cavalry decorator: the defenders' multiplier applies to the finished damage.</summary>
        public override int Order => 10;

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
                Log.Warn("siege: no damage model registered before ours in " + typeName + "; defenders deal normal damage in this game.");
                return;
            }

            starter.AddModel<AgentApplyDamageModel>(new SiegeDefenceDamageModel());
            _registered = true;
        }

        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            mission.AddMissionBehavior(new SiegeDefenceMissionLogic());
        }

        public override string Describe()
        {
            return "defenders " + (Enabled ? "on" : "off") + ": health " +
                   SiegeDefenceMissionLogic.Times(SiegeBalance.Multiplier(Settings.Double(K.SiegeDefenderHealthMult))) + ", damage " +
                   SiegeDefenceMissionLogic.Times(SiegeBalance.Multiplier(Settings.Double(K.SiegeDefenderDamageMult))) +
                   "; damage model " + (_registered ? "on" : "not registered");
        }
    }
}
