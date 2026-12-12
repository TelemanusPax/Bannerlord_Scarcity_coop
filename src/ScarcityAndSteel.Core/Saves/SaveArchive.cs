using System;

namespace ScarcityAndSteel.Core.Saves
{
    /// <summary>
    /// Reads the game's save archive format (TaleWorlds.SaveSystem's ArchiveSerializer and ArchiveDeserializer), to
    /// read saves that format cannot (DECISIONS S13). An archive is a folder count (int32), the folders (each a 3-byte
    /// parent id, a 3-byte id, a 3-byte local id and an extension byte), an entry count (int32) and the entries (each a
    /// 3-byte folder id, a 3-byte id, an extension byte, an int16 length and that many bytes of data). Integers are
    /// little-endian and a 3-byte 0xFFFFFF reads as -1.
    ///
    /// The game writes an entry's length as (short)data.Length but writes all of its data, so an entry over 32,767
    /// bytes breaks everything after it, and the game then fails to load the save ("Array dimensions exceeded
    /// supported range."). Only a string can be that long: each saved string is one entry of the string archive, an
    /// int32 byte count and the UTF-8 bytes. <see cref="Recover"/> reads such an entry whole when its own byte count
    /// fits what the 16-bit field kept, and accepts the result only if the whole archive then reads to its last byte.
    /// </summary>
    public static class SaveArchive
    {
        /// <summary>The longest entry the format can describe: its length field is an int16.</summary>
        public const int MaxEntryBytes = short.MaxValue;

        private const int FolderBytes = 10;
        private const int EntryHeaderBytes = 9;

        /// <summary>A folder record, in file order.</summary>
        public struct Folder
        {
            public int ParentGlobalId;
            public int GlobalId;
            public int LocalId;
            public byte Extension;
        }

        /// <summary>An entry record and where its data lies in the archive.</summary>
        public struct Entry
        {
            public int FolderId;
            public int Id;
            public byte Extension;
            public int Offset;
            public int Length;
        }

        /// <summary>An archive read to its last byte.</summary>
        public sealed class Layout
        {
            public Folder[] Folders;
            public Entry[] Entries;

            /// <summary>Entries read whole although their 16-bit length field was cut short.</summary>
            public int Repaired;

            /// <summary>Length of the longest repaired entry, in bytes.</summary>
            public int LongestRepaired;
        }

        /// <summary>
        /// True when the archive reads to its last byte with the lengths as written, as the game reads it. Allocates
        /// nothing: the game reads tens of thousands of archives per save.
        /// </summary>
        public static bool ReadsAsWritten(byte[] data)
        {
            if (data == null || data.Length < 8) return false;
            int folderCount = BitConverter.ToInt32(data, 0);
            int position = 4;
            if (folderCount < 0 || folderCount > (data.Length - position) / FolderBytes) return false;
            position += folderCount * FolderBytes;
            if (position + 4 > data.Length) return false;
            int entryCount = BitConverter.ToInt32(data, position);
            position += 4;
            if (entryCount < 0 || entryCount > (data.Length - position) / EntryHeaderBytes) return false;
            for (int i = 0; i < entryCount; i++)
            {
                if (position + EntryHeaderBytes > data.Length) return false;
                short written = BitConverter.ToInt16(data, position + 7);
                position += EntryHeaderBytes;
                if (written < 0 || written > data.Length - position) return false;
                position += written;
            }

            return position == data.Length;
        }

        /// <summary>The archive as the game reads it; null when the game can't read it.</summary>
        public static Layout Read(byte[] data)
        {
            return Parse(data, false);
        }

        /// <summary>The text of a string entry (its int32 byte count, then UTF-8); null when the entry isn't one.</summary>
        public static string ReadString(byte[] data, Entry entry)
        {
            if (StringEntryLength(data, entry.Offset, entry.Length) != entry.Length) return null;
            return System.Text.Encoding.UTF8.GetString(data, entry.Offset + 4, entry.Length - 4);
        }

