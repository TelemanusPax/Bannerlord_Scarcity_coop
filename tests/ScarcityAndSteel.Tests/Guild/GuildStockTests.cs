using ScarcityAndSteel.Core.Guild;
using Xunit;

namespace ScarcityAndSteel.Tests.Guild
{
    public class GuildStockTests
    {
        [Theory]
        [InlineData("vlandia_sword_1_t2", "OneHandedWeapon")]
        [InlineData("aserai_noble_sword_4_t5", "OneHandedWeapon")]
        [InlineData("crown_of_the_empire", "HeadArmor")]
        [InlineData("potted_helm", "HeadArmor")]
        [InlineData("noble_horse_southern", "Horse")]
        [InlineData("camel_saddle", "HorseHarness")]
        [InlineData("default_arrows", "Arrows")]
        [InlineData("standard_of_fury_t1", "Banner")]
        [InlineData("tug_of_the_endless_steppe_t3", "Banner")]
        public void GearIsSold(string id, string type) => Assert.True(GuildStock.IsSold(id, "Name", type, 100, false, true));

        [Theory]
        [InlineData("dummy_sword", "OneHandedWeapon")]
        [InlineData("vlandia_sword_1_t2_blunt", "OneHandedWeapon")]
        [InlineData("tournament_bow", "Bow")]
        [InlineData("torch", "OneHandedWeapon")]
        [InlineData("pot", "Thrown")]
        [InlineData("grapeshot_projectile", "Thrown")]
        [InlineData("mp_sword", "OneHandedWeapon")]
        [InlineData("grain", "Goods")]
        [InlineData("campaign_banner_small", "Banner")]
        [InlineData("dragon_banner_handle", "Banner")]
        public void PlaceholdersPropsAndGoodsAreNot(string id, string type) => Assert.False(GuildStock.IsSold(id, "Name", type, 100, false, true));

        [Fact]
        public void BrokenAndPlayerMadeItemsAreNotSold()
        {
            Assert.False(GuildStock.IsSold("sword", "", "OneHandedWeapon", 100, false, true));
            Assert.False(GuildStock.IsSold("sword", "Sword", "OneHandedWeapon", 0, false, true));
            Assert.False(GuildStock.IsSold("sword", "Sword", "OneHandedWeapon", 100, true, true));
            Assert.False(GuildStock.IsSold("sword", "Sword", "OneHandedWeapon", 100, false, false));
            Assert.False(GuildStock.IsSold(null, "Sword", "OneHandedWeapon", 100, false, true));
        }

        [Fact]
        public void PricesAreAShareOfTheStandardValue()
        {
            Assert.Equal(1000, GuildStock.Price(1000, 100));
            Assert.Equal(250, GuildStock.Price(1000, 25));
            Assert.Equal(1, GuildStock.Price(1, 25));
            Assert.Equal(0, GuildStock.Price(1000, 0));
            Assert.Equal(0, GuildStock.Price(0, 100));
            Assert.True(GuildStock.Price(int.MaxValue, 1000) > 0);
        }

        [Fact]
        public void EveryKindOfGearHasACounter()
        {
            Assert.Equal(GuildCounter.Weapons, GuildStock.CounterOf("Bolts"));
            Assert.Equal(GuildCounter.Shields, GuildStock.CounterOf("Shield"));
            Assert.Equal(GuildCounter.Armour, GuildStock.CounterOf("Cape"));
            Assert.Equal(GuildCounter.Mounts, GuildStock.CounterOf("HorseHarness"));
            Assert.Equal(GuildCounter.Banners, GuildStock.CounterOf("Banner"));
            Assert.Equal(GuildCounter.None, GuildStock.CounterOf("Goods"));
            Assert.Equal(GuildCounter.None, GuildStock.CounterOf(null));
        }
    }
}
