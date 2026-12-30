using System;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// Decorator over the game's damage model for battles with the Host or with a relic in them: the warlord and his captains
    /// withstand and deal more, a burning blade cuts deeper, the Mantle of Smoke turns arrows. A function of the hit, the
    /// synchronised settings and the battle's own reading of the story, so every machine gets the same answer.
    /// </summary>
    internal sealed class AshenDamageModel : DamageModelDecorator
    {
        public override float ApplyGeneralDamageModifiers(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage)
        {
            var damage = BaseModel.ApplyGeneralDamageModifiers(in attackInformation, in collisionData, baseDamage);
            var battle = AshenBattle.Current;
            return battle == null || !(damage > 0) ? damage : battle.Weigh(attackInformation.AttackerAgent, attackInformation.VictimAgent, collisionData.IsMissile, damage);
        }

        /// <summary>Nobody knocks the warlord off his stride.</summary>
        public override bool DecideAgentShrugOffBlow(Agent victimAgent, in AttackCollisionData collisionData, in Blow blow)
            => AshenBattle.Current?.IsUnshaken(victimAgent) == true || BaseModel.DecideAgentShrugOffBlow(victimAgent, in collisionData, in blow);

        public override bool DecideAgentKnockedDownByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
            => AshenBattle.Current?.IsUnshaken(victimAgent) != true && BaseModel.DecideAgentKnockedDownByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

        public override bool DecideAgentKnockedBackByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData, WeaponComponentData attackerWeapon, in Blow blow)
            => AshenBattle.Current?.IsUnshaken(victimAgent) != true && BaseModel.DecideAgentKnockedBackByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
    }

    /// <summary>The Hollow Eye: its bearer's party sees further on the map.</summary>
    internal sealed class AshenSightModel : MapVisibilityModel
    {
        public override float GetPartySeeingRangeBase(MobileParty party)
        {
            var range = BaseModel.GetPartySeeingRangeBase(party);
            try
            {
                return party?.LeaderHero != null && AshenClient.Bears(party.LeaderHero, Relics.Eye) ? range * (1f + (float)Relics.EyeSight) : range;
            }
            catch (Exception ex)
            {
                Log.Debug("[" + AshenFeature.FeatureId + "] sight: " + ex.Message);
                return range;
            }
        }

        public override float MaximumSeeingRange() => BaseModel.MaximumSeeingRange() * (AshenClient.Now?.RelicOf(Relics.Eye) == null ? 1f : 1f + (float)Relics.EyeSight);

        public override ExplainedNumber GetPartySpottingRange(MobileParty party, bool includeDescriptions = false) => BaseModel.GetPartySpottingRange(party, includeDescriptions);

        public override float GetPartySpottingRatioForMainPartySeeingRange(MobileParty party) => BaseModel.GetPartySpottingRatioForMainPartySeeingRange(party);

        public override float GetHideoutSpottingDistance() => BaseModel.GetHideoutSpottingDistance();

        public override void GetMobilePartyVisibilityAndInspectedState(MobileParty mobileParty, Vec2[] points, float seeingRange, out bool isVisible, out bool isInspected)
            => BaseModel.GetMobilePartyVisibilityAndInspectedState(mobileParty, points, seeingRange, out isVisible, out isInspected);

        public override void GetSettlementInspectedState(Settlement settlement, Vec2[] points, float seeingRange, out bool isInspected, out bool isDistanceDependent)
            => BaseModel.GetSettlementInspectedState(settlement, points, seeingRange, out isInspected, out isDistanceDependent);

        public override bool IsVisibilityPersistent(MobileParty mobileParty) => BaseModel.IsVisibilityPersistent(mobileParty);
    }
}
