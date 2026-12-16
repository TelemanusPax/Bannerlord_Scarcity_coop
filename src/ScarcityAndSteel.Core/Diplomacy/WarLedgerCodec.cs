using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Diplomacy
{
    /// <summary>
    /// Text form of a <see cref="WarLedger"/>, used for the save (key "sns_war_v1") and for the "war.state" answer
    /// a co-op player's game receives. One line per war and per claim, space-separated, invariant numbers:
    /// <code>
    /// sns_war 1
    /// w &lt;declarer&gt; &lt;defender&gt; &lt;start hour&gt; &lt;end hour or -&gt; &lt;origin&gt; &lt;claims chosen 0/1&gt; &lt;declarer exhaustion&gt; &lt;defender exhaustion&gt; [endless]
    /// c &lt;claimant&gt; &lt;settlement&gt; &lt;w or c&gt; &lt;holder&gt; &lt;final owner or -&gt;
    /// </code>
    /// The last word stands only where the war can't end in peace (Middle-earth), so that Calradia's text is what it
    /// always was. Claim lines belong to the war line above them. Anything malformed rejects the whole text (start fresh).
    /// </summary>
    public static class WarLedgerCodec
    {
        public const string Header = "sns_war 1";
        private const string None = "-";
        private const string EndlessWord = "endless";

        /// <summary>
        /// Writes every ongoing war and every ended war that ended at or after <paramref name="minEndHour"/>.
        /// Wars or claims with ids that can't be written (empty, containing spaces) are left out.
        /// </summary>
        public static string Write(WarLedger ledger, double minEndHour = double.NegativeInfinity)
        {
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            if (ledger == null) return sb.ToString();
            foreach (var w in ledger.Wars)
            {
                if (w == null || !IsToken(w.Declarer) || !IsToken(w.Defender) || !IsToken(w.Origin)) continue;
                if (!w.IsActive && w.EndHour < minEndHour) continue;
                sb.Append("w ").Append(w.Declarer).Append(' ').Append(w.Defender).Append(' ')
                    .Append(Number(w.StartHour)).Append(' ')
                    .Append(w.IsActive ? None : Number(w.EndHour)).Append(' ')
                    .Append(w.Origin).Append(' ')
                    .Append(w.ClaimsChosen ? '1' : '0').Append(' ')
                    .Append(Exhaustion(w.ExhaustionDeclarer)).Append(' ')
                    .Append(Exhaustion(w.ExhaustionDefender));
                if (w.Endless && w.IsActive) sb.Append(' ').Append(EndlessWord);
                sb.Append('\n');
                foreach (var c in w.Claims)
                {
                    if (c == null || !IsToken(c.Claimant) || !IsToken(c.Settlement) || !IsToken(c.Holder)) continue;
                    if (c.FinalOwner != null && !IsToken(c.FinalOwner)) continue;
                    sb.Append("c ").Append(c.Claimant).Append(' ').Append(c.Settlement).Append(' ')
                        .Append(c.Kind == ClaimKind.Counter ? 'c' : 'w').Append(' ')
                        .Append(c.Holder).Append(' ')
                        .Append(c.FinalOwner ?? None).Append('\n');
                }
            }

            return sb.ToString();
        }

        /// <summary>Reads a ledger; null with <paramref name="problem"/> set when the text is not a valid ledger.</summary>
        public static WarLedger Read(string text, out string problem)
        {
            problem = null;
            if (string.IsNullOrEmpty(text))
            {
                problem = "empty war data";
                return null;
            }

            var lines = text.Split('\n');
            var ledger = new WarLedger();
            WarRecord current = null;
            var sawHeader = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (!sawHeader)
                {
                    if (!string.Equals(line, Header, StringComparison.Ordinal))
                    {
                        problem = "unknown war data format '" + Shorten(line) + "'";
                        return null;
                    }

                    sawHeader = true;
                    continue;
                }

                var t = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (t[0] == "w" && (t.Length == 9 || (t.Length == 10 && t[9] == EndlessWord)))
                {
                    if (!IsToken(t[1]) || !IsToken(t[2]) || !IsToken(t[5]) || string.Equals(t[1], t[2], StringComparison.Ordinal) ||
                        !TryNumber(t[3], out var start) || !TryEnd(t[4], out var end) || (t[6] != "0" && t[6] != "1") ||
                        !TryExhaustion(t[7], out var exDeclarer) || !TryExhaustion(t[8], out var exDefender))
                    {
                        problem = "bad war line " + (i + 1);
                        return null;
                    }

                    current = new WarRecord(t[1], t[2], start, t[5])
                    {
                        EndHour = end,
                        ClaimsChosen = t[6] == "1",
                        ExhaustionDeclarer = exDeclarer,
                        ExhaustionDefender = exDefender,
                        Endless = t.Length == 10 && end < 0,
                    };
                    ledger.Wars.Add(current);
                }
                else if (t[0] == "c" && t.Length == 6)
                {
                    if (current == null || !IsToken(t[1]) || !IsToken(t[2]) || (t[3] != "w" && t[3] != "c") || !IsToken(t[4]) ||
                        (t[5] != None && !IsToken(t[5])) || !current.Involves(t[1]) || !current.Involves(t[4]) ||
                        string.Equals(t[1], t[4], StringComparison.Ordinal))
                    {
                        problem = "bad claim line " + (i + 1);
                        return null;
                    }

                    current.Claims.Add(new WarClaim(t[1], t[2], t[3] == "c" ? ClaimKind.Counter : ClaimKind.War, t[4],
                        t[5] == None ? null : t[5]));
                }
                else
                {
                    problem = "bad line " + (i + 1) + " '" + Shorten(line) + "'";
                    return null;
                }
            }

            if (!sawHeader)
            {
                problem = "empty war data";
                return null;
            }

            // Two ongoing wars between the same pair would be ambiguous: keep the first (the writer never makes two).
            var seen = new HashSet<string>(StringComparer.Ordinal);
            ledger.Wars.RemoveAll(w => w.IsActive && !seen.Add(PairKey(w.Declarer, w.Defender)));
            return ledger;
        }

        /// <summary>Order-independent key of a pair of kingdoms.</summary>
        public static string PairKey(string a, string b) =>
            string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;

        public static bool IsToken(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > 128 || s == None) return false;
            foreach (var ch in s)
            {
                if (char.IsWhiteSpace(ch) || char.IsControl(ch)) return false;
            }

            return true;
        }

        private static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string Exhaustion(float value) =>
            WarExhaustion.Clamp(value).ToString("0.##", CultureInfo.InvariantCulture);

        private static bool TryNumber(string s, out double value) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && !double.IsNaN(value) &&
            !double.IsInfinity(value);

        private static bool TryEnd(string s, out double value)
        {
            if (s == None)
            {
                value = -1;
                return true;
            }

            return TryNumber(s, out value) && value >= 0;
        }

        private static bool TryExhaustion(string s, out float value)
        {
            value = 0f;
            if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || float.IsNaN(v) || v < 0f ||
                v > WarExhaustion.Max) return false;
            value = v;
            return true;
        }

        private static string Shorten(string s) => s.Length <= 40 ? s : s.Substring(0, 40) + "...";
    }
}
