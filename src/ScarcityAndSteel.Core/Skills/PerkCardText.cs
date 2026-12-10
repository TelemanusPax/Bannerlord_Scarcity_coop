using System;
using System.Collections.Generic;
using System.Text;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// Sizing of the perk cards on the skill tree. A card shows the perk's name and state in a top row and the game's
    /// own effect text (primary and secondary role effects) below it, so the card must be tall enough for the longest
    /// effect text of its skill. Gauntlet cannot report text heights back to a view model, so the window estimates the
    /// wrapped line count from the glyph widths of the font the description uses (Fira Sans Extra Condensed, which the
    /// game ships), the same way the game's text layout measures: (advance + 0.5) at the font's native size 32, scaled
    /// to the font size, words wrapped at spaces, over-long words broken. If an estimate falls short the game shrinks
    /// the text a little to fit the card (a text widget's default), so nothing is cut off.
    /// </summary>
    public static class PerkCardText
    {
        /// <summary>Font size of the description text (brush Sns.Tree.Perk.Desc).</summary>
        public const int FontSize = 16;

        /// <summary>
        /// Height of one description line at <see cref="FontSize"/>: the game's text layout steps lines by the font's
        /// base (29 at size 32) plus 5, scaled (34 / 2 = 17), plus a pixel of slack.
        /// </summary>
        public const int LineHeight = 18;

        /// <summary>Height of the card's top row (icon, name, state or button).</summary>
        public const int TopRowHeight = 38;

        /// <summary>Space below the description.</summary>
        public const int BottomPadding = 8;

        /// <summary>Space between the cards of neighbouring tiers.</summary>
        public const int Gap = 14;

        /// <summary>Fewest description lines a card leaves room for (keeps short skills from looking cramped).</summary>
        public const int MinLines = 2;

        /// <summary>Most description lines a card leaves room for (longer texts are shrunk by the game to fit).</summary>
        public const int MaxLines = 9;

        /// <summary>Native size of the font the advances below belong to.</summary>
        private const double NativeSize = 32;

        /// <summary>The game's text layout adds this to every advance (Text.ExtraPaddingHorizontal).</summary>
        private const double ExtraPadding = 0.5;

        /// <summary>Estimates come out this much wider than measured, so they err towards one line too many.</summary>
        private const double Safety = 1.04;

        /// <summary>XAdvance of ' ' (32) to '~' (126) in FiraSansExtraCondensed-Regular.fnt at size 32.</summary>
        private static readonly byte[] AsciiAdvance =
        {
            6, 7, 11, 13, 14, 22, 19, 6, 8, 8, 12, 13, 6, 10, 6, 13, 15, 11, 12, 13, 14, 13, 14, 11, 14, 14, 6, 6, 13, 13, 13, 12,
            27, 15, 16, 14, 17, 13, 12, 16, 17, 7, 8, 15, 12, 21, 17, 18, 15, 18, 16, 14, 13, 17, 15, 22, 14, 14, 13, 8, 13, 8, 14, 13,
            8, 14, 15, 12, 15, 14, 9, 13, 15, 7, 7, 13, 7, 22, 15, 15, 15, 15, 10, 12, 9, 15, 13, 19, 13, 13, 11, 8, 10, 8, 12
        };

        /// <summary>Advance assumed for other letters (Latin with accents, Cyrillic, Greek: 14.7 on average in the font).</summary>
        private const double OtherAdvance = 16;

        /// <summary>Advance assumed for CJK and other full-width characters (one em).</summary>
        private const double WideAdvance = 32;

        /// <summary>Card height for a description of <paramref name="lines"/> lines (clamped to <see cref="MinLines"/>-<see cref="MaxLines"/>).</summary>
        public static int CardHeight(int lines)
        {
            if (lines < MinLines) lines = MinLines;
            if (lines > MaxLines) lines = MaxLines;
            return TopRowHeight + lines * LineHeight + BottomPadding;
        }

        /// <summary>Distance between neighbouring tiers when the longest description of the skill has <paramref name="lines"/> lines.</summary>
        public static int Pitch(int lines) => CardHeight(lines) + Gap;

        /// <summary>Most lines any of <paramref name="texts"/> wraps into at <paramref name="width"/> pixels (0 for none).</summary>
        public static int MostLines(IEnumerable<string> texts, double width, double fontSize = FontSize)
        {
            var most = 0;
            if (texts == null) return 0;
            foreach (var text in texts)
            {
                var lines = WrappedLines(text, width, fontSize);
                if (lines > most) most = lines;
            }

            return most;
        }

        /// <summary>Width of one character at <paramref name="fontSize"/>, as the estimate counts it.</summary>
        public static double CharWidth(char c, double fontSize = FontSize)
        {
            double advance;
            if (c >= 32 && c <= 126) advance = AsciiAdvance[c - 32];
            else if (IsWide(c)) advance = WideAdvance;
            else advance = OtherAdvance;
            return (advance + ExtraPadding) * fontSize / NativeSize * Safety;
        }

        /// <summary>Width of a run of text on one line at <paramref name="fontSize"/>.</summary>
        public static double TextWidth(string text, double fontSize = FontSize)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            double width = 0;
            foreach (var c in text) width += CharWidth(c, fontSize);
            return width;
        }

        /// <summary>
        /// Lines <paramref name="text"/> wraps into in a column <paramref name="width"/> pixels wide: greedy word wrap at
        /// spaces, a new line at every '\n', words wider than the column broken where they overflow, and every CJK
        /// character a break opportunity of its own. 0 for empty text; at least 1 otherwise.
        /// </summary>
        public static int WrappedLines(string text, double width, double fontSize = FontSize)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            var total = 0;
            foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
                total += ParagraphLines(paragraph, width, fontSize);
            return total;
        }

        private static int ParagraphLines(string paragraph, double width, double fontSize)
        {
            var lines = 1;
            double line = 0;
            var space = CharWidth(' ', fontSize);
            foreach (var token in Words(paragraph))
            {
                var word = token.Key;
                var wordWidth = TextWidth(word, fontSize);
                var needed = line > 0 && token.Value ? space + wordWidth : wordWidth;
                if (line + needed <= width)
                {
                    line += needed;
                    continue;
                }

                if (line > 0)
                {
                    lines++;
                    line = 0;
                }

                if (wordWidth <= width)
                {
                    line = wordWidth;
                    continue;
                }

                // Break the word character by character.
                foreach (var c in word)
                {
                    var w = CharWidth(c, fontSize);
                    if (line > 0 && line + w > width)
                    {
                        lines++;
                        line = 0;
                    }

                    line += w;
                }
            }

            return lines;
        }

        /// <summary>
        /// Words of a paragraph: runs between spaces, with every wide (CJK) character a word of its own; each with
        /// whether a space separates it from the word before (wide characters follow each other without one).
        /// </summary>
        private static IEnumerable<KeyValuePair<string, bool>> Words(string paragraph)
        {
            var word = new StringBuilder();
            var wordSpaced = false; // whether a space came before the word being collected
            var pendingSpace = false; // a space was seen since the last word ended
            foreach (var c in paragraph)
            {
                if (c == ' ' || c == '\t')
                {
                    if (word.Length > 0)
                    {
                        yield return new KeyValuePair<string, bool>(word.ToString(), wordSpaced);
                        word.Clear();
                    }

                    pendingSpace = true;
                    continue;
                }

                if (IsWide(c))
                {
                    if (word.Length > 0)
                    {
                        yield return new KeyValuePair<string, bool>(word.ToString(), wordSpaced);
                        word.Clear();
                    }

                    yield return new KeyValuePair<string, bool>(c.ToString(), pendingSpace);
                    pendingSpace = false;
                    continue;
                }

                if (word.Length == 0)
                {
                    wordSpaced = pendingSpace;
                    pendingSpace = false;
                }

                word.Append(c);
            }

            if (word.Length > 0) yield return new KeyValuePair<string, bool>(word.ToString(), wordSpaced);
        }

        /// <summary>CJK ideographs, kana, Hangul and full-width forms.</summary>
        private static bool IsWide(char c)
            => (c >= 0x2E80 && c <= 0x9FFF) || (c >= 0xAC00 && c <= 0xD7AF) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFF00 && c <= 0xFFEF);

        /// <summary>
        /// The card text of one perk: each effect on its own line, as "(Role) description (environment)", the way the
        /// game's character screen words them; empty effects are left out.
        /// </summary>
        public static string Compose(string primaryRole, string primary, string primaryEnvironment, string secondaryRole, string secondary,
            string secondaryEnvironment)
        {
            var first = Effect(primaryRole, primary, primaryEnvironment);
            var second = Effect(secondaryRole, secondary, secondaryEnvironment);
            if (first.Length == 0) return second;
            return second.Length == 0 ? first : first + "\n" + second;
        }

        private static string Effect(string role, string description, string environment)
        {
            var text = Clean(description);
            if (text.Length == 0) return string.Empty;
            var r = Clean(role);
            if (r.Length > 0) text = r + " " + text;
            var env = Clean(environment);
            if (env.Length > 0) text += env.StartsWith("(", StringComparison.Ordinal) ? " " + env : " (" + env + ")";
            return text;
        }

        /// <summary>Trims and turns line breaks inside one effect into spaces (each effect stays one paragraph).</summary>
        private static string Clean(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var flat = text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
            while (flat.Contains("  ")) flat = flat.Replace("  ", " ");
            return flat;
        }
    }
}
