using System;
using System.Linq;
using ScarcityAndSteel.Core.Legends;
using Xunit;

namespace ScarcityAndSteel.Tests.Legends
{
    /// <summary>The chronicle of 1.14.0: what it keeps, how it is saved, the names it gives and the words it finds.</summary>
    public class ChronicleTests
    {
        private static Chronicle Sample()
        {
            var book = new Chronicle { Begun = 91824 };
            book.Realms["khuzait"] = new RealmName { Id = "khuzait", Name = "Khuzaits", Color = 0xFF418174 };
            book.Realms["vlandia"] = new RealmName { Id = "vlandia", Name = "Vlandians", Color = 0xFF8D291A };
            book.Add(91830, ChronicleKind.War, 60, "clan_a,clan_b", "War\tcame\nagain.");
            book.Add(91825, ChronicleKind.Death, 40, "", "Somebody died.");
            book.Battles.Add(new GreatBattle
            {
                Day = 91831, Name = "the Battle of Sargot", Attacker = "A", Defender = "B", Attackers = 700, Defenders = 500, AttackersLost = 100,
                DefendersLost = 400, AttackerWon = true, Clans = "clan_a",
            });
            var lord = book.Lord("lord_1", "Haqan");
            lord[Deed.Won] = 3;
            lord[Deed.PlayersBeaten] = 2;
            lord.Epithet = "bold";
            lord.Applied = "Haqan the Bold";
            var rival = book.RivalryBetween("lord_1", "Haqan the Bold", "player_1", "Mira");
            rival.LordWins = 2;
            rival.LastDay = 91831;
            rival.LastPlace = "Sargot";
            rival.LordWonLast = true;
            book.Standings.Add(new RealmStanding { Day = 91824, Realm = "khuzait", Fiefs = 12, Soldiers = 9000 });
            book.YearTitles[1092] = "The Quiet Year";
            book.Readers.Add("player_1");
            return book;
        }

        [Theory]
        [InlineData(91824, "Spring 13, 1093")]
        [InlineData(1093 * 84, "Spring 1, 1093")]
        [InlineData(1093 * 84 - 1, "Winter 21, 1092")]
        [InlineData(1093 * 84 + 21, "Summer 1, 1093")]
        [InlineData(0, "Spring 1, 0")]
        public void The_calendar_is_the_games(int day, string text) => Assert.Equal(text, ChronicleDate.Long(day));

        [Fact]
        public void A_book_comes_back_as_it_was_written()
        {
            var text = Sample().Write();
            var read = Chronicle.Read(text, out var unreadable);
            Assert.Equal(0, unreadable);
            Assert.Equal(text, read.Write());
            Assert.Equal("War came again.", read.Entries[1].Text); // sorted by day, on one line
            Assert.True(read.Entries[1].Concerns("clan_b"));
            Assert.False(read.Entries[1].Concerns("clan"));
            Assert.Equal(2, read.Lords["lord_1"][Deed.PlayersBeaten]);
            Assert.Equal(0xFF418174u, read.Realms["khuzait"].Color);
            Assert.Contains("player_1", read.Readers);
        }

        [Fact]
        public void A_damaged_book_loses_lines_not_pages()
        {
            var text = Sample().Write() + "E\tnot a day\t1\t1\t\tx\nX\tunknown\nB\t1\n\n";
            var read = Chronicle.Read(text, out var unreadable);
            Assert.Equal(3, unreadable);
            Assert.Equal(2, read.Entries.Count);
            Assert.Empty(Chronicle.Read(null).Entries);
        }

        [Fact]
        public void A_full_year_keeps_what_matters_most()
        {
            var book = new Chronicle();
            for (var i = 0; i < 400; i++) book.Add(1093 * 84 + i % 84, ChronicleKind.Battle, i % 100 + 1, "", "Entry " + i);
            book.Add(1092 * 84, ChronicleKind.Death, 1, "", "An older, small thing.");
            book.Trim();
            Assert.Equal(Chronicle.KeptPerYear, book.OfYear(1093).Count);
            Assert.True(book.OfYear(1093).Min(each => each.Weight) >= 60);
            Assert.Single(book.OfYear(1092));
            Assert.Equal(new[] { 1092, 1093 }, book.Years());
        }

