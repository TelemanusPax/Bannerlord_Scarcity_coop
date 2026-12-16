using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>One row of a story page's effects: whom it touches, what changes, by how much and for how long.</summary>
    public sealed class StoryPageEffect
    {
        public string Target;
        public string Label;
        public string Value;
        public string Lasts;
    }

    /// <summary>
    /// A story page of Tales from the Age of Men, as the host's game made it: finished text, and the name of a picture that
    /// every player has in their own copy of TAOM. A part that isn't there is null.
    /// </summary>
    public sealed class StoryPage
    {
        public string Category;
        public string Heading;
        public string Text;
        public string Image;
        public string Button;
        public string Banner;
        public List<string> Lines;

        /// <summary>The effects' rows, and what stands under them.</summary>
        public List<StoryPageEffect> Effects;
        public string EffectsLast;
        public string EffectsNote;
    }

    /// <summary>
    /// The story pages the host's game has made in this session, numbered from 1, and the answer to a player's game that
    /// asks for what is new since the last one it knows (DECISIONS ME15). Only the last few are kept: a player who was away
    /// for longer isn't met by a pile of old pages.
    /// </summary>
    public sealed class StoryPageLog
    {
        public const int Kept = 8;

        /// <summary>What a player's game sends before it knows a number: it learns where the story stands and gets no page.</summary>
        public const string JustJoined = "joined";

        private readonly List<StoryPage> _pages = new List<StoryPage>();

        /// <summary>The number of the newest page; 0 before the first.</summary>
        public int Last { get; private set; }

        public void Add(StoryPage page)
        {
            if (page == null) throw new ArgumentNullException(nameof(page));
            _pages.Add(page);
            if (_pages.Count > Kept) _pages.RemoveAt(0);
            Last++;
        }

        /// <summary>The kept pages after the one the asking game saw last, as text (<see cref="StoryPageCodec"/>).</summary>
        public string Answer(string lastSeen)
        {
            var fresh = new List<StoryPage>();
            if (int.TryParse(lastSeen, NumberStyles.None, CultureInfo.InvariantCulture, out var seen) && seen < Last)
                fresh = _pages.GetRange(Math.Max(0, _pages.Count - (Last - seen)), Math.Min(_pages.Count, Last - seen));
            return StoryPageCodec.Write(Last, fresh);
        }

        public void Clear()
        {
            _pages.Clear();
            Last = 0;
        }
    }

    /// <summary>
    /// A player's side: which pages it knows already, and the new ones in an answer. An answer that comes twice, or late,
    /// shows nothing again.
    /// </summary>
    public sealed class StoryPageReader
    {
        private int _last = -1;

        /// <summary>What to ask the host with.</summary>
        public string Ask => _last < 0 ? StoryPageLog.JustJoined : _last.ToString(CultureInfo.InvariantCulture);

        /// <summary>The pages of this answer that are new here; null with <paramref name="problem"/> when it can't be read.</summary>
        public List<StoryPage> Take(string answer, out string problem)
        {
            if (!StoryPageCodec.TryRead(answer, out var last, out var pages, out problem)) return null;
            var known = Math.Max(_last, 0);
            var first = last - pages.Count + 1;
            if (last > _last) _last = last;
            return pages.FindAll(page => first + pages.IndexOf(page) > known);
        }

        public void Clear() => _last = -1;
    }

    /// <summary>
    /// Story pages as text: the header with the newest page's number, then for every page its parts, one to a line, each a
    /// word and the text after it. A part that isn't there has no line; line breaks inside a text are written as "\n".
    /// </summary>
    public static class StoryPageCodec
    {
        public const string Header = "sns_pages 1 ";

        public static string Write(int last, IEnumerable<StoryPage> pages)
        {
            var sb = new StringBuilder(Header).Append(last.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var page in pages)
            {
                sb.Append("page\n");
                Part(sb, "category", page.Category);
                Part(sb, "heading", page.Heading);
                Part(sb, "text", page.Text);
                Part(sb, "image", page.Image);
                Part(sb, "button", page.Button);
                Part(sb, "banner", page.Banner);
                if (page.Lines != null)
                {
                    sb.Append("lines\n");
                    foreach (var line in page.Lines) Part(sb, "line", line ?? string.Empty);
                }

                if (page.Effects == null) continue;
                sb.Append("effects\n");
                Part(sb, "last", page.EffectsLast);
                Part(sb, "note", page.EffectsNote);
                foreach (var effect in page.Effects)
                {
                    sb.Append("effect\n");
                    Part(sb, "target", effect.Target);
                    Part(sb, "label", effect.Label);
                    Part(sb, "value", effect.Value);
                    Part(sb, "lasts", effect.Lasts);
                }
            }

            return sb.ToString();
        }

        public static bool TryRead(string text, out int last, out List<StoryPage> pages, out string problem)
        {
            last = 0;
            pages = new List<StoryPage>();
            problem = null;
            var lines = (text ?? string.Empty).Split('\n');
            if (!lines[0].StartsWith(Header, StringComparison.Ordinal) ||
                !int.TryParse(lines[0].Substring(Header.Length), NumberStyles.None, CultureInfo.InvariantCulture, out last))
            {
                problem = "no story pages of this version";
                return false;
            }

            StoryPage page = null;
            StoryPageEffect effect = null;
            for (var i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                var space = lines[i].IndexOf(' ');
                var word = space < 0 ? lines[i] : lines[i].Substring(0, space);
                var rest = space < 0 ? string.Empty : Unescape(lines[i].Substring(space + 1));
                if (word == "page")
                {
                    pages.Add(page = new StoryPage());
                    effect = null;
                    continue;
                }

                if (page == null || !Set(page, ref effect, word, rest))
                {
                    problem = "line " + (i + 1).ToString(CultureInfo.InvariantCulture) + " of the story pages isn't known (" + word + ")";
                    return false;
                }
            }

            if (pages.Count <= last) return true;
            problem = "more story pages than there were";
            return false;
        }

        private static bool Set(StoryPage page, ref StoryPageEffect effect, string word, string value)
        {
            switch (word)
            {
                case "category": page.Category = value; return true;
                case "heading": page.Heading = value; return true;
                case "text": page.Text = value; return true;
                case "image": page.Image = value; return true;
                case "button": page.Button = value; return true;
                case "banner": page.Banner = value; return true;
                case "lines": page.Lines = new List<string>(); return true;
                case "line" when page.Lines != null: page.Lines.Add(value); return true;
                case "effects": page.Effects = new List<StoryPageEffect>(); return true;
                case "last" when page.Effects != null: page.EffectsLast = value; return true;
                case "note" when page.Effects != null: page.EffectsNote = value; return true;
                case "effect" when page.Effects != null: page.Effects.Add(effect = new StoryPageEffect()); return true;
                case "target" when effect != null: effect.Target = value; return true;
                case "label" when effect != null: effect.Label = value; return true;
                case "value" when effect != null: effect.Value = value; return true;
                case "lasts" when effect != null: effect.Lasts = value; return true;
                default: return false;
            }
        }

        private static void Part(StringBuilder sb, string word, string value)
        {
            if (value == null) return;
            sb.Append(word).Append(' ').Append(value.Replace("\\", "\\\\").Replace("\r", string.Empty).Replace("\n", "\\n")).Append('\n');
        }

        private static string Unescape(string text)
        {
            if (text.IndexOf('\\') < 0) return text;
            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] != '\\' || i + 1 >= text.Length) sb.Append(text[i]);
                else sb.Append(text[++i] == 'n' ? '\n' : text[i]);
            }

            return sb.ToString();
        }
    }
}
