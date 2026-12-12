using ScarcityAndSteel.Core.Cavalry;
using Xunit;

namespace ScarcityAndSteel.Tests.Cavalry
{
    public class HorseDamageTests
    {
        private const float Polearm = 6f;
        private const float Missile = 3.5f;
        private const float Javelin = 6f;

        [Theory]
        // isMissile, isArrowOrBolt, isPolearm, isThrust, isPierce, isPassive, expected
        [InlineData(true, true, false, false, true, false, HorseHitKind.ArrowOrBolt)] // arrow or bolt
        [InlineData(true, false, false, false, true, false, HorseHitKind.Other)] // javelin, throwing axe, stone
        [InlineData(false, false, true, true, true, false, HorseHitKind.PolearmPoint)] // spear or pike thrust
        [InlineData(false, false, true, false, false, true, HorseHitKind.PolearmPoint)] // couched lance, braced spear
        [InlineData(false, false, true, false, true, false, HorseHitKind.PolearmPoint)] // pierce damage from a polearm
        [InlineData(false, false, true, false, false, false, HorseHitKind.Other)] // polearm swing (cut or blunt)
        [InlineData(false, false, false, true, true, false, HorseHitKind.Other)] // sword thrust
        public void Classifies_hits(bool isMissile, bool isArrowOrBolt, bool isPolearm, bool isThrust, bool isPierce, bool isPassive,
            HorseHitKind expected)
        {
            Assert.Equal(expected, HorseDamage.Classify(isMissile, isArrowOrBolt, isPolearm, isThrust, isPierce, isPassive));
        }

        [Theory]
        // isMissile, isArrowOrBolt, isJavelin, isPolearm, isThrust, isPierce, isPassive, expected
        [InlineData(true, false, true, false, false, true, false, HorseHitKind.Javelin)] // thrown javelin or throwing spear
        [InlineData(true, false, false, false, false, false, false, HorseHitKind.Other)] // throwing axe, knife or stone
        [InlineData(true, true, false, false, false, true, false, HorseHitKind.ArrowOrBolt)] // arrow or bolt
        [InlineData(false, false, false, true, true, true, false, HorseHitKind.PolearmPoint)] // a javelin thrust in melee is a polearm
        [InlineData(false, false, true, false, false, false, false, HorseHitKind.Other)] // "javelin" outside a missile: not a throw
        public void Classifies_javelins(bool isMissile, bool isArrowOrBolt, bool isJavelin, bool isPolearm, bool isThrust, bool isPierce,
            bool isPassive, HorseHitKind expected)
        {
            Assert.Equal(expected, HorseDamage.Classify(isMissile, isArrowOrBolt, isJavelin, isPolearm, isThrust, isPierce, isPassive));
        }

        [Fact]
        public void Javelins_use_their_own_multiplier_on_horses_only()
        {
            Assert.Equal(6f, HorseDamage.Multiplier(true, HorseHitKind.Javelin, Polearm, Missile, Javelin));
            Assert.Equal(2f, HorseDamage.Multiplier(true, HorseHitKind.Javelin, Polearm, Missile, 2f));
            Assert.Equal(0f, HorseDamage.Multiplier(true, HorseHitKind.Javelin, Polearm, Missile, -1f));
            Assert.Equal(1f, HorseDamage.Multiplier(false, HorseHitKind.Javelin, Polearm, Missile, Javelin));
            // The four-argument form (older callers) leaves javelins alone.
            Assert.Equal(1f, HorseDamage.Multiplier(true, HorseHitKind.Javelin, Polearm, Missile));
            Assert.Equal(6f, HorseDamage.Multiplier(true, HorseHitKind.PolearmPoint, Polearm, Missile, Javelin));
            Assert.Equal(3.5f, HorseDamage.Multiplier(true, HorseHitKind.ArrowOrBolt, Polearm, Missile, Javelin));
        }

        [Fact]
        public void Spec_multipliers_apply_to_horses_only()
        {
            Assert.Equal(6f, HorseDamage.Multiplier(true, HorseHitKind.PolearmPoint, Polearm, Missile));
            Assert.Equal(3.5f, HorseDamage.Multiplier(true, HorseHitKind.ArrowOrBolt, Polearm, Missile));
            Assert.Equal(1f, HorseDamage.Multiplier(true, HorseHitKind.Other, Polearm, Missile));
            Assert.Equal(1f, HorseDamage.Multiplier(false, HorseHitKind.PolearmPoint, Polearm, Missile));
            Assert.Equal(1f, HorseDamage.Multiplier(false, HorseHitKind.ArrowOrBolt, Polearm, Missile));
        }

        [Fact]
        public void Negative_multipliers_are_treated_as_zero()
        {
            Assert.Equal(0f, HorseDamage.Multiplier(true, HorseHitKind.PolearmPoint, -2f, Missile));
            Assert.Equal(0f, HorseDamage.Multiplier(true, HorseHitKind.ArrowOrBolt, Polearm, -1f));
        }
    }
}
