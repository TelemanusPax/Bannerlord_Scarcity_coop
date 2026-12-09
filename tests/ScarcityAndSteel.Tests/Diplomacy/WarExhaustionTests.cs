using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Diplomacy
{
    public class WarExhaustionTests
    {
        private static readonly WarTuning Defaults = WarTuning.From(SettingsValues.Defaults());

        private static WarTuning With(string key, double value) => WarTuning.From(SettingsValues.Defaults().With(key, value));

        [Fact]
        public void Defaults_match_the_design()
        {
            Assert.True(Defaults.Exhaustion);
            Assert.Equal(25f, Defaults.TownLost);
            Assert.Equal(10f, Defaults.CastleLost);
            Assert.Equal(1f, Defaults.VillageLooted);
            Assert.Equal(1f, Defaults.Per1000Casualties);
            Assert.Equal(0.5f, Defaults.PerWeek);
            Assert.Equal(10f, Defaults.FortTaken);
            Assert.Equal(5f, Defaults.RecoveryPerWeek);
            Assert.True(Defaults.Claims);
            Assert.Equal(2, Defaults.ClaimsPerWar);
            Assert.Equal(1, Defaults.CounterClaims);
            Assert.Equal(0.5f, Defaults.TributeCutPerClaim);
            Assert.True(Defaults.Reunify);
            Assert.True(Defaults.AiDecisions);
            Assert.Equal(60f, Defaults.PeaceAt);
            Assert.Equal(70f, Defaults.ImperialPeaceAt);
            Assert.Equal(30f, Defaults.ImperialRewarBelow);
            Assert.True(Defaults.Messages);
        }

        [Fact]
        public void Game_stats_split_town_and_castle_sieges()
        {
            // 3 sieges won by the enemy, 2 of them towns; 4 raids; 2,500 own casualties; 1 own siege won; 14 days.
            var s = WarExhaustion.FromGameStats(2500, 1, 3, 2, 4, 14f);
            Assert.Equal(2, s.TownsLost);
            Assert.Equal(1, s.CastlesLost);
            Assert.Equal(4, s.VillagesLooted);
            Assert.Equal(2500, s.Casualties);
            Assert.Equal(1, s.FortificationsTaken);
            Assert.Equal(14f, s.Days);
        }

        [Fact]
        public void Game_stats_never_go_negative()
        {
            var s = WarExhaustion.FromGameStats(-5, -1, 1, 3, -2, float.NaN);
            Assert.Equal(3, s.TownsLost);
            Assert.Equal(0, s.CastlesLost);
            Assert.Equal(0, s.VillagesLooted);
            Assert.Equal(0, s.Casualties);
            Assert.Equal(0, s.FortificationsTaken);
            Assert.Equal(0f, s.Days);
        }

        [Fact]
        public void Towns_dominate_exhaustion()
        {
            var s = new WarStats { TownsLost = 2, CastlesLost = 1, VillagesLooted = 5, Casualties = 3000, Days = 28f };
            // 2*25 + 10 + 5 + 3 + 4 weeks * 0.5 = 70
            Assert.Equal(70f, WarExhaustion.Compute(s, Defaults), 3);
        }

        [Fact]
        public void Taking_towns_and_castles_relieves_exhaustion()
        {
            var lost = new WarStats { TownsLost = 1, Days = 14f };
            var traded = new WarStats { TownsLost = 1, FortificationsTaken = 2, Days = 14f };
            Assert.Equal(26f, WarExhaustion.Compute(lost, Defaults), 3);
            Assert.Equal(6f, WarExhaustion.Compute(traded, Defaults), 3);
        }

        [Fact]
        public void Exhaustion_is_clamped_to_0_and_100()
        {
            Assert.Equal(0f, WarExhaustion.Compute(new WarStats { FortificationsTaken = 5 }, Defaults));
            Assert.Equal(100f, WarExhaustion.Compute(new WarStats { TownsLost = 9 }, Defaults));
        }

        [Fact]
        public void A_long_quiet_war_still_wears_a_kingdom_down()
        {
            // 0.5 a week: a year of war (84 days) alone adds 6.
            Assert.Equal(6f, WarExhaustion.Compute(new WarStats { Days = 84f }, Defaults), 3);
        }

        [Fact]
        public void Switched_off_exhaustion_is_always_zero()
        {
            var off = With(K.WarExhaustion, 0);
            Assert.Equal(0f, WarExhaustion.Compute(new WarStats { TownsLost = 3 }, off));
            Assert.Equal(0f, WarExhaustion.Compute(new WarStats { TownsLost = 3 }, null));
        }

        [Fact]
        public void Weights_follow_the_settings()
        {
            var t = With(K.WarExhaustionTownLost, 40);
            Assert.Equal(40f, WarExhaustion.Compute(new WarStats { TownsLost = 1 }, t), 3);
        }

        [Theory]
        [InlineData(70f, 0f, 70f)]
        [InlineData(70f, 7f, 65f)]
        [InlineData(70f, 56f, 30f)]
        [InlineData(70f, 200f, 0f)]
        [InlineData(0f, 3f, 0f)]
        public void Exhaustion_fades_after_peace(float final, float days, float expected)
        {
            Assert.Equal(expected, WarExhaustion.Residual(final, days, 5f), 3);
        }

        [Fact]
        public void Residual_survives_bad_input()
        {
            Assert.Equal(0f, WarExhaustion.Residual(float.NaN, 3f, 5f));
            Assert.Equal(50f, WarExhaustion.Residual(50f, float.NaN, 5f));
            Assert.Equal(50f, WarExhaustion.Residual(50f, 7f, -5f));
            Assert.Equal(0f, WarExhaustion.Clamp(float.NaN));
        }
    }
}
