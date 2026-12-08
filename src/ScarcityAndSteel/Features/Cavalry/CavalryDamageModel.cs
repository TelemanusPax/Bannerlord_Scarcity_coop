using System;
using ScarcityAndSteel.Core.Cavalry;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>
    /// Decorator over the game's damage model (campaign and custom battle). Adds:
    ///  * horse vulnerability: extra damage to horses from spear/pike/lance points and from arrows and bolts;
    ///  * knockdown and push-back by charging horses (wider push cone, knockdown strength);
    ///  * weight and speed: the rider's momentum widens the push cone and decides knockdowns.
    /// Everything else delegates to the previous model. All of it is a deterministic function of the hit, so it gives
    /// the same answer on whichever machine computes the hit (in Coop the machine that controls the attacker).
    /// </summary>
    public sealed class CavalryDamageModel : AgentApplyDamageModel
    {
        // ---- Horse vulnerability -------------------------------------------------------------------------------

        public override float ApplyGeneralDamageModifiers(in AttackInformation attackInformation, in AttackCollisionData collisionData,
            float baseDamage)
        {
            var damage = BaseModel.ApplyGeneralDamageModifiers(in attackInformation, in collisionData, baseDamage);
            try
            {
                if (!attackInformation.IsVictimAgentMount || !Settings.On(K.CavHorseDamage)) return damage;
                var weapon = attackInformation.AttackerWeapon;
                if (weapon.IsEmpty) return damage;
                var usage = weapon.CurrentUsageItem;
                if (usage == null) return damage;

                var cls = usage.WeaponClass;
                var kind = HorseDamage.Classify(
                    collisionData.IsMissile,
                    cls == WeaponClass.Arrow || cls == WeaponClass.Bolt || cls == WeaponClass.Bow || cls == WeaponClass.Crossbow,
                    cls == WeaponClass.OneHandedPolearm || cls == WeaponClass.TwoHandedPolearm || cls == WeaponClass.LowGripPolearm,
                    collisionData.StrikeType == (int)StrikeType.Thrust,
                    collisionData.DamageType == (int)DamageTypes.Pierce,
                    attackInformation.IsAttackerAgentDoingPassiveAttack);
                if (kind == HorseHitKind.Other) return damage;

                return damage * HorseDamage.Multiplier(true, kind, Settings.Float(K.CavHorseDamagePolearmMult),
                    Settings.Float(K.CavHorseDamageMissileMult));
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Combat, ex, "horse damage");
                return damage;
            }
        }

        // ---- Knockdown, push-back, weight and speed --------------------------------------------------------------

        public override bool DecideAgentKnockedBackByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData,
            WeaponComponentData attackerWeapon, in Blow blow)
        {
            var vanilla = BaseModel.DecideAgentKnockedBackByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
            try
            {
                if (!IsChargeOnFootman(attackerAgent, victimAgent, in collisionData)) return vanilla;
                var tuning = ReadTuning();
                if (!tuning.Active) return vanilla;

                var dot = ContactDot(attackerAgent, victimAgent, in collisionData);
                var momentum = tuning.Knock.WeightAndSpeed ? MomentumRatio(attackerAgent, in tuning.Knock) : 1f;
                return ChargeKnock.PushesBack(dot, ChargeKnock.PushAngleDeg(in tuning.Knock, momentum));
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Combat, ex, "charge push-back");
                return vanilla;
            }
        }

        public override bool DecideAgentKnockedDownByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData,
            WeaponComponentData attackerWeapon, in Blow blow)
        {
            var vanilla = BaseModel.DecideAgentKnockedDownByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);
            try
            {
                if (!IsChargeOnFootman(attackerAgent, victimAgent, in collisionData)) return vanilla;
                var tuning = ReadTuning();
                if (!tuning.Active) return vanilla;

                // Same preconditions as the game: a shrugged-off blow never knocks down, and a charge only knocks
                // down a man it has pushed back.
                if ((blow.BlowFlag & BlowFlags.ShrugOff) != 0) return false;
                if ((blow.BlowFlag & BlowFlags.KnockBack) == 0) return false;

                var resistance = MissionGameModels.Current.AgentStatCalculateModel.GetKnockDownResistance(victimAgent, (StrikeType)(-1));
                var penetration = GetHorseChargePenetration();

                if (tuning.Knock.WeightAndSpeed)
                {
                    var dot = ContactDot(attackerAgent, victimAgent, in collisionData);
                    var momentum = MomentumRatio(attackerAgent, in tuning.Knock);
                    return ChargeKnock.KnocksDownByMomentum(momentum, dot, tuning.Knock.Strength, tuning.Knock.KnockdownMomentum, resistance,
                        penetration);
                }

                return ChargeKnock.KnocksDownByDamage(collisionData.InflictedDamage, victimAgent.HealthLimit, resistance, penetration,
                    tuning.Knock.Strength);
            }
            catch (Exception ex)
            {
                Log.Error(CavalryIds.Combat, ex, "charge knockdown");
                return vanilla;
            }
        }

        private struct KnockSettings
        {
            public bool Active;
            public KnockTuning Knock;
        }

        private static KnockSettings ReadTuning()
        {
            var knockdown = Settings.On(K.CavKnockdown);
            var weight = Settings.On(K.CavWeight);
            var s = new KnockSettings { Active = knockdown || weight };
            if (!s.Active) return s;

            s.Knock = new KnockTuning
            {
                PushAngleDeg = knockdown ? Settings.Float(K.CavKnockdownPushAngle) : ChargeKnock.VanillaPushAngleDeg,
                Strength = knockdown ? Settings.Float(K.CavKnockdownStrength) : 1f,
                WeightAndSpeed = weight,
                RefWeightKg = Settings.Float(K.CavWeightRefWeight),
                RefSpeed = Settings.Float(K.CavWeightRefSpeed),
                AngleGainDeg = Settings.Float(K.CavWeightAngleGain),
                MaxAngleDeg = Settings.Float(K.CavWeightMaxAngle),
                KnockdownMomentum = Settings.Float(K.CavWeightKnockdownMomentum),
            };
            return s;
        }

        /// <summary>A charging horse hitting a man on foot (the only case this model changes).</summary>
        private static bool IsChargeOnFootman(Agent attacker, Agent victim, in AttackCollisionData collisionData)
        {
            return collisionData.IsHorseCharge && attacker != null && victim != null && victim.IsHuman && !victim.HasMount;
        }

        private static float ContactDot(Agent horse, Agent victim, in AttackCollisionData collisionData)
        {
            var victimPos = victim.Position.AsVec2;
            var contact = collisionData.CollisionGlobalPosition.AsVec2;
            var heading = horse.GetMovementDirection();
            return ChargeKnock.ContactDot(new V2(victimPos.x, victimPos.y), new V2(contact.x, contact.y), new V2(heading.x, heading.y));
        }

        private static float MomentumRatio(Agent horse, in KnockTuning t)
        {
            var weight = CavalryAgents.ChargeWeightKg(horse, t.RefWeightKg);
            var speed = horse.GetCurrentVelocity().Length;
            return ChargeKnock.MomentumRatio(weight, speed, t.RefWeightKg, t.RefSpeed);
        }

        // ---- Everything else delegates ---------------------------------------------------------------------------

        public override bool IsDamageIgnored(in AttackInformation attackInformation, in AttackCollisionData collisionData) =>
            BaseModel.IsDamageIgnored(in attackInformation, in collisionData);

        public override float ApplyDamageAmplifications(in AttackInformation attackInformation, in AttackCollisionData collisionData,
            float baseDamage) => BaseModel.ApplyDamageAmplifications(in attackInformation, in collisionData, baseDamage);

        public override float ApplyDamageScaling(in AttackInformation attackInformation, in AttackCollisionData collisionData, float baseDamage) =>
            BaseModel.ApplyDamageScaling(in attackInformation, in collisionData, baseDamage);

        public override float ApplyDamageReductions(in AttackInformation attackInformation, in AttackCollisionData collisionData,
            float baseDamage) => BaseModel.ApplyDamageReductions(in attackInformation, in collisionData, baseDamage);

        public override void DecideMissileWeaponFlags(Agent attackerAgent, in MissionWeapon missileWeapon, ref WeaponFlags missileWeaponFlags) =>
            BaseModel.DecideMissileWeaponFlags(attackerAgent, in missileWeapon, ref missileWeaponFlags);

        public override void CalculateDefendedBlowStunMultipliers(Agent attackerAgent, Agent defenderAgent, CombatCollisionResult collisionResult,
            WeaponComponentData attackerWeapon, WeaponComponentData defenderWeapon, ref float attackerStunPeriod, ref float defenderStunPeriod) =>
            BaseModel.CalculateDefendedBlowStunMultipliers(attackerAgent, defenderAgent, collisionResult, attackerWeapon, defenderWeapon,
                ref attackerStunPeriod, ref defenderStunPeriod);

        public override float CalculateStaggerThresholdDamage(Agent defenderAgent, in Blow blow) =>
            BaseModel.CalculateStaggerThresholdDamage(defenderAgent, in blow);

        public override float CalculateAlternativeAttackDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData,
            WeaponComponentData weapon) => BaseModel.CalculateAlternativeAttackDamage(in attackInformation, in collisionData, weapon);

        public override float CalculatePassiveAttackDamage(in AttackInformation attackInformation, in AttackCollisionData collisionData,
            float baseDamage) => BaseModel.CalculatePassiveAttackDamage(in attackInformation, in collisionData, baseDamage);

        public override MeleeCollisionReaction DecidePassiveAttackCollisionReaction(Agent attacker, Agent defender, bool isFatalHit) =>
            BaseModel.DecidePassiveAttackCollisionReaction(attacker, defender, isFatalHit);

        public override void DecideWeaponCollisionReaction(in Blow registeredBlow, in AttackCollisionData collisionData, Agent attacker,
            Agent defender, in MissionWeapon attackerWeapon, bool isFatalHit, bool isShruggedOff, float momentumRemaining,
            out MeleeCollisionReaction colReaction) =>
            BaseModel.DecideWeaponCollisionReaction(in registeredBlow, in collisionData, attacker, defender, in attackerWeapon, isFatalHit,
                isShruggedOff, momentumRemaining, out colReaction);

        public override float CalculateShieldDamage(in AttackInformation attackInformation, float baseDamage) =>
            BaseModel.CalculateShieldDamage(in attackInformation, baseDamage);

        public override float CalculateSailFireDamage(Agent attackerAgent, IShipOrigin shipOrigin, float baseDamage, bool damageFromShipMachine) =>
            BaseModel.CalculateSailFireDamage(attackerAgent, shipOrigin, baseDamage, damageFromShipMachine);

        public override float CalculateHullFireDamage(float baseFireDamage, IShipOrigin shipOrigin) =>
            BaseModel.CalculateHullFireDamage(baseFireDamage, shipOrigin);

        public override float GetDamageMultiplierForBodyPart(BoneBodyPartType bodyPart, DamageTypes type, bool isHuman, bool isMissile) =>
            BaseModel.GetDamageMultiplierForBodyPart(bodyPart, type, isHuman, isMissile);

        public override bool CanWeaponIgnoreFriendlyFireChecks(WeaponComponentData weapon) => BaseModel.CanWeaponIgnoreFriendlyFireChecks(weapon);

        public override bool CanWeaponDealSneakAttack(in AttackInformation attackInformation, WeaponComponentData weapon) =>
            BaseModel.CanWeaponDealSneakAttack(in attackInformation, weapon);

        public override bool CanWeaponDismount(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow,
            in AttackCollisionData collisionData) => BaseModel.CanWeaponDismount(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override bool CanWeaponKnockback(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow,
            in AttackCollisionData collisionData) => BaseModel.CanWeaponKnockback(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override bool CanWeaponKnockDown(Agent attackerAgent, Agent victimAgent, WeaponComponentData attackerWeapon, in Blow blow,
            in AttackCollisionData collisionData) =>
            BaseModel.CanWeaponKnockDown(attackerAgent, victimAgent, attackerWeapon, in blow, in collisionData);

        public override bool DecideCrushedThrough(Agent attackerAgent, Agent defenderAgent, float totalAttackEnergy,
            Agent.UsageDirection attackDirection, StrikeType strikeType, WeaponComponentData defendItem, bool isPassiveUsageHit) =>
            BaseModel.DecideCrushedThrough(attackerAgent, defenderAgent, totalAttackEnergy, attackDirection, strikeType, defendItem,
                isPassiveUsageHit);

        public override float CalculateRemainingMomentum(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker,
            Agent victim, in MissionWeapon attackerWeapon, bool isCrushThrough) =>
            BaseModel.CalculateRemainingMomentum(originalMomentum, in b, in collisionData, attacker, victim, in attackerWeapon, isCrushThrough);

        public override bool DecideAgentShrugOffBlow(Agent victimAgent, in AttackCollisionData collisionData, in Blow blow) =>
            BaseModel.DecideAgentShrugOffBlow(victimAgent, in collisionData, in blow);

        public override bool DecideAgentDismountedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData,
            WeaponComponentData attackerWeapon, in Blow blow) =>
            BaseModel.DecideAgentDismountedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

        public override bool DecideMountRearedByBlow(Agent attackerAgent, Agent victimAgent, in AttackCollisionData collisionData,
            WeaponComponentData attackerWeapon, in Blow blow) =>
            BaseModel.DecideMountRearedByBlow(attackerAgent, victimAgent, in collisionData, attackerWeapon, in blow);

        public override bool ShouldMissilePassThroughAfterShieldBreak(Agent attackerAgent, WeaponComponentData attackerWeapon) =>
            BaseModel.ShouldMissilePassThroughAfterShieldBreak(attackerAgent, attackerWeapon);

        public override float GetDismountPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow,
            in AttackCollisionData collisionData) => BaseModel.GetDismountPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override float GetKnockBackPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow,
            in AttackCollisionData collisionData) => BaseModel.GetKnockBackPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override float GetKnockDownPenetration(Agent attackerAgent, WeaponComponentData attackerWeapon, in Blow blow,
            in AttackCollisionData collisionData) => BaseModel.GetKnockDownPenetration(attackerAgent, attackerWeapon, in blow, in collisionData);

        public override float GetHorseChargePenetration() => BaseModel.GetHorseChargePenetration();
    }
}
