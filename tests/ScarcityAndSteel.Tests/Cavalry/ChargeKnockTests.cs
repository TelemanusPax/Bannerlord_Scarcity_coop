using System;
using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class ChargeKnockTests
    {
        // Default settings: push angle 60°, strength 1.5, reference rider 450 kg at 8 m/s, gain 40°, max 85°, momentum 1.
        private static KnockTuning Defaults(bool weight = true) => new KnockTuning
        {
            PushAngleDeg = 60f,
            Strength = 1.5f,
            WeightAndSpeed = weight,
            RefWeightKg = 450f,
            RefSpeed = 8f,
            AngleGainDeg = 40f,
            MaxAngleDeg = 85f,
            KnockdownMomentum = 1f,
        };

        // The game's knockdown resistance on foot is 0.4 + 0.001 × athletics; a horse charge's penetration is 0.4.
        private const float Penetration = 0.4f;
        private static float Resistance(int athletics) => 0.4f + 0.001f * athletics;

        private static float Dot(float degreesOffAxis) => (float)Math.Cos(degreesOffAxis * Math.PI / 180.0);

        [Fact]
        public void Vanilla_push_angle_matches_the_game_threshold()
        {
            Assert.Equal(45.57f, ChargeKnock.VanillaPushAngleDeg, 2);
            Assert.True(ChargeKnock.PushesBack(0.7001f, ChargeKnock.VanillaPushAngleDeg));
            Assert.False(ChargeKnock.PushesBack(0.6999f, ChargeKnock.VanillaPushAngleDeg));
        }

        [Fact]
        public void Contact_dot_is_the_game_measure()
        {
            Assert.Equal(1f, ChargeKnock.ContactDot(new V2(1f, 0f), V2.Zero, new V2(1f, 0f)), 5);
            Assert.Equal(0f, ChargeKnock.ContactDot(new V2(1f, 0f), V2.Zero, new V2(0f, 1f)), 5);
            Assert.Equal(0f, ChargeKnock.ContactDot(new V2(1f, 0f), V2.Zero, new V2(-1f, 0f)));
            Assert.Equal(Dot(45f), ChargeKnock.ContactDot(new V2(1f, 1f), V2.Zero, new V2(1f, 0f)), 4);
        }

        [Fact]
        public void Wider_push_angle_pushes_glancing_hits_the_game_would_not()
        {
            var glancing = Dot(50f);
            Assert.False(ChargeKnock.PushesBack(glancing, ChargeKnock.VanillaPushAngleDeg));
            Assert.True(ChargeKnock.PushesBack(glancing, 60f));
            Assert.False(ChargeKnock.PushesBack(Dot(65f), 60f));
            Assert.False(ChargeKnock.PushesBack(0f, 89f));
        }

        [Fact]
        public void Push_angle_widens_only_for_riders_above_the_reference_momentum()
        {
            var t = Defaults();
            Assert.Equal(60f, ChargeKnock.PushAngleDeg(in t, 0.5f));
            Assert.Equal(60f, ChargeKnock.PushAngleDeg(in t, 1f));
            Assert.Equal(80f, ChargeKnock.PushAngleDeg(in t, 1.5f), 4);
            Assert.Equal(85f, ChargeKnock.PushAngleDeg(in t, 3f), 4);

            var off = Defaults(weight: false);
            Assert.Equal(60f, ChargeKnock.PushAngleDeg(in off, 3f));
        }

        [Fact]
        public void Push_angle_never_reaches_ninety_degrees()
        {
            var t = Defaults();
            t.PushAngleDeg = 120f;
            t.MaxAngleDeg = 120f;
            Assert.Equal(ChargeKnock.MaxPushAngleDeg, ChargeKnock.PushAngleDeg(in t, 2f));
        }

        [Fact]
        public void Heavy_knight_pushes_men_aside_even_with_glancing_hits()
        {
            var t = Defaults();
            var heavy = ChargeKnock.MomentumRatio(730f, 9f, t.RefWeightKg, t.RefSpeed);
            var medium = ChargeKnock.MomentumRatio(450f, 8f, t.RefWeightKg, t.RefSpeed);
            var glancing = Dot(75f);
            Assert.True(ChargeKnock.PushesBack(glancing, ChargeKnock.PushAngleDeg(in t, heavy)));
            Assert.False(ChargeKnock.PushesBack(glancing, ChargeKnock.PushAngleDeg(in t, medium)));
        }

        [Fact]
        public void Momentum_ratio_is_relative_to_the_reference_rider()
        {
            Assert.Equal(1f, ChargeKnock.MomentumRatio(450f, 8f, 450f, 8f), 5);
            Assert.Equal(2f, ChargeKnock.MomentumRatio(900f, 8f, 450f, 8f), 5);
            Assert.Equal(0.5f, ChargeKnock.MomentumRatio(450f, 4f, 450f, 8f), 5);
            Assert.Equal(1f, ChargeKnock.MomentumRatio(900f, 8f, 0f, 8f));
            Assert.Equal(0f, ChargeKnock.MomentumRatio(-5f, 8f, 450f, 8f));
        }

        [Theory]
        [InlineData(30f, 100f, 0.5f, 0.4f, true)] // 30 >= 100 × 0.1
        [InlineData(9f, 100f, 0.5f, 0.4f, false)] // 9 < 10
        [InlineData(0f, 100f, 0.3f, 0.4f, true)] // penetration beats resistance: always
        public void Damage_test_at_strength_one_is_the_game_rule(float damage, float health, float resistance, float penetration, bool expected)
        {
            Assert.Equal(expected, ChargeKnock.KnocksDownByDamage(damage, health, resistance, penetration, 1f));
        }

        [Fact]
        public void Strength_scales_the_damage_test()
        {
            Assert.False(ChargeKnock.KnocksDownByDamage(7f, 100f, 0.5f, 0.4f, 1f));
            Assert.True(ChargeKnock.KnocksDownByDamage(7f, 100f, 0.5f, 0.4f, 1.5f));
        }

        // Calibration of weight and speed for a typical infantryman (athletics 150) hit head-on.
        [Theory]
        [InlineData(450f, 8f, true)] // reference rider at a gallop
        [InlineData(450f, 6f, false)] // reference rider slowed down
        [InlineData(730f, 5f, true)] // heavy knight bowls men over even when slowed
        [InlineData(350f, 10f, true)] // fast light rider
        [InlineData(350f, 7f, false)] // light rider whose weight alone would not do it
        public void Weight_and_speed_knockdown_calibration(float weightKg, float speed, bool expected)
        {
            var t = Defaults();
            var momentum = ChargeKnock.MomentumRatio(weightKg, speed, t.RefWeightKg, t.RefSpeed);
            var knocked = ChargeKnock.KnocksDownByMomentum(momentum, 1f, t.Strength, t.KnockdownMomentum, Resistance(150), Penetration);
            Assert.Equal(expected, knocked);
        }

        [Fact]
        public void Veterans_need_more_than_recruits()
        {
            var t = Defaults();
            var momentum = ChargeKnock.MomentumRatio(450f, 7f, t.RefWeightKg, t.RefSpeed);
            Assert.True(ChargeKnock.KnocksDownByMomentum(momentum, 1f, t.Strength, t.KnockdownMomentum, Resistance(50), Penetration));
            Assert.False(ChargeKnock.KnocksDownByMomentum(momentum, 1f, t.Strength, t.KnockdownMomentum, Resistance(350), Penetration));
        }

        [Fact]
        public void Squareness_matters_and_a_miss_never_knocks_down()
        {
            var t = Defaults();
            var momentum = ChargeKnock.MomentumRatio(450f, 8f, t.RefWeightKg, t.RefSpeed);
            Assert.True(ChargeKnock.KnocksDownByMomentum(momentum, 1f, t.Strength, t.KnockdownMomentum, Resistance(150), Penetration));
            Assert.False(ChargeKnock.KnocksDownByMomentum(momentum, Dot(60f), t.Strength, t.KnockdownMomentum, Resistance(150), Penetration));
            Assert.False(ChargeKnock.KnocksDownByMomentum(0f, 1f, t.Strength, 0f, Resistance(150), Penetration));
        }
    }
}
