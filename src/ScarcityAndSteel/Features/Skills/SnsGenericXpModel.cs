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
    /// family, on top of the previous model's value, and since 1.5.0 x5 (setting) again for companions and family, the
    /// player clan's heroes who are not human players (DECISIONS SK41). Character-level XP is not affected (the game adds
    /// raw XP to it before this multiplier). "+N levels" grants are never multiplied.
    /// </summary>
    internal sealed class SnsGenericXpModel : GenericXpModel
    {
        public override float GetXpMultiplier(Hero hero)
        {
            var baseValue = BaseModel.GetXpMultiplier(hero);
            try
            {
                var playerLike = PlayerHeroes.IsPlayerLike(hero);
                if (!playerLike) return baseValue;
                var grant = SkillContext.InLevelGrant;
                var value = SkillXpRules.Multiplier(baseValue, true, Settings.On(K.SkillsXpBoost), Settings.Double(K.SkillsXpMult), grant);
                return SkillXpRules.CompanionAndFamilyMultiplier(value, !Recruitment.PlayerHeroes.IsHumanPlayer(hero),
                    Settings.On(K.SkillsCompanionXp), Settings.Double(K.SkillsCompanionXpMult), grant);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "GetXpMultiplier");
                return baseValue;
            }
        }
    }
}
