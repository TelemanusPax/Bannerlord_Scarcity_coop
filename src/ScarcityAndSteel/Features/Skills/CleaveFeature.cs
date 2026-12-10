using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The player's cleave: registers <see cref="CleaveDamageModel"/> on top of the damage models before it (campaign,
    /// including Coop, and custom battle). The toggle and numbers are read at hit time, so the model is always
    /// registered.
    /// </summary>
    public sealed class CleaveFeature : Feature
    {
        private static bool _registered;

        public override string Id => CleaveDamageModel.FeatureId;

        public override string ToggleKey => K.SkillsCleave;

        /// <summary>After the cavalry (0) and siege defence (10) decorators; it changes none of their numbers.</summary>
        public override int Order => 20;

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
                Log.Warn("cleave: no damage model registered before ours in " + typeName + "; the player's swings stop at the first man.");
                return;
            }

            starter.AddModel<AgentApplyDamageModel>(new CleaveDamageModel());
            _registered = true;
        }

        public override string Describe()
        {
            return "cleave " + (Enabled ? "on" : "off") + " (Polearm above " + Settings.Int(K.SkillsCleavePolearmSkill) + ", Two Handed above " +
                   Settings.Int(K.SkillsCleaveTwoHandedSkill) + ", up to " + Settings.Int(K.SkillsCleaveMaxMen) + " men); damage model " +
                   (_registered ? "on" : "not registered") + "; " + CleaveDamageModel.Stats();
        }
    }
}
