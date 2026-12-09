using System;
using ScarcityAndSteel.Core.Siege;

namespace ScarcityAndSteel.Tests.Siege
{
    /// <summary>
    /// A small copy of the game's auto-resolve loop for two armies of identical regular troops, with a seeded random
    /// source (read from the v1.5.7 IL):
    ///  * MapEvent.SimulateBattleRound: ticks = CombatSimulationModel.GetSimulationTicksForBattleRound; while ticks are
    ///    left and both sides stand, the attackers strike with probability attackerTicks / (attackerTicks + defenderTicks);
    ///  * DefaultCombatSimulationModel.SimulateHit: damage = (int)((0.5 + 0.5 x random) x 40 x (power ratio)^0.7 x
    ///    striker advantage), power ratio 1 for identical troops;
    ///  * MapEventSide.ApplySimulationDamageToSelectedTroop: a regular troop is knocked out iff RandomInt(max hit
    ///    points) &lt; damage.
    /// Morale, perks, heroes and pursuit rounds are left out (the same for both sides here).
    /// </summary>
    internal sealed class AutoResolveMirror
    {
        internal const int MaxHitPoints = 100;

        private readonly Random _random;

        internal AutoResolveMirror(int seed)
        {
            _random = new Random(seed);
        }

        /// <summary>
        /// The game's own tick formula for a siege assault (DefaultCombatSimulationModel.GetSimulationTicksForBattleRound):
        /// the wall-and-engine branch for a town with more than 100 defenders (a castle: 30), the field formula below.
        /// </summary>
        internal static (int defenderRounds, int attackerRounds) VanillaSiegeTicks(int defenders, int attackers, float settlementAdvantage,
            bool isTown)
        {
            if ((isTown && defenders > 100) || (!isTown && defenders > 30))
            {
                var advantage = settlementAdvantage * 0.7f;
                var att = SiegeBalance.GameRound(1.5f + SiegeBalance.GamePow(defenders, 0.3f)) * 2;
                var def = SiegeBalance.GameRound(0.5f + Math.Max(1f + SiegeBalance.GamePow(defenders, 0.3f) * advantage,
                    (float)((defenders + 1) / (attackers + 1)))) * 2;
                return (def, att);
            }

            return SiegeBalance.SimulationTicks(defenders, attackers, 1, false, SiegeBalance.SideNone);
        }

        /// <summary>One battle; true if the attackers win.</summary>
        internal bool AttackersWin(int defenders, int attackers, Func<int, int, (int defenderRounds, int attackerRounds)> ticks,
            float attackerAdvantage, double damageDivisorOnDefenders)
        {
            var d = defenders;
            var a = attackers;
            for (var round = 0; round < 100000 && d > 0 && a > 0; round++)
            {
                var (defTicks, attTicks) = ticks(d, a);
                while (defTicks + attTicks > 0 && d > 0 && a > 0)
                {
                    var attackerChance = attTicks / (float)(attTicks + defTicks);
                    if (_random.NextDouble() < attackerChance)
                    {
                        attTicks--;
                        if (KnocksOut(attackerAdvantage, damageDivisorOnDefenders)) d--;
                    }
                    else
                    {
                        defTicks--;
                        if (KnocksOut(1f, 1)) a--;
                    }
                }
            }

            return d <= 0 && a > 0;
        }

        private bool KnocksOut(float strikerAdvantage, double divisor)
        {
            var vanilla = (int)((0.5f + 0.5f * (float)_random.NextDouble()) * 40f * strikerAdvantage);
            var damage = (int)SiegeBalance.HitDamage(vanilla, 1, divisor);
            return _random.Next(MaxHitPoints) < damage;
        }

        /// <summary>Attackers' share of wins over <paramref name="runs"/> battles with this mod's siege rules.</summary>
        internal static double ModWinRate(int defenders, int attackers, double ratio, int runs, int seed)
        {
            var mirror = new AutoResolveMirror(seed);
            var wins = 0;
            for (var i = 0; i < runs; i++)
            {
                // The game's -10 % attacker advantage is cancelled; every hit on a defender is divided by the ratio.
                if (mirror.AttackersWin(defenders, attackers,
                        (d, a) => SiegeBalance.SimulationTicks(d, a, ratio, false, SiegeBalance.SideNone), 1f, ratio)) wins++;
            }

            return (double)wins / runs;
        }

        /// <summary>Attackers' share of wins with the game's own siege rules (siege formula, -10 % attacker advantage).</summary>
        internal static double VanillaWinRate(int defenders, int attackers, float settlementAdvantage, bool isTown, int runs, int seed)
        {
            var mirror = new AutoResolveMirror(seed);
            var wins = 0;
            for (var i = 0; i < runs; i++)
            {
                if (mirror.AttackersWin(defenders, attackers, (d, a) => VanillaSiegeTicks(d, a, settlementAdvantage, isTown), 0.9f, 1)) wins++;
            }

            return (double)wins / runs;
        }
    }
}