        [Fact]
        public void Every_epithet_can_be_told()
        {
            foreach (var id in Epithets.Ids)
            {
                Assert.InRange(Epithets.Rank(id), 1, 9);
                Assert.NotEqual("", Epithets.Reason(id));
                Assert.NotEqual("", Epithets.Text(id, true, "Mira"));
            }

            Assert.Equal(Epithets.Ids.Count(), Epithets.Ids.Distinct().Count());
            Assert.Equal("", Epithets.Text("bane", false, ""));
            Assert.Equal("", Epithets.Text("no such", false, ""));
        }

        [Fact]
        public void A_name_is_traded_only_for_a_greater_one()
        {
            var lord = new LordRecord { Id = "l", Name = "Haqan" };
            Assert.Equal("", Epithets.Choose(lord));
            lord[Deed.AgainstOdds] = 2;
            Assert.Equal("bold", lord.Epithet = Epithets.Choose(lord));
            lord[Deed.Tournaments] = 9;
            Assert.Equal("bold", lord.Epithet = Epithets.Choose(lord));
            lord[Deed.Taken] = 6;
            Assert.Equal("conqueror", lord.Epithet = Epithets.Choose(lord));
            Assert.Equal("Haqan the Conqueror", lord.FullName(false));
            lord[Deed.RulersSlain] = 1;
            Assert.Equal("kingslayer", Epithets.Choose(lord));
        }

        [Fact]
        public void The_Unbroken_are_so_until_they_are_not()
        {
            var lord = new LordRecord { Id = "l", Name = "Mira" };
            lord[Deed.Won] = 12;
            Assert.Equal("unbroken", lord.Epithet = Epithets.Choose(lord));
            lord[Deed.Lost] = 1;
            Assert.Equal("victorious", lord.Epithet = Epithets.Choose(lord));
        }

        [Fact]
        public void The_bane_of_a_player_is_named_after_them()
        {
            var lord = new LordRecord { Id = "l", Name = "Haqan", BaneOf = "Mira" };
            lord.Epithet = Epithets.Choose(lord);
            Assert.Equal("Haqan Bane of Mira", lord.FullName(true));
        }

        [Theory]
        [InlineData("Ospak the Robber", true)]
        [InlineData("Calytos of the Hand", true)]
        [InlineData("Theodora", false)]
        [InlineData("Ofrid", false)]
        [InlineData(null, false)]
        public void Those_with_a_byname_keep_it(string name, bool has) => Assert.Equal(has, Epithets.HasOwnByname(name));

        [Fact]
        public void Rivalry_grows_by_what_was_done()
        {
            var rival = new Rivalry { LordId = "l", PlayerId = "p", PlayerName = "Mira" };
            Assert.Equal(0, rival.Level);
            Assert.Null(RivalWords.Before(rival, 100));
            rival.LordWins = 1;
            Assert.Equal(1, rival.Level);
            rival.LordCaptures = 1;
            Assert.Equal(2, rival.Level);
            rival.PlayerWins = 4;
            Assert.Equal(3, rival.Level);
            Assert.Equal("Nemesis", rival.Title);
            Assert.Equal(1.75, Rivalry.DrillFactor(3, 25), 6);
            Assert.Equal(1, Rivalry.DrillFactor(0, 25), 6);
            Assert.Equal(45, Rivalry.Renown(3, 15));
        }