        /// <summary>
        /// The archive read with string entries over the format's limit taken whole; null when it doesn't read to its
        /// last byte that way either, or when nothing needed repairing (the game reads it as it is).
        /// </summary>
        public static Layout Recover(byte[] data)
        {
            var layout = Parse(data, true);
            return layout != null && layout.Repaired > 0 && IsConsistent(layout) ? layout : null;
        }

        /// <summary>
        /// The length of a string entry starting at <paramref name="offset"/>: 4 plus its int32 byte count, or -1 when
        /// the bytes there can't be a string entry that fits in <paramref name="available"/> bytes.
        /// </summary>
        public static int StringEntryLength(byte[] data, int offset, int available)
        {
            if (data == null || offset < 0 || available < 4 || offset + 4 > data.Length) return -1;
            int count = BitConverter.ToInt32(data, offset);
            if (count < 0 || count > available - 4) return -1;
            return 4 + count;
        }

        /// <summary>Every folder and entry of the layout belongs to a folder it lists (or to the root, -1).</summary>
        public static bool IsConsistent(Layout layout)
        {
            if (layout?.Folders == null || layout.Entries == null) return false;
            var ids = new System.Collections.Generic.HashSet<int>();
            foreach (var folder in layout.Folders)
                if (!ids.Add(folder.GlobalId)) return false;
            foreach (var folder in layout.Folders)
                if (folder.ParentGlobalId != -1 && !ids.Contains(folder.ParentGlobalId)) return false;
            foreach (var entry in layout.Entries)
                if (entry.FolderId != -1 && !ids.Contains(entry.FolderId)) return false;
            return true;
        }

        private static Layout Parse(byte[] data, bool recover)
        {
            if (data == null || data.Length < 8) return null;
            int position = 0;
            int folderCount = ReadInt(data, ref position);
            if (folderCount < 0 || folderCount > (data.Length - position) / FolderBytes) return null;
            var folders = new Folder[folderCount];
            for (int i = 0; i < folderCount; i++)
            {
                folders[i].ParentGlobalId = Read3ByteInt(data, ref position);
                folders[i].GlobalId = Read3ByteInt(data, ref position);
                folders[i].LocalId = Read3ByteInt(data, ref position);
                folders[i].Extension = data[position++];
            }

            if (position + 4 > data.Length) return null;
            int entryCount = ReadInt(data, ref position);
            if (entryCount < 0 || entryCount > (data.Length - position) / EntryHeaderBytes) return null;
            var layout = new Layout { Folders = folders, Entries = new Entry[entryCount] };
            for (int i = 0; i < entryCount; i++)
            {
                if (position + EntryHeaderBytes > data.Length) return null;
                var entry = new Entry
                {
                    FolderId = Read3ByteInt(data, ref position),
                    Id = Read3ByteInt(data, ref position),
                    Extension = data[position++],
                };
                short written = BitConverter.ToInt16(data, position);
                position += 2;
                int available = data.Length - position;
                int length = written;
                if (recover)
                {
                    int whole = StringEntryLength(data, position, available);
                    if (whole > MaxEntryBytes && unchecked((short)whole) == written)
                    {
                        length = whole;
                        layout.Repaired++;
                        layout.LongestRepaired = Math.Max(layout.LongestRepaired, whole);
                    }
                }

                if (length < 0 || length > available) return null;
                entry.Offset = position;
                entry.Length = length;
                layout.Entries[i] = entry;
                position += length;
            }

            return position == data.Length ? layout : null;
        }

        private static int ReadInt(byte[] data, ref int position)
        {
            int value = BitConverter.ToInt32(data, position);
            position += 4;
            return value;
        }

        /// <summary>The game's Read3ByteInt: three little-endian bytes, with 0xFFFFFF read as -1.</summary>
        private static int Read3ByteInt(byte[] data, ref int position)
        {
            byte a = data[position], b = data[position + 1], c = data[position + 2];
            position += 3;
            if (a == 0xFF && b == 0xFF && c == 0xFF) return -1;
            return a | (b << 8) | (c << 16);
        }
    }
}
