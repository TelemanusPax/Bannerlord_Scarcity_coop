using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// Skill XP multiplier (HeroDeveloper.AddSkillXp is its only caller): x4 (setting) for the player, companions and
    /// family, on top of the previous model's value. Character-level XP is not affected (the game adds raw XP to it
    /// before this multiplier). "+N levels" grants are never multiplied.
    /// </summary>
    internal sealed class SnsGenericXpModel : GenericXpModel
    {
        public override float GetXpMultiplier(Hero hero)
        {
            var baseValue = BaseModel.GetXpMultiplier(hero);
            try
            {
                if (!Settings.On(K.SkillsXpBoost)) return baseValue;
                return SkillXpRules.Multiplier(baseValue, PlayerHeroes.IsPlayerLike(hero), true, Settings.Double(K.SkillsXpMult),
                    SkillContext.InLevelGrant);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "GetXpMultiplier");
                return baseValue;
            }
        }
    }
}
