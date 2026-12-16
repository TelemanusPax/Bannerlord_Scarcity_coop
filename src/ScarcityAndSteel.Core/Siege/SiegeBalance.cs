using System;

namespace ScarcityAndSteel.Core.Siege
{
    /// <summary>
    /// The defenders' advantage in a siege assault: one defender is worth <c>ratio</c> attackers of the same kind.
    /// Pure, deterministic functions behind the battle damage model, the auto-resolve decorator and the AI's decision
    /// to assault.
    ///
    /// Auto-resolve. The game simulates a battle in rounds of "ticks"; in each tick a random troop of one side hits a
    /// random troop of the other (damage ~ 40 x (0.5..1) x (striker power / struck power)^0.7 x advantage; a regular
    /// troop is knocked out with probability damage / max hit points, a hero loses the damage from his hit points).
    /// For a field battle the number of ticks per round is the same function of (own count, enemy count) for both
    /// sides. Siege assaults use their own tick formula driven by the settlement's walls and siege engines, plus a
    /// -10 % attacker advantage and troop-type modifiers that favour the defenders' archers. This class replaces all
    /// of that with one rule: the battle is fought as a field battle between the attackers and <c>ratio</c> x the
    /// defenders, and every hit on a defender does 1/<c>ratio</c> of its damage. In those equations each defender is
    /// exactly <c>ratio</c> attackers (same ticks as that many attackers, <c>ratio</c> times the hit points), so equal
    /// troops at <c>ratio</c> attackers per defender are an even match for any army size.
    /// </summary>
    public static class SiegeBalance
    {
        /// <summary>BattleSideEnum values of the game: None, Defender, Attacker.</summary>
        public const int SideNone = -1;
        public const int SideDefender = 0;
        public const int SideAttacker = 1;

        /// <summary>Exponent of the power ratio in the game's simulated hit (DefaultCombatSimulationModel.SimulateHit).</summary>
        public const double HitPowerExponent = 0.7;

        /// <summary>The game's siege-assault attacker advantage factor (GetBattleAdvantage adds -0.1); cancelled.</summary>
        public const float VanillaSiegeAttackerFactor = -0.1f;

        /// <summary>A multiplier or ratio setting made safe: below 1, NaN or infinite counts as 1 (no change).</summary>
        public static double Multiplier(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 1) return 1;
            return value;
        }

        // ------------------------------------------------------------------------------------------------ battles

        /// <summary>Health (or health limit) of a defender agent: <paramref name="health"/> x the health multiplier.</summary>
        public static float ScaledHealth(float health, double healthMultiplier)
        {
            if (!(health > 0)) return health;
            return (float)(health * Multiplier(healthMultiplier));
        }

        /// <summary>Damage a defender deals to an attacker: x the damage multiplier.</summary>
        public static float DamageDealtByDefender(float damage, double damageMultiplier)
        {
            if (!(damage > 0)) return damage;
            return (float)(damage * Multiplier(damageMultiplier));
        }

        /// <summary>
        /// Damage a defending hero takes. A hero's health bar is written back to the campaign (vanilla when he leaves the
        /// battle, Coop after every blow), so his health is not raised; dividing the damage gives him the same staying
        /// power.
        /// </summary>
        public static float DamageTakenByDefenderHero(float damage, double healthMultiplier)
        {
            if (!(damage > 0)) return damage;
            return (float)(damage / Multiplier(healthMultiplier));
        }

        // ------------------------------------------------------------------------------------------- auto-resolve

        /// <summary>
        /// Ticks per simulation round of a siege assault: the game's field-battle formula with <paramref name="ratio"/> x
        /// the remaining defenders on the defenders' side (MapEvent counts, game float maths and rounding). An
        /// invulnerable battle gets no ticks; a retreating side gets none.
        /// </summary>
        public static (int defenderRounds, int attackerRounds) SimulationTicks(int defenders, int attackers, double ratio, bool invulnerable,
            int retreatingSide)
        {
            if (invulnerable) return (0, 0);
            var a = Math.Max(0, attackers);
            var e = (float)(Math.Max(0, defenders) * Multiplier(ratio));
            int def;
            int att;
            if (e <= 10f)
            {
                def = Math.Max(GameRound(Math.Min(a * 3f, e * 0.3f)), 1);
                att = Math.Max(GameRound(Math.Min(e * 3f, a * 0.3f)), 1);
            }
            else
            {
                def = GameRound(Math.Min(a * 2f, GamePow(e, 0.6f)));
                att = GameRound(Math.Min(e * 2f, GamePow(a, 0.6f)));
            }

            if (retreatingSide == SideAttacker) att = 0;
            else if (retreatingSide == SideDefender) def = 0;
            return (def, att);
        }

