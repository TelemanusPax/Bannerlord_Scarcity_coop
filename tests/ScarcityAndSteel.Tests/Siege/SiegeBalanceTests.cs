using System.Linq;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Siege;
using Xunit;

namespace ScarcityAndSteel.Tests.Siege
{
    /// <summary>Battle multipliers, the AI's assault rule and the siege settings.</summary>
    public class SiegeBalanceTests
    {
        [Theory]
        [InlineData(100f, 2.0, 200f)]
        [InlineData(100f, 1.5, 150f)]
        [InlineData(100f, 1.0, 100f)]
        [InlineData(100f, 0.5, 100f)] // below 1 counts as 1: defenders are never weakened
        [InlineData(100f, double.NaN, 100f)]
        [InlineData(0f, 2.0, 0f)]
        public void Defender_health_is_multiplied(float health, double mult, float expected)
        {
            Assert.Equal(expected, SiegeBalance.ScaledHealth(health, mult), 3);
        }

        [Fact]
        public void Defender_damage_is_multiplied_and_a_defending_hero_takes_less()
        {
            Assert.Equal(60f, SiegeBalance.DamageDealtByDefender(30f, 2), 3);
            Assert.Equal(15f, SiegeBalance.DamageTakenByDefenderHero(30f, 2), 3);
            Assert.Equal(30f, SiegeBalance.DamageDealtByDefender(30f, 0.8), 3);
            Assert.Equal(30f, SiegeBalance.DamageTakenByDefenderHero(30f, double.PositiveInfinity), 3);
            Assert.Equal(0f, SiegeBalance.DamageDealtByDefender(0f, 2), 3);
        }

        [Fact]
        public void A_hero_with_divided_damage_lasts_as_long_as_a_troop_with_multiplied_health()
        {
            // 120 hit points, hits of 30: a troop with 2x health and a hero taking half damage both fall to the 8th hit.
            var troopHealth = SiegeBalance.ScaledHealth(120f, 2);
            var heroHealth = 120f;
            int troopHits = 0, heroHits = 0;
            while (troopHealth > 0) { troopHealth -= 30f; troopHits++; }
            while (heroHealth > 0) { heroHealth -= SiegeBalance.DamageTakenByDefenderHero(30f, 2); heroHits++; }
            Assert.Equal(8, troopHits);
            Assert.Equal(troopHits, heroHits);
        }

        [Theory]
        [InlineData(300.0, 100.0, 2.0, true, true, true)]
        [InlineData(199.0, 100.0, 2.0, true, true, false)] // not strong enough
        [InlineData(200.0, 100.0, 2.0, true, true, true)] // exactly the ratio
        [InlineData(500.0, 100.0, 2.0, true, false, false)] // strong, but no ram, tower or breach
        [InlineData(500.0, 100.0, 2.0, false, false, true)] // engines not required
        [InlineData(10.0, 0.0, 2.0, true, false, true)] // nobody defends: always
        [InlineData(150.0, 100.0, double.NaN, false, false, true)] // broken ratio: no strength rule
        public void The_AI_assaults_only_with_enough_strength_and_an_engine(double attackers, double defenders, double ratio,
            bool requireEngine, bool hasEngine, bool expected)
        {
            Assert.Equal(expected, SiegeBalance.AssaultAllowed(attackers, defenders, ratio, requireEngine, hasEngine));
        }

        [Theory]
        [InlineData(K.SiegeDefenderHealthMult, 1.25)]
        [InlineData(K.SiegeDefenderDamageMult, 1.1)]
        [InlineData(K.SiegeAutoResolveRatio, 2.0)]
        [InlineData(K.SiegeAiAssaultRatio, 2.0)]
        [InlineData(K.SiegeDefence, 1.0)]
        [InlineData(K.SiegeDefenceNotify, 1.0)]
        [InlineData(K.SiegeAutoResolve, 1.0)]
        [InlineData(K.SiegeAi, 1.0)]
        [InlineData(K.SiegeAiRequireEngine, 1.0)]
        public void Siege_settings_have_the_agreed_defaults(string key, double expected)
        {
            Assert.Equal(expected, SettingsValues.Defaults().Get(key), 6);
        }

        [Fact]
        public void Siege_settings_live_in_the_sieges_area_under_siege_keys()
        {
            var siege = SettingsCatalog.All.Where(d => d.Area == SettingsCatalog.AreaNames.Siege).ToList();
            Assert.Equal(14, siege.Count);
            Assert.All(siege, d => Assert.StartsWith("siege.", d.Key));
            Assert.Contains(siege, d => d.Key == K.SiegeDefence && d.Kind == SettingKind.Bool);
        }
    }
}
