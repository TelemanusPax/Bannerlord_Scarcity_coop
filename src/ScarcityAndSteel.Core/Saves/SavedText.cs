using System;
using System.Collections.Generic;
using System.Text;

namespace ScarcityAndSteel.Core.Saves
{
    /// <summary>
    /// Long text saved in pieces (DECISIONS S12). The mod keeps each feature's campaign state as one text under a
    /// versioned key (S9), and the game's save format describes each saved string's size in 16 bits, so a text over
    /// 32,767 bytes (its 4-byte count included) breaks the save (<see cref="SaveArchive"/>). The volunteer refill
    /// schedule of the campaign that found this was 196,456 bytes at day 177. Text that fits in one saved string is
    /// saved as one, exactly as before 1.5.0; longer text is saved as pieces of at most <see cref="PieceChars"/>
    /// characters: the first under the feature's own key, the number of pieces under <see cref="CountKey"/> and the rest
    /// under <see cref="PartKey"/>. A save without the count holds the whole text under the key.
    /// </summary>
    public static class SavedText
    {
        /// <summary>
        /// Characters per piece. A UTF-16 character takes at most 3 bytes in UTF-8 (a surrogate pair, two characters,
        /// takes 4), so a piece is at most 24,000 bytes, well inside the format's 32,763 for a string's bytes.
        /// </summary>
        public const int PieceChars = 8000;

        /// <summary>Most bytes a saved string may have, after its 4-byte count, for the save to stay readable.</summary>
        public const int MaxStringBytes = SaveArchive.MaxEntryBytes - 4;

        /// <summary>The key holding the number of pieces (written only when there is more than one).</summary>
        public static string CountKey(string key) => key + "#parts";

        /// <summary>The key of piece <paramref name="index"/> (1 and up; piece 0 is under the key itself).</summary>
        public static string PartKey(string key, int index) => key + "#" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// The text as saved: itself when it fits in one saved string (null and empty included), else its pieces
        /// (<see cref="Chunk"/>). Only text that would break the save is split, so saves stay readable by older versions
        /// wherever they could be.
        /// </summary>
        public static List<string> Split(string text)
        {
            return FitsOneString(text) ? new List<string> { text } : Chunk(text, PieceChars);
        }

        /// <summary>
        /// The text in pieces of at most <paramref name="pieceChars"/> characters, never splitting a surrogate pair.
        /// Null and empty text give one piece, itself.
        /// </summary>
        public static List<string> Chunk(string text, int pieceChars)
        {
            var pieces = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                pieces.Add(text);
                return pieces;
            }

            pieceChars = Math.Max(2, pieceChars);
            int start = 0;
            while (start < text.Length)
            {
                int length = Math.Min(pieceChars, text.Length - start);
                if (start + length < text.Length && char.IsHighSurrogate(text[start + length - 1])) length--;
                pieces.Add(text.Substring(start, length));
                start += length;
            }

            return pieces;
        }

        /// <summary>The pieces joined back; null when there are none or the first is null.</summary>
        public static string Join(IReadOnlyList<string> pieces)
        {
            if (pieces == null || pieces.Count == 0 || pieces[0] == null) return null;
            if (pieces.Count == 1) return pieces[0];
            var builder = new StringBuilder();
            foreach (var piece in pieces) builder.Append(piece);
            return builder.ToString();
        }

        /// <summary>True when the text fits in one saved string without breaking the save.</summary>
        public static bool FitsOneString(string text)
        {
            return text == null || Encoding.UTF8.GetByteCount(text) <= MaxStringBytes;
        }
    }
}
