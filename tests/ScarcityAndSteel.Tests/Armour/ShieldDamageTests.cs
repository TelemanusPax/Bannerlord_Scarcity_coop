using ScarcityAndSteel.Core.Armour;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Armour
{
    public class ShieldDamageTests
    {
        [Fact]
        public void Javelins_and_throwing_axes_use_their_multipliers()
        {
            var d = SettingsValues.Defaults();
            Assert.True(d.GetBool(K.ArmourShieldDamage));
            var javelin = (float)d.Get(K.ArmourShieldDamageJavelinMult);
            var axe = (float)d.Get(K.ArmourShieldDamageAxeMult);
            Assert.True(javelin > 1f && axe > 1f);
            Assert.Equal(javelin, ShieldDamage.Multiplier(HeavyThrowable.Javelin, javelin, axe));
            Assert.Equal(axe, ShieldDamage.Multiplier(HeavyThrowable.ThrowingAxe, javelin, axe));
            Assert.Equal(3f, ShieldDamage.Multiplier(HeavyThrowable.ThrowingAxe, 2f, 3f));
        }

        [Fact]
        public void Everything_else_is_unchanged()
        {
            Assert.Equal(1f, ShieldDamage.Multiplier(HeavyThrowable.None, 2.5f, 2.5f));
        }

        [Theory]
        [InlineData(-1f)]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        public void Invalid_multipliers_change_nothing(float mult)
        {
            Assert.Equal(1f, ShieldDamage.Multiplier(HeavyThrowable.Javelin, mult, mult));
            Assert.Equal(1f, ShieldDamage.Multiplier(HeavyThrowable.ThrowingAxe, mult, mult));
        }
    }
}
