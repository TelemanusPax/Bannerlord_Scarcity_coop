using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Legends;
using Xunit;

namespace ScarcityAndSteel.Tests.Ashen
{
    public class AshenTests
    {
        private static readonly AshenRules Rules = new AshenRules { FirstOmenDays = 2, OmenDays = 3, Waves = 3, WaveDays = 21, ReturnYears = 3 };

        private static readonly AshenSight Strong = new AshenSight { Towns = 1, Men = 3000, WarlordAlive = true };

        [Fact]
        public void The_story_runs_from_the_first_sign_to_the_landing()
        {
            var state = new AshenState();
            AshenPlan.Begin(state, 100, Rules);
            var landed = 0;
            for (var day = 100; day < 130 && landed == 0; day++)
            {
                var step = AshenPlan.Next(state, day, Rules, default);
                if (step == AshenStep.Omen) AshenPlan.OmenTold(state, day, Rules);
                if (step == AshenStep.Land) landed = day;
            }

            Assert.Equal(111, landed); // 2 days, then three signs 3 days apart, and 3 more
            Assert.Equal(1, state.Coming);
            Assert.Equal(3, state.OmensTold);
        }

        [Fact]
        public void Waves_come_while_it_holds_a_town_and_only_so_many()
        {
            var state = new AshenState { Coming = 1 };
            AshenPlan.Landed(state, 10, 3000, Rules);
            Assert.Equal(AshenStep.Nothing, AshenPlan.Next(state, 30, Rules, Strong));
            Assert.Equal(AshenStep.Wave, AshenPlan.Next(state, 31, Rules, Strong));
            Assert.Equal(AshenStep.Nothing, AshenPlan.Next(state, 31, Rules, new AshenSight { Men = 3000, WarlordAlive = true }));
            AshenPlan.WaveLanded(state, 31, 400, Rules);
            AshenPlan.WaveLanded(state, 52, 400, Rules);
            Assert.Equal(AshenStep.Nothing, AshenPlan.Next(state, 500, Rules, Strong));
            Assert.Equal(3800, state.Landed);
        }

        [Fact]
        public void It_breaks_with_its_warlord_or_when_nothing_is_left()
        {
            var state = new AshenState { Coming = 1 };
            AshenPlan.Landed(state, 10, 3000, Rules);
            Assert.Equal(AshenStep.Break, AshenPlan.Next(state, 12, Rules, new AshenSight { Towns = 4, Men = 3000 }));
            Assert.Equal(AshenStep.Break, AshenPlan.Next(state, 12, Rules, new AshenSight { Men = 200, WarlordAlive = true }));
            Assert.Equal(AshenStep.Nothing, AshenPlan.Next(state, 12, Rules, new AshenSight { Towns = 1, Men = 200, WarlordAlive = true }));
            AshenPlan.Broken(state, 40, "Somebody");
            Assert.Equal(AshenStep.Nothing, AshenPlan.Next(state, 41, Rules, default));
            Assert.Equal(AshenStep.Rise, AshenPlan.Next(state, 40 + 3 * 84, Rules, default));
            var never = Rules;
            never.ReturnYears = 0;
            Assert.Equal(AshenStep.Nothing, AshenPlan.Next(state, 100000, never, default));
            AshenPlan.Rise(state, 300);
            Assert.Equal(AshenStep.Omen, AshenPlan.Next(state, 300, Rules, default));
            AshenPlan.OmenTold(state, 300, Rules);
            Assert.Equal(2, state.Coming);
        }

        [Fact]
        public void The_state_survives_being_written_and_read()
        {
            var state = new AshenState { Phase = AshenPhase.War, Coming = 2, Since = 91234, Next = 91255, RealmId = "sns_ashen_host", RealmName = "The Ashen Host", SeatId = "town_S1", SeatName = "Somewhere", Landed = 3200, Men = 2100, WarlordNear = "Here\tand there", WarlordMen = 900 };
            state.Lords.Add(new AshenLord { Id = "h1", Name = "Odrak", ClanId = "c1", Rank = 0, Beaten = 1 });
            state.Lords.Add(new AshenLord { Id = "h2", Name = "Keth", ClanId = "c2", Rank = 1, Fallen = true });
            state.Fiefs.Add(new AshenFief { SettlementId = "town_S1", ClanId = "clan_x" });
            state.Relics.Add(new AshenRelic { Id = Relics.Horn, BearerId = "p1", BearerName = "A player", Day = 5 });
            state.Calls.Add(new AshenCall { PartyId = "party_7", CallerId = "p1", Until = 99 });
            state.DeedsOf("p1").Slain = 77;
            state.Tell(91234, "They came\nat night.");
            var text = state.Write();
            var read = AshenState.Read(text, out var unreadable);
            Assert.Equal(0, unreadable);
            Assert.Equal(text, read.Write());
            Assert.True(read.Bears("p1", Relics.Horn));
            Assert.False(read.Bears("p1", Relics.Heart));
            Assert.False(read.Bears(null, Relics.Horn));
            Assert.Equal("h1", read.Warlord.Id);
            Assert.True(read.LordOf("h2").IsCaptain);
            Assert.Equal(77, read.DeedsOf("p1").Slain);
        }

        [Fact]
        public void Garbled_text_never_stops_a_campaign()
        {
            var state = AshenState.Read("V\t1\tx\nL\t\nnonsense\nN\t5\tFine", out var unreadable);
            Assert.Equal(3, unreadable);
            Assert.Single(state.News);
            Assert.Equal(AshenPhase.Quiet, AshenState.Read(null).Phase);
        }

