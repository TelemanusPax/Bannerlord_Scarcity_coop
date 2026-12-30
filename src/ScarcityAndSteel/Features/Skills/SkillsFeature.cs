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
    /// it), a flat learning rate without attributes, focus or learning limit and a level cap of 350
    /// (SnsCharacterDevelopmentModel), pool XP for victories, tournaments and quests (SkillAwardBehavior), and the
    /// skill tree window where levels are bought and perks picked (SkillTreeVM, SkillTreeScreen; it replaces the
    /// game's character screen on the map, SkillTreePatches). Perk effects and skill effects are vanilla. Models and
    /// behaviours are registered unconditionally; every part checks its own toggle at run time.
    /// </summary>
    public sealed class SkillsFeature : Feature
    {
        public override string Id => "skills";

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            starter.AddModel(new SnsCharacterDevelopmentModel());
            starter.AddModel(new SnsGenericXpModel());
            starter.AddBehavior(new SkillPoolBehavior());
            starter.AddBehavior(new SkillAwardBehavior());
            starter.AddBehavior(new AutoPerkBehavior());
            if (!SkillPoolService.Available) Log.Warn("Skills: the skill pool cannot spend XP in this game version (see above).");
        }

        public override void OnApplicationTick(float dt) => SkillTreeScreen.Tick();

        public override void OnGameEnd(Game game) => SkillPerks.Forget();

        public override string Describe()
        {
            return "pool " + (Settings.On(K.SkillsPool) ? "on" : "off") +
                   ", XP x" + (Settings.On(K.SkillsXpBoost) ? Settings.Double(K.SkillsXpMult).ToString("0.##", CultureInfo.InvariantCulture) : "1") +
                   (Settings.On(K.SkillsCompanionXp)
                       ? " (companions and family x" + Settings.Double(K.SkillsCompanionXpMult).ToString("0.##", CultureInfo.InvariantCulture) + " more)"
                       : string.Empty) +
                   (Settings.On(K.SkillsAutoPerks)
                       ? ", companions and family take perks by themselves for " + Settings.Int(K.SkillsAutoPerksXpPercent).ToString(CultureInfo.InvariantCulture) + "% of the XP"
                       : string.Empty) +
                   ", clan earns " + Settings.Int(K.SkillsClanXpPercent).ToString(CultureInfo.InvariantCulture) + "%" +
                   ", AI lords " + (Settings.On(K.SkillsLords) ? Settings.Int(K.SkillsLordsXpPercent).ToString(CultureInfo.InvariantCulture) + "% of your multiplier" : "as in vanilla") +
                   ", learning " + (Settings.On(K.SkillsFlatLearning)
                       ? "flat " + Settings.Double(K.SkillsLearningRate).ToString("0.##", CultureInfo.InvariantCulture)
                       : "vanilla, decay " + (Settings.On(K.SkillsNoLearningDecay) ? "off" : "on")) +
                   ", max level " + SnsCharacterDevelopmentModel.CurrentMaxLevel().ToString(CultureInfo.InvariantCulture) +
                   ", awards " + (Settings.On(K.SkillsAwards)
                       ? Settings.Double(K.SkillsAwardXpPerStrength).ToString("0.##", CultureInfo.InvariantCulture) + " XP per enemy strength"
                       : "off") +
                   ", skill tree " + (Settings.On(K.SkillsTreeReplaceCharacterScreen) ? "replaces the character screen" : "on its hotkey") +
                   (Hero.MainHero != null ? ", your pool " + SkillPoolService.PoolOf(Hero.MainHero).ToString("N0", CultureInfo.InvariantCulture) + " XP" : string.Empty);
        }
    }
}