        /// <summary>
        /// Damage of one simulated hit in a siege assault. <paramref name="vanillaDamage"/> is the game's result (the
        /// caller truncates it to an integer). It is first multiplied by <paramref name="contextFactor"/> (see
        /// <see cref="ContextFactor"/>); a hit on a defender is then truncated like the game does and divided by
        /// <paramref name="struckDivisor"/>, rounded to the nearest integer (halves to even, so there is no bias).
        /// </summary>
        public static float HitDamage(float vanillaDamage, double contextFactor, double struckDivisor)
        {
            if (!(vanillaDamage > 0)) return vanillaDamage;
            var factor = double.IsNaN(contextFactor) || double.IsInfinity(contextFactor) || contextFactor <= 0 ? 1 : contextFactor;
            var neutral = vanillaDamage * factor;
            var divisor = Multiplier(struckDivisor);
            if (divisor <= 1) return (float)neutral;
            var whole = Math.Floor(neutral);
            return (float)Math.Round(whole / divisor, MidpointRounding.ToEven);
        }

        /// <summary>
        /// Troop-type modifiers made the same for both sides. The game's siege context gives each troop type a
        /// power modifier that depends on the side (archers +30 % defending, -20 % attacking; horse archers alike;
        /// cavalry -10 % on both). The shared value is the mean of the two, so a troop type is equally strong on both
        /// sides and the defenders' whole edge is the ratio.
        /// </summary>
        public static double SharedContext(double asAttacker, double asDefender) => (asAttacker + asDefender) / 2;

        /// <summary>
        /// Factor that turns a hit computed with the side-specific troop modifiers into one computed with the shared
        /// ones: ((striker shared / striker now) x (struck now / struck shared))^exponent, where each power is
        /// 1 + leader modifier + context modifier (DefaultMilitaryPowerModel.GetTroopPower). 1 when a power is not
        /// positive. The exponent is the one the simulated hit has in this world: the game's
        /// <see cref="HitPowerExponent"/>, or TAOM's.
        /// </summary>
        public static double ContextFactor(double strikerLeader, double strikerSideContext, double strikerSharedContext, double struckLeader,
            double struckSideContext, double struckSharedContext, double exponent = HitPowerExponent)
        {
            var strikerNow = 1 + strikerLeader + strikerSideContext;
            var strikerShared = 1 + strikerLeader + strikerSharedContext;
            var struckNow = 1 + struckLeader + struckSideContext;
            var struckShared = 1 + struckLeader + struckSharedContext;
            if (!(strikerNow > 0) || !(strikerShared > 0) || !(struckNow > 0) || !(struckShared > 0)) return 1;
            var ratio = strikerShared / strikerNow * (struckNow / struckShared);
            if (double.IsNaN(ratio) || double.IsInfinity(ratio) || ratio <= 0) return 1;
            return Math.Pow(ratio, exponent);
        }

        // ------------------------------------------------------------------------------------------------ AI

        /// <summary>
        /// May the besieging AI assault now? Never without defenders to beat; otherwise it needs a ram, a siege tower or
        /// a breach when <paramref name="requireEngine"/>, and attacker strength of at least <paramref name="ratio"/> x
        /// the defenders' strength.
        /// </summary>
        public static bool AssaultAllowed(double attackerStrength, double defenderStrength, double ratio, bool requireEngine,
            bool hasEngineOrBreach)
        {
            if (!(defenderStrength > 0)) return true;
            if (requireEngine && !hasEngineOrBreach) return false;
            var r = double.IsNaN(ratio) || ratio < 0 ? 0 : ratio;
            return attackerStrength >= r * defenderStrength;
        }

        // ------------------------------------------------------------------------------------------ game maths

        /// <summary>TaleWorlds.Library.MathF.Round(float): Math.Round on the double, halves to even.</summary>
        public static int GameRound(float value) => (int)Math.Round((double)value);

        /// <summary>TaleWorlds.Library.MathF.Pow(float, float): Math.Pow on doubles, back to float.</summary>
        public static float GamePow(float x, float y) => (float)Math.Pow(x, y);
    }
}
