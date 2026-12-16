using System;
using ScarcityAndSteel.Core.Siege;
using Xunit;

namespace ScarcityAndSteel.Tests.Siege
{
    /// <summary>Auto-resolve of siege assaults: the tick formula, the hit rules and a Monte-Carlo copy of the game's loop.</summary>
    public class SiegeAutoResolveTests
    {
        [Theory]
        [InlineData(50, 80, 1.0, 10, 14)] // ratio 1 is the game's field formula: round(min(2a, d^0.6)), round(min(2d, a^0.6))
        [InlineData(50, 80, 2.0, 16, 14)] // 100 effective defenders: 100^0.6 = 15.8
        [InlineData(4, 20, 1.0, 1, 6)] // small battle (10 or fewer): max(round(min(3a, 0.3d)), 1), max(round(min(3d, 0.3a)), 1)
        [InlineData(4, 20, 2.0, 2, 6)] // 8 effective defenders: still the small-battle formula
        [InlineData(6, 20, 2.0, 4, 6)] // 12 effective defenders: field formula, 12^0.6 = 4.4 and 20^0.6 = 6.0
        public void Ticks_are_the_field_formula_with_ratio_times_the_defenders(int defenders, int attackers, double ratio, int expectedDefender,
            int expectedAttacker)
        {
            var (def, att) = SiegeBalance.SimulationTicks(defenders, attackers, ratio, false, SiegeBalance.SideNone);
            Assert.Equal(expectedDefender, def);
            Assert.Equal(expectedAttacker, att);
        }

        [Fact]
        public void Ticks_respect_retreat_and_invulnerability()
        {
            Assert.Equal((16, 0), SiegeBalance.SimulationTicks(50, 80, 2, false, SiegeBalance.SideAttacker));
            Assert.Equal((0, 14), SiegeBalance.SimulationTicks(50, 80, 2, false, SiegeBalance.SideDefender));
            Assert.Equal((0, 0), SiegeBalance.SimulationTicks(50, 80, 2, true, SiegeBalance.SideNone));
        }

        [Theory]
        [InlineData(2.0)]
        [InlineData(1.5)]
        [InlineData(3.0)]
        public void At_the_ratio_both_sides_get_the_same_ticks(double ratio)
        {
            for (var d = 1; d <= 400; d++)
            {
                var a = (int)Math.Round(d * ratio);
                if (Math.Abs(a - d * ratio) > 1e-9) continue; // only exact multiples are symmetric
                var (def, att) = SiegeBalance.SimulationTicks(d, a, ratio, false, SiegeBalance.SideNone);
                Assert.Equal(def, att);
            }
        }

        [Theory]
        [InlineData(30.0f, 1.0, 1.0, 30.0f)] // not a defender: unchanged
        [InlineData(25.0f, 1.0, 2.0, 12.0f)] // 12.5 rounds to even
        [InlineData(27.0f, 1.0, 2.0, 14.0f)] // 13.5 rounds to even
        [InlineData(30.7f, 1.0, 2.0, 15.0f)] // the game truncates first: 30 / 2
        [InlineData(1.0f, 1.0, 2.0, 0.0f)]
        [InlineData(20.0f, 1.5, 1.0, 30.0f)] // troop-type factor only
        [InlineData(20.0f, 1.5, 2.0, 15.0f)]
        [InlineData(0.0f, 1.0, 2.0, 0.0f)]
        [InlineData(20.0f, double.NaN, 2.0, 10.0f)] // a broken factor counts as 1
        public void Hit_damage_is_divided_by_the_ratio_for_defenders(float vanilla, double factor, double divisor, float expected)
        {
            Assert.Equal(expected, SiegeBalance.HitDamage(vanilla, factor, divisor), 3);
        }

        [Fact]
        public void Troop_type_modifiers_become_the_same_for_both_sides()
        {
            // Defending archer (+0.3) shooting attacking infantry: brought down to the shared +0.05.
            Assert.Equal(Math.Pow(1.05 / 1.3, 0.7), SiegeBalance.ContextFactor(0, 0.3, 0.05, 0, 0, 0), 9);
            // Infantry on both sides: no change.
            Assert.Equal(1.0, SiegeBalance.ContextFactor(0.1, 0, 0, 0.2, 0, 0), 9);

            // For the same troop type on both sides only the leaders' difference is left in the corrected power ratio.
            var shared = SiegeBalance.SharedContext(-0.2, 0.3);
            foreach (var leaders in new[] { (0.0, 0.0), (0.15, 0.05), (0.3, 0.0) })
            {
                var vanilla = Math.Pow((1 + leaders.Item1 + 0.3) / (1 + leaders.Item2 - 0.2), 0.7); // defender archer strikes attacker archer
                var corrected = vanilla * SiegeBalance.ContextFactor(leaders.Item1, 0.3, shared, leaders.Item2, -0.2, shared);
                var expected = Math.Pow((1 + leaders.Item1 + shared) / (1 + leaders.Item2 + shared), 0.7);
                Assert.Equal(expected, corrected, 9);
            }

            Assert.Equal(1.0, SiegeBalance.ContextFactor(-2, 0, 0, 0, 0, 0), 9); // non-positive power: left alone
        }

        [Fact]
        public void The_correction_follows_the_worlds_own_exponent()
        {
            // TAOM counts quality with 0.5 where the game counts with 0.7; the correction has to undo that same number.
            var vanilla = Math.Pow(1.3 / 0.8, 0.5);
            var corrected = vanilla * SiegeBalance.ContextFactor(0, 0.3, 0.05, 0, -0.2, 0.05, 0.5);
            Assert.Equal(1.0, corrected, 9);
        }

        [Theory]
        [InlineData(20, 2.0)] // castle-sized
        [InlineData(60, 2.0)]
        [InlineData(200, 2.0)] // town-sized: the game would use its wall formula here
        [InlineData(100, 1.5)]
        [InlineData(40, 3.0)]
        public void Equal_troops_at_the_ratio_are_an_even_match(int defenders, double ratio)
        {
            var attackers = (int)Math.Round(defenders * ratio);
            var rate = AutoResolveMirror.ModWinRate(defenders, attackers, ratio, 1000, 7919 * defenders + (int)(ratio * 100));
            Assert.InRange(rate, 0.40, 0.60);
        }

        [Fact]
        public void Fewer_attackers_than_the_ratio_lose_and_more_win()
        {
            Assert.InRange(AutoResolveMirror.ModWinRate(100, 160, 2.0, 400, 11), 0.0, 0.10);
            Assert.InRange(AutoResolveMirror.ModWinRate(100, 250, 2.0, 400, 12), 0.90, 1.0);
        }

        [Fact]
        public void The_games_own_siege_rules_hang_on_the_walls_not_on_a_ratio()
        {
            // Same armies (150 defenders, 300 attackers): the outcome flips with the settlement advantage (walls, engines).
            var weakWalls = AutoResolveMirror.VanillaWinRate(150, 300, 1.2f, true, 300, 21);
            var strongWalls = AutoResolveMirror.VanillaWinRate(150, 300, 7f, true, 300, 22);
            // (A copy run at 500 battles gave 100 % at 1.2 and 24 % at 7; small castles use the field formula, where
            // 2:1 attackers win every time.)
            Assert.True(weakWalls > 0.9, "weak walls: " + weakWalls);
            Assert.True(strongWalls < 0.45, "strong walls: " + strongWalls);

            // With this mod's rules the same armies are an even match whatever the walls.
            Assert.InRange(AutoResolveMirror.ModWinRate(150, 300, 2.0, 600, 23), 0.40, 0.60);
        }
    }
}
