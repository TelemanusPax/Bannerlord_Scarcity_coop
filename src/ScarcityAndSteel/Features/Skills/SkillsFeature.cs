using System.Globalization;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Spec 7: skills for the player, companions and family. XP x4 (SnsGenericXpModel), one XP pool spendable on any
    /// skill (SnsCharacterDevelopmentModel stops their automatic level-ups, SkillPoolService/SkillPoolBehavior spend
    /// it), no learning-rate decay and a level cap of 2,332 (SnsCharacterDevelopmentModel). Perks and skill effects
    /// are vanilla. Models and behaviour are registered unconditionally; every part checks its own toggle at run time.
    /// </summary>
    public sealed class SkillsFeature : Feature
    {
        public override string Id => "skills";

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsCharacterDevelopmentModel());
            starter.AddModel(new SnsGenericXpModel());
            starter.AddBehavior(new SkillPoolBehavior());
            if (!SkillPoolService.Available) Log.Warn("Skills: the skill pool cannot spend XP in this game version (see above).");
        }

        public override string Describe()
        {
            return "pool " + (Settings.On(K.SkillsPool) ? "on" : "off") +
                   ", XP x" + (Settings.On(K.SkillsXpBoost) ? Settings.Double(K.SkillsXpMult).ToString("0.##", CultureInfo.InvariantCulture) : "1") +
                   ", learning decay " + (Settings.On(K.SkillsNoLearningDecay) ? "off" : "vanilla") +
                   ", max level " + SnsCharacterDevelopmentModel.CurrentMaxLevel().ToString(CultureInfo.InvariantCulture) +
                   (Hero.MainHero != null ? ", your pool " + SkillPoolService.PoolOf(Hero.MainHero).ToString("N0", CultureInfo.InvariantCulture) + " XP" : string.Empty);
        }
    }
}
