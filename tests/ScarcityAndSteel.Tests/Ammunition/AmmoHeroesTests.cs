using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Ammunition
{
    /// <summary>Heroes of a player's party draw on the supplies first; exact accounting; the saved fractions.</summary>
    public class AmmoHeroesTests
    {
        [Theory]
        [InlineData(0, 1, 1, 0, 0.0)] // no supplies: a hero's quiver starts empty
        [InlineData(1, 1, 1, 0, 1.0)] // one supply fills one hero
        [InlineData(1, 1, 2, 0, 0.5)] // ... or half of two
        [InlineData(1, 5, 6, 0, 5.0 / 6)] // with five soldiers per supply, one supply is five full loads
        [InlineData(0, 1, 2, 25, 0.25)] // the minimum applies to heroes too
        [InlineData(3, 1, 0, 0, 1.0)] // no hero needs ammunition
        public void Heroes_are_filled_from_the_supplies(int supplies, double perSupply, int heroes, double minPercent, double expected)
        {
            Assert.Equal(expected, AmmoSupply.HeroFraction(supplies, perSupply, heroes, minPercent), 9);
        }

        [Theory]
        [InlineData(10, 1, 2, 16, 0, 0.5)] // 10 loads, 2 to the heroes, 8 for 16 troops
        [InlineData(2, 5, 2, 16, 0, 0.5)] // the same with five soldiers per supply
        [InlineData(1, 1, 1, 10, 0, 0.0)] // the hero takes everything
        [InlineData(1, 1, 1, 10, 20, 0.2)] // ... but never below the minimum
        [InlineData(12, 1, 2, 10, 0, 1.0)] // plenty for all
        [InlineData(1, 1, 1, 0, 0, 1.0)] // no ranged troops
        public void Troops_share_what_the_heroes_leave(int supplies, double perSupply, int heroes, int troops, double minPercent, double expected)
        {
            Assert.Equal(expected, AmmoSupply.TroopFractionAfterHeroes(supplies, perSupply, heroes, troops, minPercent), 9);
        }

        [Theory]
        [InlineData(0, 40, 0.0)]
        [InlineData(20, 40, 0.0)]
        [InlineData(20, 40, 25.0)]
        [InlineData(30, 50, 0.0)]
        public void Without_heroes_the_troops_get_the_old_share(int supplies, int troops, double minPercent)
        {
            Assert.Equal(AmmoSupply.CarriedFraction(supplies, troops, 1, minPercent),
                AmmoSupply.TroopFractionAfterHeroes(supplies, 1, 0, troops, minPercent), 9);
        }

        [Fact]
        public void A_heros_full_load_costs_one_supply()
        {
            Assert.Equal(1.0, AmmoSupply.SuppliesSpent(1, 1), 9);
            Assert.Equal(0.5, AmmoSupply.NetSuppliesConsumed(AmmoSupply.SuppliesSpent(1, 1), true, 50), 9); // a won battle recovers half
            Assert.Equal(1.0, AmmoSupply.NetSuppliesConsumed(AmmoSupply.SuppliesSpent(1, 1), false, 50), 9); // any other end: nothing
            Assert.Equal(0.2, AmmoSupply.SuppliesSpent(1, 5), 9); // with five soldiers per supply, a fifth
        }

        [Theory]
        [InlineData(1, 0, 1, 0, 1)]
        [InlineData(2, 18, 1, 1, 19)] // 20 loads, 1 in stock
        [InlineData(2, 18, 5, 1, 3)] // with five soldiers per supply: 20 loads = 4 supplies, 1 in stock
        [InlineData(1, 4, 1, 5, 0)] // already full
        [InlineData(0, 0, 1, 0, 0)]
        public void Restock_buys_just_the_missing_supplies(int heroes, int troops, double perSupply, int stock, int expected)
        {
            Assert.Equal(expected, AmmoSupply.SuppliesToFillUp(heroes, troops, perSupply, stock));
        }

        [Fact]
        public void Fractions_of_a_supply_carry_over_until_they_make_a_supply()
        {
            var owed = 0.0;
            var removed = 0;
            for (var battle = 0; battle < 5; battle++)
            {
                removed += AmmoSupply.SuppliesToRemoveWithDebt(3, owed, 0.2, out owed);
                if (battle < 4) Assert.Equal(0, removed);
            }

            Assert.Equal(1, removed);
            Assert.Equal(0.0, owed, 9);
        }

        [Theory]
        [InlineData(3, 0.7, 0.6, 1, 0.3)]
        [InlineData(1, 0.5, 2.7, 1, 0.2)] // whole supplies the stock cannot cover are forgiven, the fraction stays
        [InlineData(0, 0.5, 0.7, 0, 0.2)]
        [InlineData(5, 0.0, 0.0, 0, 0.0)]
        [InlineData(5, double.NaN, -1.0, 0, 0.0)]
        public void Exact_accounting_removes_whole_supplies_and_keeps_the_fraction(int stock, double owed, double net, int expectedRemove,
            double expectedOwed)
        {
            Assert.Equal(expectedRemove, AmmoSupply.SuppliesToRemoveWithDebt(stock, owed, net, out var after));
            Assert.Equal(expectedOwed, after, 9);
        }

        [Fact]
        public void Debts_round_trip_and_keep_only_fractions()
        {
            var debts = new AmmoDebts();
            debts.Set("player_party", 0.4);
            debts.Set("coop_party_2", 0.125);
            debts.Set("gone", 0.0);
            debts.Set("too_much", 1.0);
            debts.Set("bad;id", 0.5);
            Assert.Equal(2, debts.Count);
            Assert.Equal("coop_party_2=0.125;player_party=0.4", debts.Serialize());

            var parsed = AmmoDebts.Parse(debts.Serialize(), out var problem);
            Assert.Null(problem);
            Assert.Equal(0.4, parsed.Get("player_party"), 9);
            Assert.Equal(0.125, parsed.Get("coop_party_2"), 9);
            Assert.Equal(0.0, parsed.Get("nobody"), 9);

            debts.Set("player_party", 0);
            Assert.Equal(1, debts.Count);
        }

        [Fact]
        public void Garbled_debts_are_skipped_and_reported()
        {
            var parsed = AmmoDebts.Parse("a=0.5;b=x;c=1.5;=0.2", out var problem);
            Assert.Equal(1, parsed.Count);
            Assert.Equal(0.5, parsed.Get("a"), 9);
            Assert.Equal("3 unreadable entries", problem);

            Assert.Equal(0, AmmoDebts.Parse(null, out problem).Count);
            Assert.Null(problem);
        }

        [Fact]
        public void Hero_settings_are_on_by_default_and_the_troops_thrown_setting_is_unchanged()
        {
            var defaults = SettingsValues.Defaults();
            Assert.True(defaults.GetBool(K.AmmoHeroes));
            Assert.True(defaults.GetBool(K.AmmoHeroesThrown));
            Assert.True(defaults.GetBool(K.AmmoRestockMenu));
            Assert.False(defaults.GetBool(K.AmmoThrown));
            Assert.StartsWith("ammo.", K.AmmoHeroesThrown);
            Assert.Equal("ammo.heroes.thrown", K.AmmoHeroesThrown);
        }

        [Fact]
        public void Players_given_their_starting_supplies_are_remembered_across_a_save()
        {
            var given = new StartSupplied();
            Assert.True(given.Add("coop_hero_b"));
            Assert.True(given.Add("coop_hero_a"));
            Assert.False(given.Add("coop_hero_a")); // once per player
            Assert.False(given.Add("bad;id"));
            Assert.False(given.Add(""));
            Assert.Equal("coop_hero_a;coop_hero_b", given.Serialize());

            var loaded = StartSupplied.Parse(given.Serialize());
            Assert.Equal(2, loaded.Count);
            Assert.True(loaded.Contains("coop_hero_a"));
            Assert.False(loaded.Contains("main_hero"));
            Assert.Equal(0, StartSupplied.Parse(null).Count);
            Assert.Equal(1, StartSupplied.Parse(";x;;").Count);
        }
    }
}
