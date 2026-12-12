using System;
using System.Threading;
using ScarcityAndSteel.Core.Armour;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace ScarcityAndSteel.Features.Armour
{
    /// <summary>
    /// Heavy throwables break shields (1.5.0, DECISIONS AT32): registers <see cref="ShieldDamageModel"/> on top of the
    /// damage models before it (campaign, including Coop, and custom battle). The toggle and numbers are read at hit
    /// time, so the model is always registered.
    /// </summary>
    public sealed class ShieldDamageFeature : Feature
    {
        internal const string FeatureId = "armour.shield_damage";

        private static bool _registered;

        public override string Id => FeatureId;

        public override string ToggleKey => K.ArmourShieldDamage;

        /// <summary>After the cavalry (0), siege defence (10) and cleave (20) decorators; none of them changes shield damage.</summary>
        public override int Order => 30;

        public override void OnGameStart(Game game, IGameStarter starter)
        {
            _registered = false;
            if (game == null || starter == null) return;

            // Multiplayer game types are not a target of this mod; campaign (incl. Coop) and custom battle are.
            var typeName = game.GameType?.GetType().Name ?? string.Empty;
            if (typeName.IndexOf("Multiplayer", StringComparison.OrdinalIgnoreCase) >= 0) return;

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
                Log.Warn("shield damage: no damage model registered before ours in " + typeName + "; heavy throwables do vanilla shield damage.");
                return;
            }

            starter.AddModel<AgentApplyDamageModel>(new ShieldDamageModel());
            _registered = true;
        }

        public override string Describe()
            => "shield damage x" + Settings.Float(K.ArmourShieldDamageJavelinMult).ToString("0.##") + " from javelins, x" +
               Settings.Float(K.ArmourShieldDamageAxeMult).ToString("0.##") + " from throwing axes; damage model " +
               (_registered ? "on" : "not registered") + "; " + ShieldDamageModel.Stats();
    }

    /// <summary>
    /// Multiplies the damage a shield takes from a thrown javelin or throwing axe. A deterministic function of the hit, so
    /// it gives the same answer on whichever machine computes the hit (in Coop the machine that controls the attacker).
    /// </summary>
    public sealed class ShieldDamageModel : DamageModelDecorator
    {
        private static int _javelinHits;
        private static int _axeHits;

        /// <summary>Shield hits changed since the game started, for the feature list and the autotest.</summary>
        internal static string Stats() => Volatile.Read(ref _javelinHits) + " javelin and " + Volatile.Read(ref _axeHits) + " throwing-axe hit(s) on shields";

        internal static void ResetStats()
        {
            Interlocked.Exchange(ref _javelinHits, 0);
            Interlocked.Exchange(ref _axeHits, 0);
        }

        public override float CalculateShieldDamage(in AttackInformation attackInformation, float baseDamage)
        {
            var damage = BaseModel.CalculateShieldDamage(in attackInformation, baseDamage);
            try
            {
                if (!Settings.On(K.ArmourShieldDamage)) return damage;
                var kind = Classify(attackInformation.AttackerWeapon);
                if (kind == HeavyThrowable.None) return damage;
                if (kind == HeavyThrowable.Javelin) Interlocked.Increment(ref _javelinHits);
                else Interlocked.Increment(ref _axeHits);
                return damage * ShieldDamage.Multiplier(kind, Settings.Float(K.ArmourShieldDamageJavelinMult),
                    Settings.Float(K.ArmourShieldDamageAxeMult));
            }
            catch (Exception ex)
            {
                Log.Error(ShieldDamageFeature.FeatureId, ex, "shield damage");
                return damage;
            }
        }

        /// <summary>The thrown usages only: a javelin's or throwing axe's melee usage has a polearm or axe class instead.</summary>
        private static HeavyThrowable Classify(in MissionWeapon weapon)
        {
            if (weapon.IsEmpty) return HeavyThrowable.None;
            var usage = weapon.CurrentUsageItem;
            if (usage == null) return HeavyThrowable.None;
            switch (usage.WeaponClass)
            {
                case WeaponClass.Javelin:
                    return HeavyThrowable.Javelin;
                case WeaponClass.ThrowingAxe:
                    return HeavyThrowable.ThrowingAxe;
                default:
                    return HeavyThrowable.None;
            }
        }
    }
}
