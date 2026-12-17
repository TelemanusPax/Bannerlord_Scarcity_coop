using ScarcityAndSteel.Core.Coop;
using Xunit;
using Entry = ScarcityAndSteel.Core.Coop.BattleLists.Entry;

namespace ScarcityAndSteel.Tests.Coop
{
    /// <summary>Who of a party Coop puts on the list it takes into a co-op battle (CO46).</summary>
    public class BattleListsTests
    {
        private static Entry Decide(bool wounded = false, bool playersHero = false, bool optionOn = true, bool killed = false, bool routed = false, bool hasTroop = true)
            => BattleLists.Decide(hasTroop, killed, routed, wounded, playersHero, optionOn);

        [Fact]
        public void A_fit_man_takes_the_field()
        {
            Assert.Equal(Entry.Takes, Decide());
            Assert.Equal(Entry.Takes, Decide(playersHero: true, optionOn: false));
        }

        [Fact]
        public void The_killed_the_routed_and_an_entry_without_a_troop_never_do()
        {
            Assert.Equal(Entry.Killed, Decide(killed: true, playersHero: true));
            Assert.Equal(Entry.Routed, Decide(routed: true, playersHero: true));
            Assert.Equal(Entry.NoTroop, Decide(hasTroop: false));
        }

        [Fact]
        public void A_wounded_man_takes_the_field_only_as_a_players_hero_with_the_option_on()
        {
            Assert.Equal(Entry.Wounded, Decide(wounded: true));
            Assert.Equal(Entry.Takes, Decide(wounded: true, playersHero: true));
            Assert.Equal(Entry.WoundedOptionOff, Decide(wounded: true, playersHero: true, optionOn: false));
        }

        [Fact]
        public void The_tally_says_how_many_would_take_the_field_and_why_the_others_not()
        {
            var tally = new BattleListTally();
            Assert.Equal("the battle roster is empty", tally.ToString());
            tally.Add(Entry.Wounded);
            tally.Add(Entry.Wounded);
            Assert.Equal("0 of 2 would take the field (2 wounded, not a player's)", tally.ToString());
            tally.Add(Entry.Takes);
            tally.Add(Entry.Killed);
            Assert.Equal(1, tally.Taking);
            Assert.Equal("1 of 4 would take the field (1 killed; 2 wounded, not a player's)", tally.ToString());
        }
    }
}
