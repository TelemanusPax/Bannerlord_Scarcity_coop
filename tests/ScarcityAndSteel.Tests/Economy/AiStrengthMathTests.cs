using ScarcityAndSteel.Core.Economy;
using Xunit;

namespace ScarcityAndSteel.Tests.Economy
{
    public class AiStrengthMathTests
    {
        // A tier-5 clan leader with 30 steward/perk bonus: mod limit 20 + 1371 + 30 = 1421, vanilla 20 + 125 + 30 = 175.
        private const int Tier5Limit = 1421;
        private const int Tier5Extra = 1371 - 125;

        [Fact]
        public void Vanilla_limit_removes_only_the_mod_extra()
        {
            Assert.True(AiStrengthMath.TryVanillaLimit(Tier5Limit, Tier5Extra, out var vanilla));
            Assert.Equal(175, vanilla);
        }

        [Theory]
        [InlineData(300, 0)]     // the mod adds nothing (feature off, tier 0, campaign being created)
        [InlineData(300, -10)]   // a smaller-than-vanilla curve: keep the game's value
        [InlineData(300, 295)]   // implausible: stale cached limit after a tier change
        [InlineData(0, 50)]
        public void Implausible_readings_keep_the_game_value(int limit, int extra)
        {
            Assert.False(AiStrengthMath.TryVanillaLimit(limit, extra, out var vanilla));
            Assert.Equal(limit, vanilla);
        }

        [Fact]
        public void A_normal_lord_party_reads_as_nearly_full_again()
        {
            AiStrengthMath.TryVanillaLimit(Tier5Limit, Tier5Extra, out var vanilla);
            var judged = AiStrengthMath.JudgedRatio(150, vanilla);
            var raw = 150f / Tier5Limit;
            Assert.InRange(raw, 0.10f, 0.11f);          // what the game would see: far below any army threshold
            Assert.InRange(judged, 0.85f, 0.86f);       // what the lord now judges: ready to campaign
        }

        [Fact]
        public void Judged_ratio_can_exceed_one_for_lords_above_vanilla_size()
        {
            Assert.Equal(2f, AiStrengthMath.JudgedRatio(350, 175));
            Assert.Equal(0f, AiStrengthMath.JudgedRatio(-5, 175));
            Assert.Equal(0f, AiStrengthMath.JudgedRatio(100, 0));
        }

        [Fact]
        public void Garrison_need_matches_the_vanilla_formula()
        {
            // min(11, r^1.5) - 1 with r = limit / members
            Assert.Equal(0.0, AiStrengthMath.GarrisonNeed(100, 100), 6);
            Assert.Equal(System.Math.Pow(2.0, 1.5) - 1, AiStrengthMath.GarrisonNeed(200, 100), 6);
            Assert.Equal(10.0, AiStrengthMath.GarrisonNeed(1421, 150), 6);   // capped at 11 - 1
            Assert.Equal(10.0, AiStrengthMath.GarrisonNeed(175, 0), 6);      // empty party: vanilla divides by zero -> cap
            Assert.True(AiStrengthMath.GarrisonNeed(100, 200) < 0);         // above the limit: no take
        }

        [Fact]
        public void Full_lords_stop_draining_garrisons_but_beaten_lords_still_rebuild()
        {
            // 150 of 175 vanilla: vanilla would take almost nothing; the 1421 limit would take ten times the base.
            var full = AiStrengthMath.GarrisonTakeScale(Tier5Limit, 175, 150);
            Assert.InRange(full, 0.02, 0.03);

            // 40 of 175 after a defeat: a real share of the take remains.
            var beaten = AiStrengthMath.GarrisonTakeScale(Tier5Limit, 175, 40);
            Assert.InRange(beaten, 0.7, 0.9);

            // At or above vanilla size: nothing.
            Assert.Equal(0.0, AiStrengthMath.GarrisonTakeScale(Tier5Limit, 175, 175));
            Assert.Equal(0.0, AiStrengthMath.GarrisonTakeScale(Tier5Limit, 175, 400));
        }

        [Theory]
        [InlineData(1421, 175, 0)]      // empty party: unchanged
        [InlineData(300, 300, 50)]      // no extra: unchanged
        [InlineData(175, 1421, 50)]     // nonsense order: unchanged
        public void Scale_is_neutral_when_there_is_nothing_to_correct(int limit, int vanilla, int members)
        {
            Assert.Equal(1.0, AiStrengthMath.GarrisonTakeScale(limit, vanilla, members));
        }

        [Fact]
        public void Scale_never_exceeds_one_and_shrinks_as_the_party_fills()
        {
            var previous = double.MaxValue;
            for (var members = 1; members <= 175; members++)
            {
                var scale = AiStrengthMath.GarrisonTakeScale(Tier5Limit, 175, members);
                Assert.InRange(scale, 0.0, 1.0);
                Assert.True(scale <= previous + 1e-9);
                previous = scale;
            }
        }
    }
}