        [Fact]
        public void A_rival_always_finds_whole_words()
        {
            for (var day = 0; day < 300; day++)
            {
                var rival = new Rivalry
                {
                    LordId = "l" + day % 7, PlayerId = "p", PlayerName = "Mira", LordWins = day % 4, PlayerWins = 1 + day % 5, LordCaptures = day % 2,
                    PlayerCaptures = day % 3, LordWonLast = day % 2 == 0, LastPlace = day % 9 == 0 ? "" : "Sargot",
                };
                var words = RivalWords.Before(rival, day);
                if (rival.Level == 0) Assert.Null(words);
                else
                {
                    Assert.NotEqual("", words);
                    Assert.DoesNotContain("{", words);
                    Assert.Equal(words, RivalWords.Before(rival, day));
                }
            }

            Assert.Null(RivalWords.Before(new Rivalry { LordWins = 5, Ended = true }, 1));
        }

        [Fact]
        public void Battles_at_one_place_are_numbered()
        {
            var facts = new BattleFacts { Place = "Ortysia", Attackers = 400, Defenders = 300, AttackerWon = true };
            Assert.Equal("the Battle of Ortysia", BattleProse.Name(facts, new string[0]));
            Assert.Equal("the Second Battle of Ortysia", BattleProse.Name(facts, new[] { "the Battle of Ortysia", "the Great Battle of Ortysia" }));
            Assert.Equal("the Third Battle of Ortysia", BattleProse.Name(facts, new[] { "the Battle of Ortysia", "the Second Battle of Ortysia" }));
            facts.Attackers = 900;
            Assert.Equal("the Great Battle of Ortysia", BattleProse.Name(facts, new[] { "the Battle of Ortysia" }));
            facts.Sort = BattleSort.Storm;
            Assert.Equal("the Fall of Ortysia", BattleProse.Name(facts, new string[0]));
            facts.AttackerWon = false;
            Assert.Equal("the Defence of Ortysia", BattleProse.Name(facts, new string[0]));
            facts.Sort = BattleSort.Sea;
            Assert.Equal("the Great Sea Battle off Ortysia", BattleProse.Name(facts, new[] { "the Great Battle of Ortysia" }));
            Assert.Equal("22nd", BattleProse.Ordinal(22));
            Assert.Equal("13th", BattleProse.Ordinal(13));
        }

        [Fact]
        public void Every_battle_is_told_in_whole_sentences()
        {
            var random = new Random(5);
            foreach (BattleSort sort in Enum.GetValues(typeof(BattleSort)))
            {
                for (var i = 0; i < 200; i++)
                {
                    var facts = new BattleFacts
                    {
                        Day = i, Sort = sort, Place = "Sargot", Attacker = i % 5 == 0 ? "" : "Haqan the Bold", Defender = "Mira", AttackerRealm = i % 3 == 0 ? "" : "Khuzaits",
                        DefenderRealm = "Vlandians", Attackers = random.Next(1, 2000), Defenders = random.Next(1, 2000), AttackerWon = random.Next(2) == 0,
                    };
                    facts.AttackersLost = random.Next(0, facts.Attackers + 1);
                    facts.DefendersLost = random.Next(0, facts.Defenders + 1);
                    var text = BattleProse.Tell(facts, BattleProse.Name(facts, new string[0]));
                    Assert.DoesNotContain("{", text);
                    Assert.DoesNotContain("  ", text);
                    Assert.StartsWith("The ", text);
                    Assert.EndsWith(".", text);
                    Assert.InRange(BattleProse.Weight(facts), 1, 100);
                }
            }
        }

