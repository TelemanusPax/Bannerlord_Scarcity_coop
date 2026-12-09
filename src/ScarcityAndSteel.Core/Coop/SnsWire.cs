using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>Kinds of <see cref="SnsWire"/> messages.</summary>
    public enum SnsWireKind
    {
        /// <summary>Player's game to the authority: do something (a slider, a decree).</summary>
        Request = 'R',

        /// <summary>Player's game to the authority: send me the state of a topic and key.</summary>
        Query = 'Q',

        /// <summary>Authority to the sender: a request's outcome (empty body = accepted, else the refusal shown to the player).</summary>
        Answer = 'A',

        /// <summary>Authority to the sender: the state a query asked for.</summary>
        State = 'S',
    }

    /// <summary>One message (or one part of a long one).</summary>
    public sealed class SnsWireMessage
    {
        public SnsWireKind Kind;
        public string Id = "";
        public int Part = 1;
        public int Parts = 1;
        public string Topic = "";
        public string Key = "";
        public string Body = "";
    }

    /// <summary>
    /// Text format of the mod's own messages over Coop's chat (Infrastructure/SnsNet). One chat line:
    /// <c>[snsnet:&lt;kind&gt;:&lt;id&gt;:&lt;part&gt;/&lt;parts&gt;]&lt;topic&gt;|&lt;key&gt;|&lt;body&gt;</c>.
    /// Fields are percent-escaped ('%', '|', '[', ']' and control characters), so the line has no control characters
    /// (Coop turns those into spaces) and stays readable in a log. A line is at most <see cref="MaxLength"/> characters
    /// (Coop refuses longer chat messages); a longer body is split into parts that <see cref="Reassembler"/> joins.
    /// The tag starts with "[snsnet:", which the recruiting-rights ("[sns:") and skill pool ("[sns:skill:") tags never
    /// match, so the three protocols can't take each other's lines.
    /// </summary>
    public static class SnsWire
    {
        public const string TagStart = "[snsnet:";

        /// <summary>Coop v0.1.8's chat limit (ChatMessageLimits.MaxMessageLength).</summary>
        public const int MaxLength = 256;

        /// <summary>Most parts one message may have (about 50 KB of escaped body).</summary>
        public const int MaxParts = 200;

        public static bool MightBeMessage(string text)
            => text != null && text.StartsWith(TagStart, StringComparison.Ordinal);

        /// <summary>
        /// The chat lines for <paramref name="message"/>, each at most <paramref name="maxLength"/> characters. Returns
        /// null when the topic and key alone don't fit, or the body needs more than <see cref="MaxParts"/> parts.
        /// </summary>
        public static List<string> Encode(SnsWireMessage message, int maxLength = MaxLength)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            var id = Escape(message.Id ?? "");
            var head = Escape(message.Topic ?? "") + "|" + Escape(message.Key ?? "") + "|";

            // The tag's length depends on the part numbers; reserve room for the largest.
            var tagRoom = TagStart.Length + 1 + 1 + id.Length + 1 + 3 + 1 + 3 + 1;
            var room = maxLength - tagRoom - head.Length;
            if (room < 8) return null;

            // Split between escape sequences, never inside one ("%7C", "%u0416").
            var chunks = new List<string>();
            var current = new StringBuilder(room);
            foreach (var c in message.Body ?? "")
            {
                var token = Escape(c.ToString());
                if (current.Length + token.Length > room)
                {
                    chunks.Add(current.ToString());
                    current.Clear();
                }

                current.Append(token);
            }

            chunks.Add(current.ToString());

            if (chunks.Count > MaxParts) return null;
            var lines = new List<string>(chunks.Count);
            for (var i = 0; i < chunks.Count; i++)
            {
                lines.Add(TagStart + (char)message.Kind + ":" + id + ":" + (i + 1).ToString(CultureInfo.InvariantCulture) + "/" +
                          chunks.Count.ToString(CultureInfo.InvariantCulture) + "]" + head + chunks[i]);
            }

            return lines;
        }

        /// <summary>Reads one chat line. False for anything that isn't a well-formed message part.</summary>
        public static bool TryDecode(string text, out SnsWireMessage message)
        {
            message = null;
            if (!MightBeMessage(text)) return false;
            var close = text.IndexOf(']', TagStart.Length);
            if (close < 0) return false;
            var tag = text.Substring(TagStart.Length, close - TagStart.Length).Split(':');
            if (tag.Length != 3 || tag[0].Length != 1) return false;
            var kind = (SnsWireKind)tag[0][0];
            if (kind != SnsWireKind.Request && kind != SnsWireKind.Query && kind != SnsWireKind.Answer && kind != SnsWireKind.State)
                return false;

            var slash = tag[2].IndexOf('/');
            if (slash <= 0) return false;
            if (!int.TryParse(tag[2].Substring(0, slash), NumberStyles.None, CultureInfo.InvariantCulture, out var part)) return false;
            if (!int.TryParse(tag[2].Substring(slash + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var parts)) return false;
            if (parts < 1 || parts > MaxParts || part < 1 || part > parts) return false;

            var fields = text.Substring(close + 1).Split('|');
            if (fields.Length != 3) return false;
            if (!TryUnescape(tag[1], out var id) || !TryUnescape(fields[0], out var topic) || !TryUnescape(fields[1], out var key))
                return false;

            message = new SnsWireMessage
            {
                Kind = kind,
                Id = id,
                Part = part,
                Parts = parts,
                Topic = topic,
                Key = key,
                // The body stays escaped until all parts are joined (a part may end inside nothing but whole escapes).
                Body = fields[2],
            };
            return true;
        }

        public static string Escape(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length + 8);
            foreach (var c in text)
            {
                if (c == '%' || c == '|' || c == '[' || c == ']' || c == ':' || c < ' ' || c == '\u007f')
                    sb.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
                else if (c > 'ÿ')
                    sb.Append("%u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                else
                    sb.Append(c);
            }

            return sb.ToString();
        }

        public static bool TryUnescape(string text, out string value)
        {
            value = "";
            if (string.IsNullOrEmpty(text)) return true;
            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c != '%')
                {
                    sb.Append(c);
                    continue;
                }

                if (i + 1 < text.Length && text[i + 1] == 'u')
                {
                    if (i + 6 > text.Length ||
                        !int.TryParse(text.Substring(i + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var wide))
                        return false;
                    sb.Append((char)wide);
                    i += 5;
                    continue;
                }

                if (i + 3 > text.Length ||
                    !int.TryParse(text.Substring(i + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                    return false;
                sb.Append((char)code);
                i += 2;
            }

            value = sb.ToString();
            return true;
        }

        /// <summary>Joins the parts of long messages. Not thread-safe; use from one thread.</summary>
        public sealed class Reassembler
        {
            private readonly Dictionary<string, string[]> _pending = new Dictionary<string, string[]>(StringComparer.Ordinal);

            /// <summary>Most messages kept half-received; the oldest is dropped beyond this.</summary>
            public int MaxPending { get; set; } = 32;

            private readonly List<string> _order = new List<string>();

            /// <summary>
            /// Adds a part; returns the whole message (body unescaped) once every part has arrived, else null. A
            /// message whose body can't be unescaped is dropped (null).
            /// </summary>
            public SnsWireMessage Add(SnsWireMessage part)
            {
                if (part == null) return null;
                if (part.Parts == 1) return Finish(part, part.Body);

                var key = (char)part.Kind + ":" + part.Id + ":" + part.Topic + ":" + part.Key + ":" + part.Parts;
                if (!_pending.TryGetValue(key, out var slots))
                {
                    slots = new string[part.Parts];
                    _pending[key] = slots;
                    _order.Add(key);
                    while (_order.Count > MaxPending)
                    {
                        _pending.Remove(_order[0]);
                        _order.RemoveAt(0);
                    }
                }

                slots[part.Part - 1] = part.Body ?? "";
                foreach (var slot in slots)
                    if (slot == null) return null;

                _pending.Remove(key);
                _order.Remove(key);
                return Finish(part, string.Concat(slots));
            }

            private static SnsWireMessage Finish(SnsWireMessage part, string escapedBody)
            {
                if (!TryUnescape(escapedBody, out var body)) return null;
                return new SnsWireMessage
                {
                    Kind = part.Kind, Id = part.Id, Part = 1, Parts = 1, Topic = part.Topic, Key = part.Key, Body = body,
                };
            }
        }
    }
}