        [Fact]
        public void The_news_is_kept_short()
        {
            var state = new AshenState();
            for (var i = 0; i < 40; i++) state.Tell(i, "Day " + i);
            Assert.Equal(AshenState.KeptNews, state.News.Count);
            Assert.Equal(39, state.News.Last().Key);
        }

        [Theory]
        [InlineData(16800, 6, 100, 3220)]
        [InlineData(0, 0, 100, 1200)]
        [InlineData(90000, 6, 100, 6000)]
        [InlineData(16800, 6, 50, 1610)]
        public void It_is_a_little_stronger_than_one_realm(int men, int realms, int percent, int expected)
            => Assert.InRange(AshenPlan.LandingMen(men, realms, percent), expected - 2, expected + 2);

        [Fact]
        public void The_shares_of_all_lords_make_a_whole()
        {
            var sum = AshenPlan.Share(0, 3, 4) + 3 * AshenPlan.Share(1, 3, 4) + 4 * AshenPlan.Share(100, 3, 4);
            Assert.Equal(1.0, sum, 6);
        }

        [Fact]
        public void Every_Host_has_other_names_and_all_its_relics()
        {
            for (var coming = 1; coming <= 8; coming++)
            {
                var captains = AshenLore.CaptainsOf(coming, 3);
                Assert.Equal(3, captains.Distinct().Count());
                Assert.Equal(4, AshenLore.HousesOf(coming, 4).Distinct().Count());
                var relics = Relics.OfCaptains(coming, 3).Concat(new[] { AshenLore.WarlordOf(coming).RelicId }).ToList();
                Assert.Equal(4, relics.Distinct().Count());
                Assert.All(relics, id => Assert.NotNull(Relics.Of(id)));
                Assert.Equal(4, AshenLore.WarlordOf(coming).Words.Length);
                Assert.Empty(captains.Intersect(AshenLore.CaptainsOf(coming + 1, 3)));
            }

            Assert.True(AshenLore.IsWoman("Yselka"));
            Assert.True(AshenLore.IsWoman("Ragna Coal-Tongue"));
            Assert.False(AshenLore.IsWoman("Odrak"));
            // Two Hosts bring every relic there is.
            var all = Enumerable.Range(1, 3).SelectMany(coming => Relics.OfCaptains(coming, 3).Concat(new[] { AshenLore.WarlordOf(coming).RelicId })).Distinct().Count();
            Assert.Equal(Relics.All.Length, all);
        }

        [Fact]
        public void The_stories_are_whole_sentences()
        {
            var told = new List<KeyValuePair<string, string>>();
            for (var coming = 1; coming < 3; coming++)
            {
                for (var i = 0; i < AshenPlan.Omens; i++) told.Add(AshenLore.Omen(i, coming, "Tyal"));
                told.Add(AshenLore.Landing(coming, "Tyal", 3200));
                told.Add(AshenLore.Broken(coming, "", ""));
                told.Add(AshenLore.Broken(coming, "Ira", "Tyal"));
            }

            foreach (var each in told)
            {
                Assert.True(char.IsUpper(each.Key[0]));
                Assert.True(char.IsUpper(each.Value[0]));
                Assert.EndsWith(".", each.Value);
                Assert.DoesNotContain("  ", each.Value);
            }
        }

        [Fact]
        public void The_warlord_turns_twice_and_grows_worse()
        {
            Assert.Equal(new[] { 0, 0, 1, 1, 2, 2 }, new[] { 1f, 0.7f, 0.6f, 0.34f, 0.3f, 0f }.Select(AshenFight.Third));
            Assert.Equal(10f, AshenFight.Taken(80, 8));
            Assert.Equal(80f, AshenFight.Taken(80, 0));
            Assert.True(AshenFight.Dealt(50, 1.5, 2) > AshenFight.Dealt(50, 1.5, 0));
            Assert.InRange(AshenFight.CaptainsHealth(8), 3, 4);
            Assert.Equal(1, AshenFight.CaptainsHealth(1));
            Assert.Equal(AshenFight.NovaDamage, AshenFight.Nova(0));
            Assert.Equal(0, AshenFight.Nova(AshenFight.NovaRadius + 0.1f));
        }

        [Fact]
        public void About_as_many_carry_fire_as_asked()
        {
            Assert.InRange(Enumerable.Range(0, 2000).Count(each => AshenFight.IsTorch(each, 10)), 120, 280);
            Assert.DoesNotContain(Enumerable.Range(0, 500), each => AshenFight.IsTorch(each, 0));
            Assert.All(Enumerable.Range(0, 500), each => Assert.True(AshenFight.Burns(each, 100)));
        }

        [Fact]
        public void Fire_burns_for_its_time_and_goes_out()
        {
            var fire = new Burning();
            Assert.True(fire.Light(7, 1, 3));
            Assert.False(fire.Light(7, 2, 5));
            int hurt = 0, ended = 0, by = 0;
            for (var i = 0; i < 100; i++) fire.Tick(0.1f, (_, who) => { hurt++; by = who; }, _ => ended++);
            Assert.Equal(5, hurt);
            Assert.Equal(1, ended);
            Assert.Equal(2, by);
            Assert.Equal(0, fire.Count);
        }
    }
}
