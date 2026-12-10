using System;
using System.Threading;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The player's cleave, a decorator over the game's damage model (campaign and custom battle). A swing by the
    /// player's own character with a two-handed polearm (Polearm above skills.cleave.polearm_skill) or a weapon of the
    /// Two Handed skill (Two Handed above skills.cleave.two_handed_skill) keeps part of its momentum after hitting a man
    /// and slices through him instead of sticking, so the game carries it on into the next man (<see cref="Cleave"/>).
    ///
    /// Only an agent this machine's player controls counts. The game computes a melee hit on the machine that controls
    /// the attacker, so in Coop each player's own swings are decided in his own game; companions, troops and the other
    /// player's character as seen from here are never affected. Everything else passes on to the previous model.
    /// </summary>
    internal sealed class CleaveDamageModel : DamageModelDecorator
    {
        internal const string FeatureId = "skills.cleave";

        /// <summary>
        /// Autotest only: every agent counts as the player and the skill check is skipped, so the AI's two-handers
        /// cleave in the test battles (the player's own character is AI-controlled there).
        /// </summary>
        internal static bool TestEveryAgent;

        // Hits of qualifying swings by how many men the swing had already gone through (0, 1, 2 or more), and the
        // later hits made with weapons the game alone never carries on (anything but two-handed axes and maces).
        private static int _firstMen, _secondMen, _laterMen, _carriedByCleave, _cleaveOnly;

        public override float CalculateRemainingMomentum(float originalMomentum, in Blow b, in AttackCollisionData collisionData, Agent attacker,
            Agent victim, in MissionWeapon attackerWeapon, bool isCrushThrough)
        {
            var vanilla = BaseModel.CalculateRemainingMomentum(originalMomentum, in b, in collisionData, attacker, victim, in attackerWeapon,
                isCrushThrough);
            try
            {
                if (isCrushThrough || !Applies(in b, in collisionData, attacker, in attackerWeapon)) return vanilla;

                var forceKept = Settings.Float(K.SkillsCleaveForceKept);
                Count(originalMomentum, forceKept, in attackerWeapon);
                var kept = Cleave.RemainingMomentum(originalMomentum, vanilla, forceKept, Settings.Int(K.SkillsCleaveMaxMen));
                if (kept > vanilla) Interlocked.Increment(ref _carriedByCleave);
                return kept;
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "momentum");
                return vanilla;
            }
        }

        public override void DecideWeaponCollisionReaction(in Blow registeredBlow, in AttackCollisionData collisionData, Agent attacker,
            Agent defender, in MissionWeapon attackerWeapon, bool isFatalHit, bool isShruggedOff, float momentumRemaining,
            out MeleeCollisionReaction colReaction)
        {
            BaseModel.DecideWeaponCollisionReaction(in registeredBlow, in collisionData, attacker, defender, in attackerWeapon, isFatalHit,
                isShruggedOff, momentumRemaining, out colReaction);
            try
            {
                // The momentum has already been updated for this hit: while the cleave carries the swing on, a blade
                // that would stick in the man (an axe's non-fatal hit) or glance off his armour slices through him.
                if (colReaction != MeleeCollisionReaction.Stuck && colReaction != MeleeCollisionReaction.Bounced) return;
                if (momentumRemaining < Cleave.MinMomentum) return;
                if (!Applies(in registeredBlow, in collisionData, attacker, in attackerWeapon)) return;
                colReaction = MeleeCollisionReaction.SlicedThrough;
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "collision reaction");
            }
        }

        /// <summary>
        /// A damaging swing of the player's character into a man, not blocked by a shield, with a weapon and skill that
        /// allow cleaving.
        /// </summary>
        private static bool Applies(in Blow blow, in AttackCollisionData collisionData, Agent attacker, in MissionWeapon weapon)
        {
            if (attacker == null || !attacker.IsHuman) return false;
            if (!TestEveryAgent && !attacker.IsPlayerControlled) return false;
            if (!Settings.On(K.SkillsCleave)) return false;
            if (blow.InflictedDamage <= 0 || blow.StrikeType != StrikeType.Swing) return false;
            if (!collisionData.IsColliderAgent || collisionData.AttackBlockedWithShield || collisionData.CollidedWithShieldOnBack ||
                collisionData.IsAlternativeAttack || collisionData.IsHorseCharge)
            {
                return false;
            }

            if (attacker.IsDoingPassiveAttack || weapon.IsEmpty) return false;
            var usage = weapon.CurrentUsageItem;
            if (usage == null) return false;
            var polearm = usage.WeaponClass == WeaponClass.TwoHandedPolearm;
            var twoHanded = usage.RelevantSkill == DefaultSkills.TwoHanded;
            if (!polearm && !twoHanded) return false;
            if (MissionCombatMechanicsHelper.HitWithAnotherBone(in collisionData, attacker, in weapon)) return false;
            if (TestEveryAgent) return true;

            var character = attacker.Character;
            if (character == null) return false;
            return Cleave.SkillQualifies(polearm, twoHanded, character.GetSkillValue(DefaultSkills.Polearm),
                character.GetSkillValue(DefaultSkills.TwoHanded), Settings.Int(K.SkillsCleavePolearmSkill),
                Settings.Int(K.SkillsCleaveTwoHandedSkill));
        }

        private static void Count(float momentumBefore, float forceKept, in MissionWeapon weapon)
        {
            var before = Cleave.MenBefore(momentumBefore, forceKept);
            if (before == 0)
            {
                Interlocked.Increment(ref _firstMen);
                return;
            }

            if (before == 1) Interlocked.Increment(ref _secondMen);
            else Interlocked.Increment(ref _laterMen);
            var cls = weapon.CurrentUsageItem?.WeaponClass ?? WeaponClass.Undefined;
            if (cls != WeaponClass.TwoHandedAxe && cls != WeaponClass.TwoHandedMace) Interlocked.Increment(ref _cleaveOnly);
        }

        /// <summary>Clears the counters (the autotest does at the start of each battle).</summary>
        internal static void ResetStats()
        {
            _firstMen = _secondMen = _laterMen = _carriedByCleave = _cleaveOnly = 0;
        }

        /// <summary>Hits of qualifying swings since the counters were cleared.</summary>
        internal static string Stats()
        {
            return "first men " + _firstMen + ", second men " + _secondMen + ", third or later " + _laterMen + " (" + _cleaveOnly +
                   " of them with weapons the game alone stops at the first man); momentum kept by the cleave " + _carriedByCleave +
                   " time(s)";
        }

        /// <summary>A second or later man has been hit by a swing the game alone would have stopped at the first.</summary>
        internal static int CleaveOnlyHits => _cleaveOnly;

        /// <summary>Later men (second, third, ...) hit by qualifying swings.</summary>
        internal static int LaterMen => _secondMen + _laterMen;
    }
}
