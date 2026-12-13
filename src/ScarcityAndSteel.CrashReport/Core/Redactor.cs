using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ScarcityAndSteel.CrashReport.Core
{
    /// <summary>
    /// Replaces what identifies a player or a PC in log text with placeholders (DECISIONS ST14). The same value always gets
    /// the same placeholder across every file of a report, so a reader can still tell who is who.
    /// <list type="bullet">
    /// <item>Steam ids of every kind (players, lobbies, game servers), recognised by their number range: a public-universe
    /// SteamID64 lies between 2^56 and 2^57 - 1. Other long numbers, such as DateTime ticks, fall outside it.</item>
    /// <item>IPv4 addresses that come with a port or right after a word such as "peer", "remote" or "address", and IPv6
    /// addresses in brackets with a port. Version numbers that look like addresses ("Version=1.0.0.0") come with neither
    /// and stay; so do loopback addresses.</item>
    /// <item>The Windows user name where it is a folder under Users, and the PC's name when it is long enough to be
    /// unmistakable.</item>
    /// <item>Both names on the header line the game starts each of its logs with ("Computer: ... User: ..."). The game
    /// writes the account's display name there, which need not match the user name or the profile folder.</item>
    /// <item>The game's machine id in its crash folders' crash_tags.txt, a fingerprint of the PC's hardware.</item>
    /// </list>
    /// Player names are left alone: no list of them exists on the PC, and guessing would garble the logs.
    /// </summary>
    public sealed class Redactor
    {
        private const ulong SteamIdMin = 0x0100000000000000UL;
        private const ulong SteamIdMax = 0x01FFFFFFFFFFFFFFUL;
        private const int MinPcNameLength = 5;
        private const int WordLookBack = 24;

        public const string ThisPcSteamId = "<steam-id-this-pc>";

        private static readonly Regex LongNumber = new Regex(@"(?<![0-9])[0-9]{17,18}(?![0-9])", RegexOptions.CultureInvariant);

        private static readonly Regex Ipv4 =
            new Regex(@"(?<![0-9.])[0-9]{1,3}(?:\.[0-9]{1,3}){3}(?![0-9]|\.[0-9])", RegexOptions.CultureInvariant);

        // The words that put an address after them, a few characters before it ("peer=", "remote address: ").
        private static readonly Regex AddressWord = new Regex(
            @"(?:\bip|\bipv4|address|\baddr|endpoint|peer|remote|relay|target|\bhost)[^0-9\r\n]{0,5}$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex Ipv6WithPort =
            new Regex(@"\[([0-9A-Fa-f:]{2,39})\](?=:[0-9]{1,5}(?![0-9]))", RegexOptions.CultureInvariant);

        // "[20:37:16.024] Computer: NAME User: NAME", the first lines of every rgl_log and rgl_log_errors file.
        private static readonly Regex EngineLogComputer =
            new Regex(@"(?<=\bComputer: )[^\r\n]*?(?= User: )", RegexOptions.CultureInvariant);

        private static readonly Regex EngineLogUser =
            new Regex(@"(?<=\bComputer: [^\r\n]*? User: )[^\r\n]*\S", RegexOptions.CultureInvariant);

        // crash_tags.txt: "[System Information 0][Machine ID][hex]".
        private static readonly Regex MachineId = new Regex(@"(?<=\[Machine ID\]\[)[^\]\r\n]+(?=\])", RegexOptions.CultureInvariant);

        private readonly Dictionary<string, string> _placeholders = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> _steamIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _addresses = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<Regex> _userFolders = new List<Regex>();
        private readonly Regex _pcName;

        /// <param name="userNames">The Windows user name and the profile folder's name (they can differ).</param>
        /// <param name="pcName">The PC's name; ignored when shorter than five characters.</param>
        /// <param name="thisPcSteamId">The SteamID64 signed in on this PC, which gets <see cref="ThisPcSteamId"/>; may be null.</param>
        public Redactor(IEnumerable<string> userNames, string pcName, string thisPcSteamId)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (userNames != null)
            {
                foreach (var raw in userNames)
                {
                    string name = raw?.Trim();
                    if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                    // C:\Users\<name>\..., also with doubled backslashes (JSON) or forward slashes.
                    _userFolders.Add(new Regex(@"(?<=\busers(?:\\\\|\\|/))" + Regex.Escape(name) + @"(?![\w.-])",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
                }
            }

            string pc = pcName?.Trim();
            if (!string.IsNullOrEmpty(pc) && pc.Length >= MinPcNameLength)
            {
                _pcName = new Regex(@"(?<![\w-])" + Regex.Escape(pc) + @"(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }

            string own = thisPcSteamId?.Trim();
            if (SteamKind(own) != null) _placeholders[own] = ThisPcSteamId;
        }

        /// <summary>Different Steam ids replaced so far.</summary>
        public int SteamIds => _steamIds.Count;

        /// <summary>Different network addresses replaced so far.</summary>
        public int Addresses => _addresses.Count;

        public int UserNameReplacements { get; private set; }

        public int PcNameReplacements { get; private set; }

        public int MachineIdReplacements { get; private set; }

        public string Apply(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;

            text = LongNumber.Replace(text, m =>
            {
                string kind = SteamKind(m.Value);
                return kind == null ? m.Value : Placeholder(kind, m.Value, _steamIds);
            });

            text = Ipv6WithPort.Replace(text, m =>
                IsHiddenIpv6(m.Groups[1].Value) ? "[" + Placeholder("ip", m.Groups[1].Value.ToLowerInvariant(), _addresses) + "]" : m.Value);

            string input = text;
            text = Ipv4.Replace(input, m => IsHiddenIpv4(input, m) ? Placeholder("ip", m.Value, _addresses) : m.Value);

            foreach (var folder in _userFolders)
            {
                text = folder.Replace(text, m =>
                {
                    UserNameReplacements++;
                    return "<user>";
                });
            }

            if (_pcName != null)
            {
                text = _pcName.Replace(text, m =>
                {
                    PcNameReplacements++;
                    return "<pc-name>";
                });
            }

            text = EngineLogComputer.Replace(text, m =>
            {
                if (m.Value == "<pc-name>") return m.Value;
                PcNameReplacements++;
                return "<pc-name>";
            });

            text = EngineLogUser.Replace(text, m =>
            {
                if (m.Value == "<user>") return m.Value;
                UserNameReplacements++;
                return "<user>";
            });

            text = MachineId.Replace(text, m =>
            {
                MachineIdReplacements++;
                return "<machine-id>";
            });

            return text;
        }

        /// <summary>The placeholder kind for a SteamID64 by its account type, or null when the number isn't one.</summary>
        private static string SteamKind(string digits)
        {
            if (string.IsNullOrEmpty(digits) ||
                !ulong.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id) ||
                id < SteamIdMin || id > SteamIdMax)
            {
                return null;
            }

            switch ((int)((id >> 52) & 0xF))
            {
                case 3:
                case 4:
                    return "steam-server";
                case 7:
                    return "steam-group";
                case 8:
                    return "steam-lobby";
                default:
                    return "steam-id";
            }
        }

        private string Placeholder(string kind, string value, HashSet<string> replaced)
        {
            replaced.Add(value);
            if (_placeholders.TryGetValue(value, out string existing)) return existing;
            _numbers.TryGetValue(kind, out int number);
            number++;
            _numbers[kind] = number;
            string placeholder = "<" + kind + "-" + number.ToString(CultureInfo.InvariantCulture) + ">";
            _placeholders[value] = placeholder;
            return placeholder;
        }

        private static bool IsHiddenIpv4(string text, Match match)
        {
            string[] parts = match.Value.Split('.');
            foreach (var part in parts)
            {
                if (int.Parse(part, CultureInfo.InvariantCulture) > 255) return false;
            }

            if (parts[0] == "127" || match.Value == "0.0.0.0" || match.Value == "255.255.255.255") return false;
            if (HasPort(text, match.Index + match.Length)) return true;
            int start = Math.Max(0, match.Index - WordLookBack);
            return AddressWord.IsMatch(text.Substring(start, match.Index - start));
        }

        private static bool HasPort(string text, int index)
        {
            if (index >= text.Length || text[index] != ':') return false;
            int digits = 0;
            for (int i = index + 1; i < text.Length && text[i] >= '0' && text[i] <= '9'; i++) digits++;
            return digits >= 1 && digits <= 5;
        }

        private static bool IsHiddenIpv6(string inner)
        {
            string value = inner.ToLowerInvariant();
            if (value == "::" || value == "::1") return false;
            int colons = 0;
            foreach (char c in value)
            {
                if (c == ':') colons++;
            }

            return colons >= 2 && (value.Contains("::") || colons >= 7);
        }
    }
}
