using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Saves;
using Xunit;

namespace ScarcityAndSteel.Tests.Saves
{
    public class SaveArchiveTests
    {
        /// <summary>Writes an archive the way the game's ArchiveSerializer does, 16-bit length cut included.</summary>
        private sealed class GameArchiveWriter
        {
            private readonly List<(int Parent, int Global, int Local, byte Ext)> _folders = new List<(int, int, int, byte)>();
            private readonly List<(int Folder, int Id, byte Ext, byte[] Data)> _entries = new List<(int, int, byte, byte[])>();

            public GameArchiveWriter Folder(int parent, int global, int local, byte ext)
            {
                _folders.Add((parent, global, local, ext));
                return this;
            }

            public GameArchiveWriter Entry(int folder, int id, byte ext, byte[] data)
            {
                _entries.Add((folder, id, ext, data));
                return this;
            }

            public GameArchiveWriter String(int folder, int id, string text) => Entry(folder, id, 10, StringBytes(text));

            public byte[] Bytes()
            {
                var stream = new MemoryStream();
                var writer = new BinaryWriter(stream);
                writer.Write(_folders.Count);
                foreach (var f in _folders)
                {
                    Write3(writer, f.Parent);
                    Write3(writer, f.Global);
                    Write3(writer, f.Local);
                    writer.Write(f.Ext);
                }

                writer.Write(_entries.Count);
                foreach (var e in _entries)
                {
                    Write3(writer, e.Folder);
                    Write3(writer, e.Id);
                    writer.Write(e.Ext);
                    writer.Write(unchecked((short)e.Data.Length));
                    writer.Write(e.Data);
                }

                return stream.ToArray();
            }

            private static void Write3(BinaryWriter writer, int value)
            {
                writer.Write((byte)(value & 0xFF));
                writer.Write((byte)((value >> 8) & 0xFF));
                writer.Write((byte)((value >> 16) & 0xFF));
            }
        }

        /// <summary>A saved string's entry data: int32 byte count and the UTF-8 bytes (the game's WriteString).</summary>
        private static byte[] StringBytes(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            return BitConverter.GetBytes(bytes.Length).Concat(bytes).ToArray();
        }

        private static string Text(int length, char fill = 'x') => new string(fill, length);

        private static GameArchiveWriter Strings(params string[] texts)
        {
            var writer = new GameArchiveWriter().Folder(-1, 0, -1, 4);
            for (int i = 0; i < texts.Length; i++) writer.String(0, i, texts[i]);
            return writer;
        }

        [Fact]
        public void AnArchiveTheGameCanReadIsLeftToTheGame()
        {
            var data = Strings("Calradia", "v1;a|1,2,3", Text(32763)).Bytes();
            Assert.True(SaveArchive.ReadsAsWritten(data));
            Assert.Null(SaveArchive.Recover(data));
        }

        [Fact]
        public void AStringOverTheLimitIsReadWholeAndEverythingAfterItToo()
        {
            var big = "v1;" + Text(196457, '7');
            var data = Strings("before", big, "after", "last").Bytes();
            Assert.False(SaveArchive.ReadsAsWritten(data));

            var layout = SaveArchive.Recover(data);
            Assert.NotNull(layout);
            Assert.Equal(1, layout.Repaired);
            Assert.Equal(4 + 196460, layout.LongestRepaired);
            Assert.Equal(4, layout.Entries.Length);
            string Read(int i) => Encoding.UTF8.GetString(data, layout.Entries[i].Offset + 4, layout.Entries[i].Length - 4);
            Assert.Equal("before", Read(0));
            Assert.Equal(big, Read(1));
            Assert.Equal("after", Read(2));
            Assert.Equal("last", Read(3));
            Assert.Equal(new[] { 0, 1, 2, 3 }, layout.Entries.Select(e => e.Id));
        }

        [Fact]
        public void SeveralLongStringsAreAllRepaired()
        {
            var data = Strings(Text(70000), "middle", Text(40000, 'y'), Text(65536 + 100, 'z')).Bytes();
            var layout = SaveArchive.Recover(data);
            Assert.NotNull(layout);
            Assert.Equal(3, layout.Repaired);
            Assert.Equal(4 + 70000, layout.LongestRepaired);
        }

        [Fact]
        public void TheRootFolderIdReadsAsMinusOne()
        {
            var data = new GameArchiveWriter().Folder(-1, 5, -1, 4).String(-1, 7, Text(40000)).String(5, 8, "child").Bytes();
            var layout = SaveArchive.Recover(data);
            Assert.NotNull(layout);
            Assert.Equal(-1, layout.Folders[0].ParentGlobalId);
            Assert.Equal(5, layout.Folders[0].GlobalId);
            Assert.Equal(-1, layout.Folders[0].LocalId);
            Assert.Equal(-1, layout.Entries[0].FolderId);
            Assert.Equal(5, layout.Entries[1].FolderId);
        }

        [Fact]
        public void ATruncatedArchiveIsNotRepaired()
        {
            var data = Strings("a", Text(50000), "b").Bytes();
            var cut = data.Take(data.Length - 1).ToArray();
            Assert.False(SaveArchive.ReadsAsWritten(cut));
            Assert.Null(SaveArchive.Recover(cut));
        }

        [Fact]
        public void ALongEntryThatIsNotAStringIsNotRepaired()
        {
            var blob = Enumerable.Range(0, 50000).Select(i => (byte)(i * 7 + 3)).ToArray();
            var data = new GameArchiveWriter().Folder(-1, 0, -1, 4).Entry(0, 0, 1, blob).Bytes();
            Assert.False(SaveArchive.ReadsAsWritten(data));
            Assert.Null(SaveArchive.Recover(data));
        }

        [Fact]
        public void AnEntryInAMissingFolderIsNotRepaired()
        {
            var data = new GameArchiveWriter().Folder(-1, 0, -1, 4).String(3, 0, Text(40000)).Bytes();
            Assert.Null(SaveArchive.Recover(data));
        }

        [Fact]
        public void GarbageIsNeitherReadNorRepaired()
        {
            var random = new Random(5);
            for (int n = 0; n < 50; n++)
            {
                var data = new byte[random.Next(0, 400)];
                random.NextBytes(data);
                Assert.Null(SaveArchive.Recover(data));
            }

            Assert.False(SaveArchive.ReadsAsWritten(null));
            Assert.False(SaveArchive.ReadsAsWritten(new byte[3]));
        }

        [Fact]
        public void StringEntryLengthReadsTheByteCount()
        {
            var data = StringBytes("abc");
            Assert.Equal(7, SaveArchive.StringEntryLength(data, 0, data.Length));
            Assert.Equal(-1, SaveArchive.StringEntryLength(data, 0, 6));
            Assert.Equal(-1, SaveArchive.StringEntryLength(BitConverter.GetBytes(-1), 0, 4));
            Assert.Equal(-1, SaveArchive.StringEntryLength(null, 0, 4));
        }
    }
}
