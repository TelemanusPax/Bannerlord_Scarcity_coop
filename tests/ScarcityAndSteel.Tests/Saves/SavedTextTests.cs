using System;
using System.IO;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Saves;
using Xunit;

namespace ScarcityAndSteel.Tests.Saves
{
    public class SavedTextTests
    {
        [Fact]
        public void ShortNullAndEmptyTextStayOnePiece()
        {
            Assert.Equal(new string[] { null }, SavedText.Split(null));
            Assert.Equal(new[] { string.Empty }, SavedText.Split(string.Empty));
            Assert.Equal(new[] { "food1;T,a" }, SavedText.Split("food1;T,a"));
            Assert.Equal(new string[] { null }, SavedText.Chunk(null, 10));
            Assert.Equal(new[] { "ab", "cd", "e" }, SavedText.Chunk("abcde", 2));
        }

        [Fact]
        public void TextThatFitsOneStringIsSavedWholeAsBefore()
        {
            // The settings (about 11,400 characters) and the culture state (about 27,500) stay one string, as in 1.4.0.
            var text = new string('s', SavedText.MaxStringBytes);
            Assert.Equal(new[] { text }, SavedText.Split(text));
            var euros = new string('\u20AC', SavedText.MaxStringBytes / 3);
            Assert.Equal(new[] { euros }, SavedText.Split(euros));
        }

        [Fact]
        public void LongTextSplitsAndJoinsBackExactly()
        {
            var text = string.Concat(Enumerable.Range(0, 40000).Select(i => (char)('a' + i % 26)));
            var pieces = SavedText.Split(text);
            Assert.Equal(new[] { 8000, 8000, 8000, 8000, 8000 }, pieces.Select(p => p.Length));
            Assert.Equal(text, SavedText.Join(pieces));
            Assert.Equal(new[] { 8000, 8000, 8000, 8000, 8000, 1 }, SavedText.Split(text + "z").Select(p => p.Length));
        }

        [Fact]
        public void ASurrogatePairIsNeverSplit()
        {
            var text = new string('a', 7999) + "\uD83D\uDE00" + new string('b', 10);
            var pieces = SavedText.Chunk(text, 8000);
            Assert.Equal(7999, pieces[0].Length);
            Assert.StartsWith("\uD83D\uDE00", pieces[1]);
            Assert.Equal(text, SavedText.Join(pieces));
        }

        [Fact]
        public void EveryPieceFitsTheSaveFormatEvenInTheWorstCase()
        {
            // Three UTF-8 bytes per character, and four-byte surrogate pairs mixed in.
            var text = string.Concat(Enumerable.Range(0, 60000).Select(i => i % 5 == 0 ? "\uD83D\uDE00" : "\u20AC"));
            var pieces = SavedText.Split(text);
            Assert.True(pieces.Count > 1);
            Assert.All(pieces, p => Assert.True(SavedText.FitsOneString(p), "piece of " + Encoding.UTF8.GetByteCount(p) + " bytes"));
            Assert.Equal(text, SavedText.Join(pieces));
        }

        [Fact]
        public void TheRefillScheduleOfALongCampaignNeedsPieces()
        {
            var schedule = "v1;" + string.Join(";", Enumerable.Range(0, 1200).Select(n => "CharacterObject_" + n + "|" +
                string.Join(",", Enumerable.Range(0, 30).Select(s => (91282 + s).ToString()))));
            Assert.False(SavedText.FitsOneString(schedule));
            Assert.All(SavedText.Split(schedule), p => Assert.True(SavedText.FitsOneString(p)));
        }

        [Fact]
        public void KeysAndJoinEdges()
        {
            Assert.Equal("sns_refill_due_v1#parts", SavedText.CountKey("sns_refill_due_v1"));
            Assert.Equal("sns_refill_due_v1#2", SavedText.PartKey("sns_refill_due_v1", 2));
            Assert.Null(SavedText.Join(null));
            Assert.Null(SavedText.Join(new string[0]));
            Assert.Null(SavedText.Join(new string[] { null, "x" }));
            Assert.Equal(32763, SavedText.MaxStringBytes);
            Assert.True(SavedText.FitsOneString(new string('x', 32763)));
            Assert.False(SavedText.FitsOneString(new string('x', 32764)));
        }

        /// <summary>
        /// Every behaviour saves its text through SavedTextStore: a direct dataStore.SyncData of a long string is what
        /// broke saves up to 1.4.0 (DECISIONS S12). Reads the mod's source, which the tests can't load without the game.
        /// </summary>
        [Fact]
        public void NoBehaviourSavesTextOutsideTheStore()
        {
            string source = null;
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ScarcityAndSteel.sln")))
                {
                    source = Path.Combine(dir.FullName, "src", "ScarcityAndSteel");
                    break;
                }
            }

            Assert.NotNull(source);
            var direct = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith("SavedTextStore.cs", StringComparison.Ordinal))
                .Where(f => File.ReadAllText(f).Contains(".SyncData("))
                .Select(Path.GetFileName)
                .ToList();
            Assert.True(direct.Count == 0, "Direct SyncData calls (use SavedTextStore.Sync): " + string.Join(", ", direct));
            var users = Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                .Count(f => File.ReadAllText(f).Contains("SavedTextStore.Sync("));
            Assert.True(users >= 7, "Expected the seven behaviours that save text; found " + users + " files.");
        }
    }
}
