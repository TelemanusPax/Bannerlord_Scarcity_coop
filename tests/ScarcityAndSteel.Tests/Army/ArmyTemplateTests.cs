using System.Linq;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Army
{
    public class ArmyTemplateTests
    {
        [Fact]
        public void Every_main_culture_has_two_templates_summing_to_one()
        {
            foreach (var culture in new[] { "empire", "khuzait", "vlandia", "sturgia", "battania", "aserai", "nord" })
            {
                var templates = ArmyTemplates.ForCulture(culture);
                Assert.Equal(2, templates.Count);
                foreach (var t in templates) Assert.Equal(1.0, t.Shares.Sum(), 9);
            }
        }

        [Fact]
        public void Nords_are_never_asked_for_troops_they_do_not_have()
        {
            // War Sails gives them infantry and archers only: a share of anything else would stay empty for good.
            foreach (var t in ArmyTemplates.ForCulture("nord"))
            {
                Assert.Equal(0, t.Share(TroopRole.Crossbow) + t.Share(TroopRole.Cavalry) + t.Share(TroopRole.HorseArcher));
            }
        }

        [Fact]
        public void Each_world_has_its_own_templates_and_a_game_starts_with_Calradias()
        {
            Assert.Same(ArmyTemplates.Of(Edition.Calradia), ArmyTemplates.All);
            foreach (var t in ArmyTemplates.Of(Edition.MiddleEarth)) Assert.Equal(1.0, t.Shares.Sum(), 9);
        }

        [Fact]
        public void Every_people_of_Middle_earth_has_one_or_two_templates()
        {
            // The culture ids of Tales from the Age of Men: some are the game's own, given to another people.
            var peoples = new[]
            {
                "gondor", "vlandia", "sturgia", "erebor", "eredluin", "lindon", "rivendell", "lothlorien", "mirkwood", "dorwinion", "anduinvale",
                "angaladh", "arthedain", "cardolan", "southrhovanion", "mordor", "isengard", "dolguldur", "gundabad", "goblin", "empire", "rhudaur",
                "aserai", "shaghana", "khuzait", "umbar", "battania", "abanissa", "bluecraig", "mistymountainorcs"
            };
            var counts = ArmyTemplates.Of(Edition.MiddleEarth).GroupBy(t => t.CultureId).ToDictionary(g => g.Key, g => g.Count());
            Assert.Equal(peoples.OrderBy(p => p), counts.Keys.OrderBy(p => p));
            Assert.All(counts.Values, n => Assert.InRange(n, 1, 2));
        }

        [Fact]
        public void Choice_is_stable_and_closest_matches_composition()
        {
            var first = ArmyTemplates.ChooseFor("khuzait", "clan_k_1");
            Assert.Same(first, ArmyTemplates.ChooseFor("khuzait", "clan_k_1"));
            Assert.Null(ArmyTemplates.ChooseFor("looters", "x"));

            // 80 horse archers + 20 cavalry is exactly the horde.
            var closest = ArmyTemplates.Closest("khuzait", new double[] { 0, 0, 0, 20, 80 });
            Assert.Equal("khuzait_horde", closest.Id);
            Assert.Equal(0, ArmyTemplates.Distance(closest, new double[] { 0, 0, 0, 2, 8 }), 9);
        }
    }
}