        [Fact]
        public void A_year_is_remembered_for_its_loudest_thing()
        {
            var book = new Chronicle();
            Assert.Equal("The Quiet Year", YearReview.Title(book, 1093));
            Assert.NotEmpty(YearReview.Lines(book, 1093, "c"));
            book.Battles.Add(new GreatBattle { Day = 1093 * 84, Name = "the Fall of Sargot", Attackers = 2000, Defenders = 900, AttackersLost = 500, DefendersLost = 900, Clans = "c" });
            Assert.Equal("The Year of the Fall of Sargot", YearReview.Title(book, 1093));
            Assert.Contains(YearReview.Lines(book, 1093, "c"), each => each.Contains("Your house"));
            Assert.Equal("The Quiet Year", YearReview.Title(book, 1094));

            book.Realms["k"] = new RealmName { Id = "k", Name = "Khuzaits" };
            book.Standings.Add(new RealmStanding { Day = 1093 * 84, Realm = "k", Fiefs = 10 });
            book.Standings.Add(new RealmStanding { Day = 1094 * 84, Realm = "k", Fiefs = 7 });
            Assert.Contains("The Khuzaits lost 3 fiefs.", YearReview.Lines(book, 1093, "c"));
        }

        [Fact]
        public void The_keepsake_page_holds_every_entry_and_no_foreign_markup()
        {
            var book = Sample();
            book.Add(91840, ChronicleKind.Death, 90, "", "<script>alert('x')</script> died.");
            var page = BookPage.Html(book, "The Chronicle of Calradia", "clan_a", "player_1", 91850);
            Assert.Contains("War came again.", page);
            Assert.Contains("Haqan the Bold", page);
            Assert.DoesNotContain("<script", page);
            Assert.Contains("&lt;script&gt;", page);
            Assert.DoesNotContain("http", page); // it needs nothing from anywhere
        }

        [Fact]
        public void A_name_is_carried_by_three_lords_at_most_and_a_free_seat_is_given_on()
        {
            var book = new Chronicle();
            for (var i = 0; i < 6; i++)
            {
                var lord = book.Lord("lord_" + i, "Lord " + i);
                lord[Deed.Captives] = 8 + i;
            }

            Epithets.GiveAll(book.Lords.Values);
            Assert.Equal(new[] { "lord_3", "lord_4", "lord_5" }, book.Lords.Values.Where(each => each.Epithet == "wolf").Select(each => each.Id).OrderBy(each => each));

            // Who comes later has to wait, however good; who carries a name trades it for a greater one only.
            book.Lords["lord_0"][Deed.Captives] = 40;
            Epithets.GiveAll(book.Lords.Values);
            Assert.Equal("", book.Lords["lord_0"].Epithet);
            book.Lords["lord_4"][Deed.Taken] = 6;
            Epithets.GiveAll(book.Lords.Values);
            Assert.Equal("conqueror", book.Lords["lord_4"].Epithet);
            Epithets.GiveAll(book.Lords.Values);
            Assert.Equal("wolf", book.Lords["lord_0"].Epithet);
            Assert.Equal("wolf", book.Lords["lord_3"].Epithet);
        }

        [Fact]
        public void The_daily_news_are_the_last_year_the_newest_name_and_whether_the_player_has_read()
        {
            Assert.Equal(0, ChronicleNews.Read("").LastYear);
            Assert.Equal(0, ChronicleNews.Read(ChronicleNews.Of(new Chronicle(), "me").Write()).LastYear);
            var book = new Chronicle { Begun = 90000 };
            book.YearTitles[1084] = "The Year of the Wolf";
            book.YearTitles[1085] = "The Year of Two Crowns";
            book.Readers.Add("me");
            book.Add(90001, ChronicleKind.Legend, 50, "", "They have begun to call Ira the Bold.");
            book.Add(90002, ChronicleKind.War, 50, "", "War.");
            var news = ChronicleNews.Read(ChronicleNews.Of(book, "me").Write());
            Assert.True(news.HasRead);
            Assert.Equal(1085, news.LastYear);
            Assert.Equal("The Year of Two Crowns", news.LastTitle);
            Assert.Equal("They have begun to call Ira the Bold.", news.Tidings);
            Assert.False(ChronicleNews.Of(book, "somebody else").HasRead);
        }

