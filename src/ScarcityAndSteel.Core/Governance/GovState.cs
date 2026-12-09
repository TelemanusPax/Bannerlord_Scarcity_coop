using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Governance
{
    /// <summary>
    /// The government state the authority keeps (and saves): fief tax rates, realms' noble tax rates, days below the
    /// rebellion line, and noble tax collected but not yet paid to the ruler's clan. Keys are StringIds.
    /// </summary>
    public sealed class GovState
    {
        public Dictionary<string, int> TaxRates { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> NobleRates { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> DaysBelow { get; } = new Dictionary<string, int>(StringComparer.Ordinal);
        public Dictionary<string, int> CrownLedger { get; } = new Dictionary<string, int>(StringComparer.Ordinal);

        public int TaxRate(string settlementId, int defaultRate)
            => settlementId != null && TaxRates.TryGetValue(settlementId, out var v) ? v : defaultRate;

        /// <summary>Stores a rate; a rate equal to the default is forgotten, so it follows the default setting.</summary>
        public void SetTaxRate(string settlementId, int rate, int defaultRate)
        {
            if (string.IsNullOrEmpty(settlementId)) return;
            if (rate == defaultRate) TaxRates.Remove(settlementId);
            else TaxRates[settlementId] = rate;
        }

        public bool HasNobleRate(string kingdomId) => kingdomId != null && NobleRates.ContainsKey(kingdomId);

        public int NobleRate(string kingdomId, int defaultRate)
            => kingdomId != null && NobleRates.TryGetValue(kingdomId, out var v) ? v : defaultRate;

        public void SetNobleRate(string kingdomId, int rate)
        {
            if (string.IsNullOrEmpty(kingdomId)) return;
            NobleRates[kingdomId] = rate;
        }

        public int Days(string settlementId) => settlementId != null && DaysBelow.TryGetValue(settlementId, out var v) ? v : 0;

        public void SetDays(string settlementId, int days)
        {
            if (string.IsNullOrEmpty(settlementId)) return;
            if (days <= 0) DaysBelow.Remove(settlementId);
            else DaysBelow[settlementId] = days;
        }

        /// <summary>Noble tax a vassal just paid, owed to the realm's ruling clan.</summary>
        public void AddToLedger(string kingdomId, int amount)
        {
            if (string.IsNullOrEmpty(kingdomId) || amount <= 0) return;
            CrownLedger.TryGetValue(kingdomId, out var owed);
            var sum = (long)owed + amount;
            CrownLedger[kingdomId] = sum > int.MaxValue ? int.MaxValue : (int)sum;
        }

        public int Owed(string kingdomId) => kingdomId != null && CrownLedger.TryGetValue(kingdomId, out var v) ? v : 0;

        /// <summary>Everything owed to the realm's ruling clan; the ledger is cleared.</summary>
        public int TakeFromLedger(string kingdomId)
        {
            if (kingdomId == null || !CrownLedger.TryGetValue(kingdomId, out var owed)) return 0;
            CrownLedger.Remove(kingdomId);
            return owed;
        }

        public string Fingerprint()
        {
            unchecked
            {
                var h = 17L;
                foreach (var table in new[] { TaxRates, NobleRates, DaysBelow, CrownLedger })
                {
                    var keys = new List<string>(table.Keys);
                    keys.Sort(StringComparer.Ordinal);
                    foreach (var k in keys)
                    {
                        foreach (var c in k) h = h * 31 + c;
                        h = h * 31 + table[k];
                    }

                    h = h * 31 + 7;
                }

                return (h & 0xFFFFFFFF).ToString("X8", CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>
    /// Text form of <see cref="GovState"/> for the save (one string, so a save stays loadable without the mod).
    /// <code>
    /// sns_gov 1
    /// t town_V1 120
    /// n empire 5
    /// d town_V1 3
    /// l empire 412
    /// </code>
    /// t = fief tax rate (%), n = realm noble tax (%), d = days below the rebellion line, l = noble tax owed to the
    /// ruler. Unreadable lines are skipped and reported; an unknown header means the whole text is ignored.
    /// </summary>
    public static class GovSerializer
    {
        public const string Header = "sns_gov 1";

        public static string Write(GovState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            var sb = new StringBuilder();
            sb.Append(Header).Append('\n');
            Append(sb, 't', state.TaxRates);
            Append(sb, 'n', state.NobleRates);
            Append(sb, 'd', state.DaysBelow);
            Append(sb, 'l', state.CrownLedger);
            return sb.ToString();
        }

        /// <summary>Parses the save text. Returns null (and a reason) if it is missing or not ours; skips bad lines.</summary>
        public static GovState Read(string text, out string problem)
        {
            problem = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                problem = "no government data";
                return null;
            }

            var lines = text.Replace("\r", string.Empty).Split('\n');
            if (lines[0].Trim() != Header)
            {
                problem = "unknown government data format '" + Short(lines[0]) + "'";
                return null;
            }

            var state = new GovState();
            var bad = 0;
            for (var i = 1; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(' ');
                if (parts.Length != 3 || parts[0].Length != 1 || !ValidId(parts[1])
                    || !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < 0)
                {
                    bad++;
                    continue;
                }

                switch (parts[0][0])
                {
                    case 't':
                        state.TaxRates[parts[1]] = value;
                        break;
                    case 'n':
                        state.NobleRates[parts[1]] = value;
                        break;
                    case 'd':
                        if (value > 0) state.DaysBelow[parts[1]] = value;
                        break;
                    case 'l':
                        if (value > 0) state.CrownLedger[parts[1]] = value;
                        break;
                    default:
                        bad++;
                        break;
                }
            }

            if (bad > 0) problem = bad + " unreadable government line(s) skipped";
            return state;
        }

        /// <summary>StringIds are written space-separated, so an id with whitespace (or empty) can't be stored.</summary>
        public static bool ValidId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (var c in id)
            {
                if (char.IsWhiteSpace(c) || char.IsControl(c)) return false;
            }

            return true;
        }

        private static void Append(StringBuilder sb, char tag, Dictionary<string, int> table)
        {
            var keys = new List<string>(table.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (var key in keys)
            {
                if (!ValidId(key)) continue;
                sb.Append(tag).Append(' ').Append(key).Append(' ')
                    .Append(table[key].ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
        }

        private static string Short(string s) => s == null ? string.Empty : s.Length <= 40 ? s : s.Substring(0, 40) + "...";
    }

    /// <summary>
    /// The "gov.state" query: key "s:&lt;settlement id&gt;" answers "rate=120;days=3", key "k:&lt;kingdom id&gt;"
    /// answers "noble=5". Numbers are invariant-culture integers; unknown fields are ignored.
    /// </summary>
    public static class GovStateText
    {
        public const string Topic = "gov.state";

        public static string SettlementKey(string settlementId) => "s:" + settlementId;

        public static string KingdomKey(string kingdomId) => "k:" + kingdomId;

        /// <summary>'s' or 'k' and the id; false for anything else.</summary>
        public static bool TryParseKey(string key, out char kind, out string id)
        {
            kind = '\0';
            id = null;
            if (string.IsNullOrEmpty(key) || key.Length < 3 || key[1] != ':') return false;
            if (key[0] != 's' && key[0] != 'k') return false;
            kind = key[0];
            id = key.Substring(2);
            return GovSerializer.ValidId(id);
        }

        public static string FormatSettlement(int rate, int days)
            => "rate=" + rate.ToString(CultureInfo.InvariantCulture) + ";days=" + days.ToString(CultureInfo.InvariantCulture);

        public static string FormatKingdom(int nobleRate, bool decreed)
            => "noble=" + nobleRate.ToString(CultureInfo.InvariantCulture) + ";decreed=" + (decreed ? "1" : "0");

        /// <summary>Reads "a=1;b=2"; fields that aren't integers are left out.</summary>
        public static Dictionary<string, int> Parse(string body)
        {
            var result = new Dictionary<string, int>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(body)) return result;
            foreach (var part in body.Split(';'))
            {
                var eq = part.IndexOf('=');
                if (eq <= 0) continue;
                var name = part.Substring(0, eq).Trim();
                if (int.TryParse(part.Substring(eq + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                    result[name] = value;
            }

            return result;
        }
    }
}
