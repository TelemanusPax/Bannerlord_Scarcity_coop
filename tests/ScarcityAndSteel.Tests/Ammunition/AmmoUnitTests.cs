using System.Collections.Generic;
using ScarcityAndSteel.Core.Ammunition;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Ammunition
{
    /// <summary>
    /// One supply = one soldier's full load at exactly 1 denar (package "ammunition", AT17-AT25): the new keys and their
    /// defaults, the shares and deductions in the new unit, the restock price, the second mission of a battle, texts.
    /// </summary>
    public class AmmoUnitTests
    {
        private static readonly SettingsValues Defaults = SettingsValues.Defaults();

        [Fact]
        public void New_keys_have_the_soldier_load_defaults()
        {
            Assert.Equal("ammo.soldiers_per_supply", K.AmmoSoldiersPerSupply);
            Assert.Equal("ammo.supply_price", K.AmmoSupplyPrice);
            Assert.Equal("ammo.supply_weight", K.AmmoSupplyWeight);
            Assert.Equal("ammo.town_supplies", K.AmmoTownSupplies);
            Assert.Equal("ammo.town_supplies_per_day", K.AmmoTownSuppliesPerDay);
            Assert.Equal("ammo.player_start_supply", K.AmmoPlayerStartSupply);

            Assert.Equal(1, Defaults.Get(K.AmmoSoldiersPerSupply), 9);
            Assert.Equal(1, Defaults.GetInt(K.AmmoSupplyPrice));
            Assert.Equal(0.8, Defaults.Get(K.AmmoSupplyWeight), 6);
            Assert.Equal(125, Defaults.GetInt(K.AmmoTownSupplies));
            Assert.Equal(25, Defaults.GetInt(K.AmmoTownSuppliesPerDay));
            Assert.Equal(20, Defaults.GetInt(K.AmmoPlayerStartSupply));
        }

        [Theory]
        [InlineData("ammo.soldiers_per_supply", 1, 100)]
        [InlineData("ammo.supply_price", 1, 10000)]
        [InlineData("ammo.supply_weight", 0, 20)]
        [InlineData("ammo.town_supplies", 0, 5000)]
        [InlineData("ammo.town_supplies_per_day", 0, 5000)]
        [InlineData("ammo.player_start_supply", 0, 5000)]
        public void New_keys_have_their_ranges(string key, double min, double max)
        {
            var def = SettingsCatalog.Get(key);
            Assert.Equal(min, def.Min, 9);
            Assert.Equal(max, def.Max, 9);
            Assert.Equal(SettingsCatalog.AreaNames.Ammunition, def.Area);
        }

        [Fact]
        public void The_old_crate_keys_are_gone_and_an_old_settings_line_is_ignored_with_a_warning()
        {
            var old = new[]
            {
                "ammo.troops_per_supply", "ammo.crate_value", "ammo.crate_weight", "ammo.town_stock",
                "ammo.town_restock_per_day", "ammo.player_start_supplies",
            };
            foreach (var key in old) Assert.Null(SettingsCatalog.Find(key));

            var warnings = new List<string>();
            var parsed = SettingsValues.Parse("ammo.troops_per_supply = 5\nammo.crate_value = 20\nammo.town_stock = 25\n", warnings);
            Assert.Equal(3, warnings.Count);
            Assert.Equal(1, parsed.Get(K.AmmoSoldiersPerSupply), 9); // the new key keeps its own default
            Assert.Equal(1, parsed.GetInt(K.AmmoSupplyPrice));
            Assert.Equal(125, parsed.GetInt(K.AmmoTownSupplies));
        }

        [Fact]
        public void The_defaults_keep_the_old_totals_in_soldier_loads()
        {
            // Old: 25 crates of 5 loads in a town, 5 crates a day, 4 crates for the player, 4 weight a crate.
            var perSupply = Defaults.Get(K.AmmoSoldiersPerSupply);
            Assert.Equal(25 * 5, Defaults.GetInt(K.AmmoTownSupplies) * perSupply, 9);
            Assert.Equal(5 * 5, Defaults.GetInt(K.AmmoTownSuppliesPerDay) * perSupply, 9);
            Assert.Equal(4 * 5, Defaults.GetInt(K.AmmoPlayerStartSupply) * perSupply, 9);
            Assert.Equal(4.0 / 5, Defaults.Get(K.AmmoSupplyWeight) / perSupply, 6);
        }

        [Theory]
        [InlineData(1, 1, 1.0)] // one archer, one supply: a full quiver
        [InlineData(10, 20, 0.5)] // 10 supplies for 20 archers: half quivers
        [InlineData(0, 20, 0.0)]
        [InlineData(30, 20, 1.0)] // never more than full
        public void Share_is_supplies_over_shooters(int supplies, int archers, double expected)
        {
            Assert.Equal(expected, AmmoSupply.SupplyFraction(supplies, archers, Defaults.Get(K.AmmoSoldiersPerSupply)), 9);
        }

        [Fact]
        public void One_archer_who_wins_and_has_half_his_arrows_back_has_used_half_a_supply()
        {
            // The user's example: one archer, one supply; he shoots his whole quiver and wins; the side recovers
            // ammo.win_recovery_percent (50 %) of what it shot, so half a supply is used: the supply is at 50 %.
            var perSupply = Defaults.Get(K.AmmoSoldiersPerSupply);
            var recovery = Defaults.Get(K.AmmoWinRecoveryPercent);
            var shot = AmmoSupply.SuppliesSpent(1.0, perSupply);
            var net = AmmoSupply.NetSuppliesConsumed(shot, true, recovery);
            Assert.Equal(0.5, net, 9);

            // A player's party pays whole supplies: nothing leaves yet, half a supply is carried over.
            Assert.Equal(0, AmmoSupply.SuppliesToRemoveWithDebt(1, 0, net, out var owed));
            Assert.Equal(0.5, owed, 9);
            // The next win like it uses the other half: the supply is gone.
            Assert.Equal(1, AmmoSupply.SuppliesToRemoveWithDebt(1, owed, net, out owed));
            Assert.Equal(0.0, owed, 9);
        }

        [Fact]
        public void Every_end_but_a_win_recovers_nothing()
        {
            var recovery = Defaults.Get(K.AmmoWinRecoveryPercent);
            // Lost, retreated, fled, surrendered, captured, left a battle that goes on: won = false.
            Assert.Equal(1.0, AmmoSupply.NetSuppliesConsumed(1.0, false, recovery), 9);
            Assert.Equal(1, AmmoSupply.SuppliesToRemoveWithDebt(3, 0, AmmoSupply.NetSuppliesConsumed(1.0, false, recovery), out var owed));
            Assert.Equal(0.0, owed, 9);
            // AI lords round the same amount, capped at the stock.
            Assert.Equal(1, AmmoSupply.SuppliesToRemove(3, 1.0, false, recovery, 4242));
        }

        [Fact]
        public void An_estimated_battle_is_counted_in_soldier_loads()
        {
            // 20 archers with 20 supplies fire 60 % of their loads: 12 supplies' worth; a win gives back half.
            var perSupply = Defaults.Get(K.AmmoSoldiersPerSupply);
            var carried = AmmoSupply.SupplyFraction(20, 20, perSupply);
            var shot = AmmoSupply.SuppliesSpent(AmmoSupply.EstimateLoadsSpent(20, carried, Defaults.Get(K.AmmoBattleUsePercent)), perSupply);
            Assert.Equal(12.0, shot, 9);
            Assert.Equal(6.0, AmmoSupply.NetSuppliesConsumed(shot, true, Defaults.Get(K.AmmoWinRecoveryPercent)), 9);
        }

        [Theory]
        [InlineData(20, 1, 20)]
        [InlineData(20, 3, 60)]
        [InlineData(1, 1, 1)]
        [InlineData(0, 1, 0)]
        [InlineData(5, 0, 0)]
        [InlineData(-2, 1, 0)]
        [InlineData(2000000, 10000, int.MaxValue)] // capped, no overflow
        public void Restock_costs_supplies_times_the_price(int supplies, int price, int expected)
        {
            Assert.Equal(expected, AmmoSupply.RestockCost(supplies, price));
        }

        [Theory]
        [InlineData(20, 20, 125, 1000, 1, 20)] // all needed
        [InlineData(20, 20, 7, 1000, 1, 7)] // fewer if the market has fewer
        [InlineData(20, 20, 125, 12, 1, 12)] // what the gold pays for
        [InlineData(20, 20, 125, 12, 5, 2)]
        [InlineData(30, 20, 125, 1000, 1, 20)] // never more than needed
        [InlineData(5, 20, 125, 1000, 1, 5)] // never more than asked
        [InlineData(20, 0, 125, 1000, 1, 0)]
        [InlineData(20, 20, 0, 1000, 1, 0)]
        [InlineData(20, 20, 125, 0, 1, 0)]
        public void Restock_buys_what_is_needed_the_market_has_and_the_gold_pays(int asked, int needed, int market, int gold, int price,
            int expected)
        {
            Assert.Equal(expected, AmmoSupply.RestockCount(asked, needed, market, gold, price));
        }

        [Fact]
        public void A_second_mission_of_the_same_battle_starts_from_what_is_left()
        {
            // 10 supplies for 10 archers; they shot 6 loads before retreating; attacking again they carry 40 %.
            Assert.Equal(4.0, AmmoSupply.LoadsLeft(10, 1, 6), 9);
            Assert.Equal(0.4, AmmoSupply.TroopFractionOfLoads(AmmoSupply.LoadsLeft(10, 1, 6), 0, 10, 0), 9);
            // A hero is filled first from what is left.
            Assert.Equal(1.0, AmmoSupply.HeroFractionOfLoads(AmmoSupply.LoadsLeft(10, 1, 6), 1, 0), 9);
            Assert.Equal(0.3, AmmoSupply.TroopFractionOfLoads(AmmoSupply.LoadsLeft(10, 1, 6), 1, 10, 0), 9);
            // Everything shot: empty, never negative.
            Assert.Equal(0.0, AmmoSupply.LoadsLeft(10, 1, 15), 9);
            Assert.Equal(0.0, AmmoSupply.HeroFractionOfLoads(AmmoSupply.LoadsLeft(1, 1, 1), 1, 0), 9);
            // Nothing shot before (or a bad value): the whole stock.
            Assert.Equal(10.0, AmmoSupply.LoadsLeft(10, 1, 0), 9);
            Assert.Equal(10.0, AmmoSupply.LoadsLeft(10, 1, double.NaN), 9);
            Assert.Equal(10.0, AmmoSupply.LoadsLeft(10, 1, -3), 9);
        }

        [Fact]
        public void Load_based_shares_match_the_supply_based_ones()
        {
            for (var supplies = 0; supplies <= 12; supplies++)
            for (var heroes = 0; heroes <= 3; heroes++)
            {
                Assert.Equal(AmmoSupply.HeroFraction(supplies, 1, heroes, 10),
                    AmmoSupply.HeroFractionOfLoads(AmmoSupply.LoadsLeft(supplies, 1, 0), heroes, 10), 9);
                Assert.Equal(AmmoSupply.TroopFractionAfterHeroes(supplies, 1, heroes, 8, 10),
                    AmmoSupply.TroopFractionOfLoads(AmmoSupply.LoadsLeft(supplies, 1, 0), heroes, 8, 10), 9);
            }
        }

        [Fact]
        public void Lords_and_the_ai_count_in_supplies_per_soldier()
        {
            var perSupply = Defaults.Get(K.AmmoSoldiersPerSupply);
            Assert.Equal(40, AmmoSupply.SuppliesNeeded(40, perSupply, 100)); // a lord with 40 archers starts with 40
            Assert.Equal(20, AmmoSupply.SuppliesNeeded(40, perSupply, 50));
            Assert.Equal(25, AmmoSupply.TownRestock(0, 125, 25));
            Assert.Equal(5, AmmoSupply.TownRestock(120, 125, 25));
            Assert.Equal(40, AmmoSupply.SuppliesToBuy(0, 40, 125, 5000, 2, 1000)); // market price 1-2 denars
        }

        [Theory]
        [InlineData(1, "1 supply")]
        [InlineData(0, "0 supplies")]
        [InlineData(3, "3 supplies")]
        [InlineData(0.5, "0.5 supplies")]
        [InlineData(2.346, "2.35 supplies")]
        [InlineData(-0.001, "0 supplies")]
        public void Supplies_are_counted_in_words(double count, string expected)
        {
            Assert.Equal(expected, AmmoText.Supplies(count));
        }

        [Fact]
        public void The_item_says_what_one_supply_fills()
        {
            Assert.Equal("One supply fills one soldier's quivers.", AmmoText.Description(Defaults.Get(K.AmmoSoldiersPerSupply)));
            Assert.Equal("One supply fills the quivers of 5 soldiers.", AmmoText.Description(5));
            Assert.Equal("One supply fills the quivers of 2.5 soldiers.", AmmoText.Description(2.5));
        }

        [Fact]
        public void The_battle_report_names_supplies_and_how_the_battle_ended()
        {
            Assert.Equal("Ammunition: about 1 supply shot, part recovered from the field; 0 supplies used up, 1 left, " +
                         "0.5 of it already used (0.5 for the next battle).", AmmoText.BattleReport(1, true, true, false, 0, 1, 0.5));
            Assert.Equal("Ammunition: about 12 supplies shot (estimated), nothing recovered; 12 supplies used up, 8 left.",
                AmmoText.BattleReport(12, false, false, false, 12, 8, 0));
            Assert.Equal("Ammunition: you left the battle before it ended; about 2.5 supplies shot, nothing recovered; " +
                         "2 supplies used up, 18 left, 0.5 of it already used (17.5 for the next battle).",
                AmmoText.BattleReport(2.5, true, false, true, 2, 18, 0.5));
            Assert.DoesNotContain("crate", AmmoText.BattleReport(3, false, true, false, 1, 2, 0.25));
        }

        // ---------------------------------------------------------------- lead's additions (AT26-AT28)

        [Fact]
        public void A_half_used_supply_fills_half_a_quiver_in_the_next_battle()
        {
            // The document's archer: one supply, half of it used after a won battle.
            var loads = AmmoSupply.LoadsLeft(1, 1, 0, 0.5);
            Assert.Equal(0.5, loads, 9);
            Assert.Equal(0.5, AmmoSupply.TroopFractionOfLoads(loads, 0, 1, 0), 9);
            // He shoots all of it: with the half already owed, the supply is used up and nothing is carried over.
            var remove = AmmoSupply.SuppliesToRemoveWithDebt(1, 0.5, 0.5, out var owedAfter);
            Assert.Equal(1, remove);
            Assert.Equal(0.0, owedAfter, 9);
            // Owed fractions only lower the fill; the minimum share still applies, and nothing goes below zero.
            Assert.Equal(0.1, AmmoSupply.TroopFractionOfLoads(AmmoSupply.LoadsLeft(1, 1, 0, 0.95), 0, 1, 10), 9);
            Assert.Equal(0.0, AmmoSupply.LoadsLeft(0, 1, 0, 0.5), 9);
            Assert.Equal(AmmoSupply.LoadsLeft(10, 1, 2), AmmoSupply.LoadsLeft(10, 1, 2, 0), 9);
            Assert.Equal(AmmoSupply.LoadsLeft(10, 1, 2), AmmoSupply.LoadsLeft(10, 1, 2, double.NaN), 9);
            Assert.Equal(7.0, AmmoSupply.LoadsLeft(5, 2, 2, 0.5), 9); // 10 loads, 2 shot, half a supply (1 load) owed
        }

        [Theory]
        [InlineData(12, 5, 1, 60)]
        [InlineData(1, 5, 2, 3)]      // 2.5 supplies of 2 loads, rounded up
        [InlineData(3, 7, 1, 21)]     // the save's own ammo.troops_per_supply
        [InlineData(3, double.NaN, 1, 15)]
        [InlineData(3, 0, 1, 15)]     // outside 1-1000: the old default of 5
        [InlineData(2, 5, 0, 10)]     // an unusable supply size counts as 1
        [InlineData(1, 1, 4, 1)]      // a crate never becomes nothing
        [InlineData(0, 5, 1, 0)]
        [InlineData(-3, 5, 1, 0)]
        public void Old_crates_become_supplies_of_as_many_loads(int crates, double oldPer, double perSupply, int expected)
        {
            Assert.Equal(expected, AmmoSupply.SuppliesFromOldCrates(crates, oldPer, perSupply));
        }

        [Fact]
        public void An_old_carried_over_fraction_of_a_crate_becomes_supplies()
        {
            Assert.Equal(3.0, AmmoSupply.OwedFromOldCrates(0.6, 5, 1), 9);
            var remove = AmmoSupply.SuppliesToRemoveWithDebt(50, 0, AmmoSupply.OwedFromOldCrates(0.6, 5, 1), out var owedAfter);
            Assert.Equal(3, remove);
            Assert.Equal(0.0, owedAfter, 9);
            Assert.Equal(1.25, AmmoSupply.OwedFromOldCrates(0.25, 5, 1), 9);
            Assert.Equal(0.0, AmmoSupply.OwedFromOldCrates(double.NaN, 5, 1), 9);
            Assert.Equal(0.0, AmmoSupply.OwedFromOldCrates(-1, 5, 1), 9);
        }

        [Fact]
        public void The_old_save_message_counts_the_crates_and_supplies()
        {
            Assert.Equal("Scarcity & Steel 1.2: one Ammunition Supply now fills one soldier's quivers (a crate filled 5). " +
                         "Your 12 crates are now 60 supplies.", AmmoText.OldSaveConverted(12, 60, 5));
            Assert.Equal("Scarcity & Steel 1.2: one Ammunition Supply now fills one soldier's quivers (a crate filled 5). " +
                         "Your 1 crate is now 5 supplies.", AmmoText.OldSaveConverted(1, 5, 5));
            Assert.Equal("Scarcity & Steel 1.2: one Ammunition Supply now fills one soldier's quivers (a crate filled 5).",
                AmmoText.OldSaveConverted(0, 0, 5));
        }

        [Fact]
        public void A_removed_settings_key_is_read_from_the_saved_text()
        {
            const string text = "# Scarcity & Steel\nammo.enabled = true\n  ammo.troops_per_supply =  7 \r\nammo.crate_value = abc\n";
            Assert.Equal(7.0, SettingsValues.RawNumber(text, "ammo.troops_per_supply"));
            Assert.Null(SettingsValues.RawNumber(text, "ammo.crate_value"));
            Assert.Null(SettingsValues.RawNumber(text, "ammo.town_stock"));
            Assert.Null(SettingsValues.RawNumber("; ammo.troops_per_supply = 9", "ammo.troops_per_supply"));
            Assert.Null(SettingsValues.RawNumber(null, "ammo.troops_per_supply"));
            Assert.Equal(2.5, SettingsValues.RawNumber("x = 1\nammo.troops_per_supply=2.5", "ammo.troops_per_supply"));
        }
    }
}
