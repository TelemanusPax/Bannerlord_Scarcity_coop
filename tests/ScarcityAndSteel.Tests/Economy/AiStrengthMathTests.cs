using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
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
        [InlineData(150, 0, 80, 150)]    // only men: the world's own limit
        [InlineData(150, 40, 60, 110)]   // a few heavy troops, all fit: what that world itself reads (150 less 40 places)
        [InlineData(150, 70, 80, 80)]    // exactly full either way
        [InlineData(150, 300, 150, 50)]  // 150 elves of 3 places each where 50 fit: three times full
        [InlineData(45, 400, 20, 2)]     // a handful of mûmakil
        [InlineData(45, 4000, 10, 1)]    // never below one man
        [InlineData(150, -20, 80, 150)]  // the limit rose since it was asked
        [InlineData(150, 40, 0, 150)]
        [InlineData(0, 40, 60, 0)]
        public void A_limit_by_places_reads_like_the_world_below(int withoutMod, int extraPlaces, int members, int expected)
        {
            Assert.Equal(expected, AiStrengthMath.LimitByPlaces(withoutMod, extraPlaces, members));
        }

        [Fact]
        public void An_orc_king_is_as_full_as_his_own_world_says()
        {
            // Tier 6 in a realm with +10 % men: 170 + 30 by skills, times 1.1 = 220 alone; 3250 + 30 times 1.1 = 3608 with the mod.
            // Subtracting the mod's 3,080 men of clan tiers would leave 528, and 200 orcs would feel like a third of a party.
            const int members = 200;
            var limit = AiStrengthMath.LimitByPlaces(220, 0, members);
            Assert.Equal(220, limit);
            Assert.True(AiStrengthMath.JudgedRatio(members, limit) > 0.9f);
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

        [Fact]
        public void Template_recruiting_judges_a_lords_fill_against_the_vanilla_limit()
        {
            // Tier-5 AI lord: limit 1,421, of which 1,246 is the mod's extra; vanilla limit 175; 150 men.
            var defaults = SettingsValues.Defaults();
            var warFree = defaults.Get(K.ArmyTemplatesWarFreeFill);
            var peaceFree = defaults.Get(K.ArmyTemplatesPeaceFreeFill);
            Assert.True(AiStrengthMath.TryVanillaLimit(1421, 1246, out var vanilla));

            // Against the large limit the lord reads 11% full and takes anything; against vanilla it is 86% full and
            // follows its template (prefer at war, strictly in peace).
            Assert.Equal(RecruitMode.Free, RecruitPreference.ModeFor(AiStrengthMath.JudgedRatio(150, 1421), true, warFree, peaceFree));
            Assert.Equal(RecruitMode.Prefer, RecruitPreference.ModeFor(AiStrengthMath.JudgedRatio(150, vanilla), true, warFree, peaceFree));
            Assert.Equal(RecruitMode.Strict, RecruitPreference.ModeFor(AiStrengthMath.JudgedRatio(150, vanilla), false, warFree, peaceFree));

            // A beaten lord (30 men) still takes anything at war.
            Assert.Equal(RecruitMode.Free, RecruitPreference.ModeFor(AiStrengthMath.JudgedRatio(30, vanilla), true, warFree, peaceFree));
        }
    }
}
