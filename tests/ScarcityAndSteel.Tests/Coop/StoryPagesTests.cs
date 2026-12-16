using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Coop;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    public class StoryPagesTests
    {
        private static StoryPage Page(string heading) => new StoryPage { Heading = heading, Text = "Text of " + heading, Button = "Continue" };

        private static List<string> Headings(List<StoryPage> pages) => pages.Select(p => p.Heading).ToList();

        [Fact]
        public void A_page_arrives_as_it_was_made()
        {
            var page = new StoryPage
            {
                Category = "War Chronicle",
                Heading = "A heading with \\ and Khazad-dûm",
                Text = "First line.\nSecond | line [of] text: 100%.",
                Image = "Event.some_picture",
                Button = "Continue",
                Banner = null,
                Lines = new List<string> { "one", string.Empty, "three\\n" },
                Effects = new List<StoryPageEffect>
                {
                    new StoryPageEffect { Target = "A realm", Label = "Recruits", Value = "+10%", Lasts = null },
                    new StoryPageEffect { Target = string.Empty, Label = "Prices", Value = "-5%", Lasts = "20 days" },
                },
                EffectsLast = "For 20 days",
                EffectsNote = null,
            };

            Assert.True(StoryPageCodec.TryRead(StoryPageCodec.Write(3, new[] { page }), out var last, out var pages, out var problem), problem);
            Assert.Equal(3, last);
            var read = Assert.Single(pages);
            Assert.Equal(page.Category, read.Category);
            Assert.Equal(page.Heading, read.Heading);
            Assert.Equal(page.Text, read.Text);
            Assert.Equal(page.Image, read.Image);
            Assert.Equal(page.Button, read.Button);
            Assert.Null(read.Banner);
            Assert.Equal(page.Lines, read.Lines);
            Assert.Equal(2, read.Effects.Count);
            Assert.Equal("A realm", read.Effects[0].Target);
            Assert.Null(read.Effects[0].Lasts);
            Assert.Equal(string.Empty, read.Effects[1].Target);
            Assert.Equal("20 days", read.Effects[1].Lasts);
            Assert.Equal("For 20 days", read.EffectsLast);
            Assert.Null(read.EffectsNote);
        }

        [Fact]
        public void A_page_without_lines_and_effects_stays_without_them()
        {
            Assert.True(StoryPageCodec.TryRead(StoryPageCodec.Write(1, new[] { Page("plain") }), out _, out var pages, out _));
            Assert.Null(pages[0].Lines);
            Assert.Null(pages[0].Effects);
        }

        [Fact]
        public void Pages_survive_the_way_over_the_chat()
        {
            var text = StoryPageCodec.Write(8, Enumerable.Range(1, 8).Select(i => new StoryPage { Heading = "Ж" + i, Text = new string('ö', 700) + "\n" + i }));
            var lines = SnsWire.Encode(new SnsWireMessage { Kind = SnsWireKind.State, Id = "1", Topic = "story.pages", Key = "0", Body = text });
            Assert.NotNull(lines);
            var joiner = new SnsWire.Reassembler();
            SnsWireMessage whole = null;
            foreach (var line in lines)
            {
                Assert.True(SnsWire.TryDecode(line, out var part));
                whole = joiner.Add(part) ?? whole;
            }

            Assert.Equal(text, whole.Body);
        }

        [Fact]
        public void Somebody_who_just_joined_learns_where_the_story_stands_and_gets_only_later_pages()
        {
            var log = new StoryPageLog();
            log.Add(Page("before 1"));
            log.Add(Page("before 2"));
            var reader = new StoryPageReader();
            Assert.Equal(StoryPageLog.JustJoined, reader.Ask);
            Assert.Empty(reader.Take(log.Answer(reader.Ask), out _));
            Assert.Equal("2", reader.Ask);

            Assert.Empty(reader.Take(log.Answer(reader.Ask), out _));
            log.Add(Page("after 1"));
            log.Add(Page("after 2"));
            Assert.Equal(new[] { "after 1", "after 2" }, Headings(reader.Take(log.Answer(reader.Ask), out _)));
            Assert.Equal("4", reader.Ask);
            Assert.Empty(reader.Take(log.Answer(reader.Ask), out _));
        }

        [Fact]
        public void The_first_page_reaches_a_player_who_joined_before_it()
        {
            var log = new StoryPageLog();
            var reader = new StoryPageReader();
            Assert.Empty(reader.Take(log.Answer(reader.Ask), out _));
            Assert.Equal("0", reader.Ask);
            log.Add(Page("first"));
            Assert.Equal(new[] { "first" }, Headings(reader.Take(log.Answer(reader.Ask), out _)));
        }

        [Fact]
        public void The_same_answer_twice_shows_a_page_once()
        {
            var log = new StoryPageLog();
            var reader = new StoryPageReader();
            reader.Take(log.Answer(reader.Ask), out _);
            log.Add(Page("one"));
            var answer = log.Answer("0");
            log.Add(Page("two"));
            var both = log.Answer("0");
            Assert.Equal(new[] { "one" }, Headings(reader.Take(answer, out _)));
            Assert.Empty(reader.Take(answer, out _));
            Assert.Equal(new[] { "two" }, Headings(reader.Take(both, out _)));
            Assert.Equal("2", reader.Ask);
            Assert.Empty(reader.Take(answer, out _));
            Assert.Equal("2", reader.Ask);
        }

        [Fact]
        public void Only_the_last_pages_are_kept()
        {
            var log = new StoryPageLog();
            var reader = new StoryPageReader();
            reader.Take(log.Answer(reader.Ask), out _);
            for (var i = 1; i <= StoryPageLog.Kept + 3; i++) log.Add(Page("page " + i));
            var shown = Headings(reader.Take(log.Answer(reader.Ask), out _));
            Assert.Equal(StoryPageLog.Kept, shown.Count);
            Assert.Equal("page 4", shown[0]);
            Assert.Equal("page " + (StoryPageLog.Kept + 3), shown[shown.Count - 1]);
        }

        [Theory]
        [InlineData("99")]
        [InlineData("-1")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("x")]
        public void A_number_the_host_doesnt_know_gets_no_pages(string seen)
        {
            var log = new StoryPageLog();
            log.Add(Page("one"));
            Assert.True(StoryPageCodec.TryRead(log.Answer(seen), out var last, out var pages, out _));
            Assert.Equal(1, last);
            Assert.Empty(pages);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("sns_pages 2 1\n")]
        [InlineData("sns_pages 1 x\n")]
        [InlineData("sns_pages 1 1\nheading without a page\n")]
        [InlineData("sns_pages 1 1\npage\nline before the lines\n")]
        [InlineData("sns_pages 1 1\npage\ntarget without an effect\n")]
        [InlineData("sns_pages 1 1\npage\nsomething new\n")]
        [InlineData("sns_pages 1 0\npage\nheading x\n")]
        public void Anything_else_is_refused_and_changes_nothing(string text)
        {
            var reader = new StoryPageReader();
            Assert.Null(reader.Take(text, out var problem));
            Assert.False(string.IsNullOrEmpty(problem));
            Assert.Equal(StoryPageLog.JustJoined, reader.Ask);
        }

        [Fact]
        public void After_leaving_everything_starts_anew()
        {
            var log = new StoryPageLog();
            var reader = new StoryPageReader();
            log.Add(Page("one"));
            reader.Take(log.Answer(reader.Ask), out _);
            reader.Clear();
            log.Clear();
            Assert.Equal(StoryPageLog.JustJoined, reader.Ask);
            Assert.Equal(0, log.Last);
            Assert.True(StoryPageCodec.TryRead(log.Answer("0"), out var last, out var pages, out _));
            Assert.Equal(0, last);
            Assert.Empty(pages);
        }
    }
}
