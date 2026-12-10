using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace ScarcityAndSteel.Features.Siege
{
    /// <summary>
    /// Decorator over the game's damage model (campaign and custom battle). In a siege assault
    /// (<see cref="SiegeDefenceMissionLogic.IsAssault"/>), after every other damage rule:
    ///  * a defender's hit on an attacker (or the attacker's mount) does siege.defender.damage_mult x the damage;
    ///  * a defending hero takes damage / siege.defender.health_mult from any source (regular defenders get the
    ///    higher health instead, see <see cref="SiegeDefenceMissionLogic"/>).
    /// Hits on walls, gates and siege engines (no victim agent), shield damage and friendly fire are unchanged.
    /// Missiles from siege engines a defender operates count as his hits (the game passes them through the same
    /// calculation with the operator as attacker). Everything else delegates to the previous model. A deterministic
    /// function of the hit, so whichever machine computes a hit (in Coop the attacker's) gets the same answer.
    /// </summary>
    internal sealed class SiegeDefenceDamageModel : DamageModelDecorator
    {
        public override float ApplyGeneralDamageModifiers(in AttackInformation attackInformation, in AttackCollisionData collisionData,
            float baseDamage)
        {
            var damage = BaseModel.ApplyGeneralDamageModifiers(in attackInformation, in collisionData, baseDamage);
            try
            {
                if (!(damage > 0) || !Settings.On(K.SiegeDefence)) return damage;
                var victim = attackInformation.VictimAgent;
                if (victim == null || !SiegeDefenceMissionLogic.IsAssault(Mission.Current)) return damage;

                var victimSide = SiegeDefenceMissionLogic.SideOf(victim);
                if (victimSide == BattleSideEnum.Defender)
                {
                    return victim.IsHuman && victim.IsHero
                        ? SiegeBalance.DamageTakenByDefenderHero(damage, Settings.Double(K.SiegeDefenderHealthMult))
                        : damage;
                }

                if (victimSide != BattleSideEnum.Attacker || attackInformation.IsFriendlyFire) return damage;
                if (SiegeDefenceMissionLogic.SideOf(attackInformation.AttackerAgent) != BattleSideEnum.Defender) return damage;
                return SiegeBalance.DamageDealtByDefender(damage, Settings.Double(K.SiegeDefenderDamageMult));
            }
            catch (Exception ex)
            {
                Log.Error(SiegeDefenceFeature.FeatureId, ex, "defender damage");
                return damage;
            }
        }
    }
}