        [Theory]
        [InlineData(890, 14, 300, false)] // a hunt
        [InlineData(385, 44, 300, false)]
        [InlineData(1521, 256, 300, true)]
        [InlineData(200, 90, 300, false)]
        [InlineData(80, 30, 100, true)] // with a player in it
        [InlineData(90, 12, 100, false)]
        public void A_battle_needs_two_sides_that_count(int attackers, int defenders, int least, bool worth)
            => Assert.Equal(worth, new BattleFacts { Attackers = attackers, Defenders = defenders }.IsWorthAName(least));

        [Fact]
        public void Years_with_the_same_kind_of_news_get_different_titles()
        {
            var book = new Chronicle();
            for (var year = 1084; year < 1090; year++)
            {
                for (var i = 0; i < 12; i++) book.Add(ChronicleDate.FirstDay(year) + i, ChronicleKind.Wedding, 22, "", "A and B were wed (" + i + ").");
                book.YearTitles[year] = YearReview.Title(book, year);
            }

            Assert.Equal(6, book.YearTitles.Values.Distinct().Count());
            Assert.Contains("There were 12 weddings.", YearReview.Lines(book, 1085, ""));
        }

        [Fact]
        public void Players_take_nobodys_place_and_a_byname_is_enough()
        {
            var book = new Chronicle();
            for (var i = 0; i < 5; i++) book.Lord("lord_" + i, "Lord " + i)[Deed.Captives] = 10 + i;
            book.Lords["lord_4"].Seatless = book.Lords["lord_3"].Seatless = true;
            book.Lord("lord_9", "Llum of the Wolfskins")[Deed.Captives] = 50;
            Epithets.GiveAll(book.Lords.Values);
            Assert.Equal(5, book.Lords.Values.Count(each => each.Epithet == "wolf"));
            Assert.Equal("", book.Lords["lord_9"].Epithet);
        }

        [Fact]
        public void Every_sentence_of_a_battle_begins_with_a_capital()
        {
            for (var day = 0; day < 60; day++)
            {
                var facts = new BattleFacts { Day = day, Place = "Sargot", AttackerRealm = "Khuzaits", DefenderRealm = "Looters", Attackers = 400, Defenders = 90 + day, AttackersLost = day % 3, DefendersLost = 80, AttackerWon = day % 2 == 0 };
                Assert.DoesNotMatch(@"[.] \p{Ll}", BattleProse.Tell(facts, "the Battle of Sargot"));
            }
        }

        [Theory]
        [InlineData("Comnos", "clan Comnos")]
        [InlineData("Phorys' Clan", "house of Phorys")]
        [InlineData("Nal's Clan", "house of Nal")]
        [InlineData("Sargot's rebels", "rebels of Sargot")]
        [InlineData("", "")]
        public void A_clan_without_a_realm_is_told_of_in_words(string name, string expected) => Assert.Equal(expected, BattleProse.House(name));

        [Fact]
        public void A_wedding_names_a_shared_realm_once()
        {
            Assert.Equal("Ira of the Aserai and Olek of the Sturgians were wed.", BattleProse.Wedding("Ira", "Aserai", "Olek", "Sturgians", 3));
            Assert.StartsWith("Ira and Olek of the Aserai ", BattleProse.Wedding("Ira", "Aserai", "Olek", "Aserai", 3));
        }

        [Fact]
        public void Fireworks_burst_stay_within_their_budget_and_burn_out()
        {
            var show = new FireworkShow(7, 1920, 1080);
            var most = 0;
            var bursts = 0;
            for (var i = 0; i < 60 * 12; i++)
            {
                show.Step(1 / 60f, 3f);
                most = Math.Max(most, show.Sparks.Count);
                bursts += show.TakeBursts();
                Assert.All(show.Sparks, each => Assert.InRange(each.Light, 0f, 1f));
            }

            Assert.InRange(bursts, 15, 60);
            Assert.InRange(most, 150, FireworkShow.MostSparks);
            for (var i = 0; i < 60 * 6; i++) show.Step(1 / 60f, 0f);
            Assert.True(show.IsOver);
        }
    }
}
