using System.Linq;
using ScarcityAndSteel.Core.Coop;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    public class SnsWireTests
    {
        private static SnsWireMessage Message(SnsWireKind kind, string body, string topic = "food.slaughter", string key = "town_V1")
            => new SnsWireMessage { Kind = kind, Id = "a7", Topic = topic, Key = key, Body = body };

        [Fact]
        public void A_short_message_is_one_line_that_reads_back()
        {
            var lines = SnsWire.Encode(Message(SnsWireKind.Request, "0.25"));
            Assert.Single(lines);
            Assert.StartsWith("[snsnet:R:a7:1/1]", lines[0]);
            Assert.True(SnsWire.TryDecode(lines[0], out var part));
            var whole = new SnsWire.Reassembler().Add(part);
            Assert.Equal(SnsWireKind.Request, whole.Kind);
            Assert.Equal("a7", whole.Id);
            Assert.Equal("food.slaughter", whole.Topic);
            Assert.Equal("town_V1", whole.Key);
            Assert.Equal("0.25", whole.Body);
        }

        [Fact]
        public void Separators_brackets_line_breaks_and_wide_characters_survive()
        {
            const string body = "a|b]c[d%e:f\ng\r\th Ж中 end";
            var lines = SnsWire.Encode(Message(SnsWireKind.State, body, "wa|rs", "k:ey"));
            Assert.All(lines, line => Assert.DoesNotContain(line, c => c < ' '));
            Assert.True(SnsWire.TryDecode(lines.Single(), out var part));
            var whole = new SnsWire.Reassembler().Add(part);
            Assert.Equal(body, whole.Body);
            Assert.Equal("wa|rs", whole.Topic);
            Assert.Equal("k:ey", whole.Key);
        }

        [Fact]
        public void A_long_body_is_split_within_the_limit_and_joined_in_any_order()
        {
            var body = string.Concat(Enumerable.Range(0, 400).Select(i => "row" + i + "|xЖ;"));
            var lines = SnsWire.Encode(Message(SnsWireKind.State, body));
            Assert.True(lines.Count > 5);
            Assert.All(lines, line => Assert.True(line.Length <= SnsWire.MaxLength, line.Length.ToString()));

            var joiner = new SnsWire.Reassembler();
            SnsWireMessage whole = null;
            foreach (var line in Enumerable.Reverse(lines))
            {
                Assert.True(SnsWire.TryDecode(line, out var part));
                var done = joiner.Add(part);
                if (done != null) whole = done;
            }

            Assert.NotNull(whole);
            Assert.Equal(body, whole.Body);
        }

        [Fact]
        public void An_empty_body_is_one_line()
        {
            var lines = SnsWire.Encode(Message(SnsWireKind.Answer, ""));
            Assert.True(SnsWire.TryDecode(lines.Single(), out var part));
            Assert.Equal("", new SnsWire.Reassembler().Add(part).Body);
        }

        [Theory]
        [InlineData("hello")]
        [InlineData("[sns:grant:x]")]
        [InlineData("[sns:skill:abc]")]
        [InlineData("[snsnet:X:a:1/1]t|k|b")]
        [InlineData("[snsnet:R:a:2/1]t|k|b")]
        [InlineData("[snsnet:R:a:1/1]t|k")]
        [InlineData("[snsnet:R:a:1/1]t|k|%Z1")]
        public void Other_chat_and_malformed_lines_are_not_messages(string text)
        {
            var ok = SnsWire.TryDecode(text, out var part);
            if (ok) ok = new SnsWire.Reassembler().Add(part) != null;
            Assert.False(ok);
        }

        [Fact]
        public void A_topic_too_long_for_one_line_is_refused()
            => Assert.Null(SnsWire.Encode(Message(SnsWireKind.Request, "1", new string('t', 300))));
    }
}
