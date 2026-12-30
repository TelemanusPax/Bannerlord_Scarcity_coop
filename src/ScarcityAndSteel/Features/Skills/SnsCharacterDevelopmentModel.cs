using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Decorates the character development model (runs on every machine, deterministic):
    ///  * XP curve continues past level 1024 up to the level cap, if that is higher (vanilla stops at 1023/1024).
    ///  * Skill level-ups from XP stop at the configured maximum; pooled heroes never level up by themselves
    ///    (their XP banks in the pool and is spent by <see cref="SkillPoolService"/>).
    ///  * Learning rate of player-like heroes: a flat rate from the settings that ignores attributes, focus and the
    ///    learning limit (skills.flat_learning.enabled, skills.learning_rate), so attribute and focus points no longer
    ///    matter; with the flat rate off, vanilla's rate without the over-limit penalty ("no decay").
    ///  * Learning limit of player-like heroes with the flat rate: none (the level cap), as the screens show it.
    ///  * AI lords learn by the same flat rate and limit since 1.13.0 (skills.lords.enabled).
    /// The hero comes from <see cref="SkillContext.LearningHero"/> (the model methods don't receive it); without one the
    /// previous model answers. Everything else is delegated to the previous model unchanged.
    /// </summary>
    internal sealed class SnsCharacterDevelopmentModel : CharacterDevelopmentModel
    {
        /// <summary>Vanilla's GetSkillLevelChange never goes past this level.</summary>
        public const int VanillaMaxLevel = 1023;

        private static readonly TextObject FlatRateText = new TextObject("{=!}Scarcity & Steel: flat learning rate (attributes and focus play no part)");

        private static readonly TextObject NoLimitText = new TextObject("{=!}Scarcity & Steel: no learning limit");

        public override int MaxAttribute => BaseModel.MaxAttribute;

        public override int MaxFocusPerSkill => BaseModel.MaxFocusPerSkill;

        public override int MaxSkillRequiredForEpicPerkBonus => BaseModel.MaxSkillRequiredForEpicPerkBonus;

        public override int MinSkillRequiredForEpicPerkBonus => BaseModel.MinSkillRequiredForEpicPerkBonus;

        public override int FocusPointsPerLevel => BaseModel.FocusPointsPerLevel;

        public override int FocusPointsAtStart => BaseModel.FocusPointsAtStart;

        public override int AttributePointsAtStart => BaseModel.AttributePointsAtStart;

        public override int LevelsPerAttributePoint => BaseModel.LevelsPerAttributePoint;

        /// <summary>Highest skill level allowed right now (vanilla's 1023 when the cap feature is off).</summary>
        public static int CurrentMaxLevel()
        {
            return Settings.On(K.SkillsMaxLevelOn) ? SkillXpCurve.EffectiveMaxLevel(Settings.Int(K.SkillsLevelCap)) : VanillaMaxLevel;
        }

        public override int SkillsRequiredForLevel(int level) => BaseModel.SkillsRequiredForLevel(level);

        // Not the skill cap: the game uses this as the ceiling of a hero's TOTAL XP (character level). Left alone.
        public override int GetMaxSkillPoint() => BaseModel.GetMaxSkillPoint();

        public override int GetXpRequiredForSkillLevel(int skillLevel)
        {
            if (skillLevel <= SkillXpCurve.VanillaTableLevels || !Settings.On(K.SkillsMaxLevelOn))
                return BaseModel.GetXpRequiredForSkillLevel(skillLevel);
            try
            {
                return SkillXpCurve.Continue(skillLevel, BaseModel.GetXpRequiredForSkillLevel(SkillXpCurve.VanillaTableLevels));
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "GetXpRequiredForSkillLevel");
                return BaseModel.GetXpRequiredForSkillLevel(skillLevel);
            }
        }

        public override int GetSkillLevelChange(Hero hero, SkillObject skill, float skillXp)
        {
            try
            {
                // Pooled heroes: XP stays in the pool; levels only come from spending it.
                if (Settings.On(K.SkillsPool) && PlayerHeroes.IsPlayerLike(hero)) return 0;
                if (!Settings.On(K.SkillsMaxLevelOn) || hero == null || skill == null)
                    return BaseModel.GetSkillLevelChange(hero, skill, skillXp);

                var model = Campaign.Current?.Models?.CharacterDevelopmentModel ?? this;
                return SkillXpCurve.LevelsGained(hero.GetSkillValue(skill), skillXp, CurrentMaxLevel(),
                    level => (float)model.GetXpRequiredForSkillLevel(level));
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "GetSkillLevelChange");
                return BaseModel.GetSkillLevelChange(hero, skill, skillXp);
            }
        }

        public override int GetXpAmountForSkillLevelChange(Hero hero, SkillObject skill, int skillLevelChange)
            => BaseModel.GetXpAmountForSkillLevelChange(hero, skill, skillLevelChange);

        public override void GetTraitLevelForTraitXp(Hero hero, TraitObject trait, int newValue, out int traitLevel, out int traitXp)
            => BaseModel.GetTraitLevelForTraitXp(hero, trait, newValue, out traitLevel, out traitXp);

        public override int GetTraitXpRequiredForTraitLevel(TraitObject trait, int traitLevel)
            => BaseModel.GetTraitXpRequiredForTraitLevel(trait, traitLevel);

        public override ExplainedNumber CalculateLearningLimit(IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes, int focusValue,
            SkillObject skill, bool includeDescriptions = false)
        {
            try
            {
                if (FlatLearningFor(SkillContext.LearningHero))
                    return new ExplainedNumber(CurrentMaxLevel(), includeDescriptions, NoLimitText);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "CalculateLearningLimit");
            }

            return BaseModel.CalculateLearningLimit(characterAttributes, focusValue, skill, includeDescriptions);
        }

        public override ExplainedNumber CalculateLearningRate(IReadOnlyPropertyOwner<CharacterAttribute> characterAttributes, int focusValue,
            int skillValue, SkillObject skill, bool includeDescriptions = false)
        {
            try
            {
                var hero = SkillContext.LearningHero;
                if (FlatLearningFor(hero))
                    return new ExplainedNumber(SkillXpRules.FlatLearningRate(Settings.Double(K.SkillsLearningRate)), includeDescriptions, FlatRateText);
                if (hero != null && Settings.On(K.SkillsNoLearningDecay) && PlayerHeroes.IsPlayerLike(hero))
                {
                    var limit = CalculateLearningLimit(characterAttributes, focusValue, skill).ResultNumber;
                    skillValue = SkillXpRules.SkillValueWithoutDecay(skillValue, limit);
                }
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "CalculateLearningRate");
            }

            return BaseModel.CalculateLearningRate(characterAttributes, focusValue, skillValue, skill, includeDescriptions);
        }

        /// <summary>The flat learning rate applies: the setting is on and the hero is of a player clan, or a lord who learns like them (SK49).</summary>
        public static bool FlatLearningFor(Hero hero)
            => hero != null && Settings.On(K.SkillsFlatLearning) && (PlayerHeroes.IsPlayerLike(hero) || PlayerHeroes.IsLearningLord(hero));

        public override SkillObject GetNextSkillToAddFocus(Hero hero) => BaseModel.GetNextSkillToAddFocus(hero);

        public override CharacterAttribute GetNextAttributeToUpgrade(Hero hero) => BaseModel.GetNextAttributeToUpgrade(hero);

        public override PerkObject GetNextPerkToChoose(Hero hero, PerkObject perk) => BaseModel.GetNextPerkToChoose(hero, perk);
    }
}
