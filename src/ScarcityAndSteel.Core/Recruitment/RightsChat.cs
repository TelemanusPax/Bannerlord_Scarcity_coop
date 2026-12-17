using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>What a recruiting-rights chat message says.</summary>
    public enum RightsMessageKind
    {
        /// <summary>The requester asks the fief's lord (requester to owner).</summary>
        Ask = 1,

        /// <summary>The lord grants rights (owner to requester).</summary>
        Grant = 2,

        /// <summary>The lord refuses rights (owner to requester).</summary>
        Refuse = 3,

        /// <summary>The lord withdraws an earlier answer; the partner policy applies again (owner to requester).</summary>
        Withdraw = 4
    }

    /// <summary>
    /// The machine-readable part of a recruiting-rights chat message, e.g. <c>[sns:grant:town_V1:lord_4_1:Created_17]</c>:
    /// kind, settlement (or <c>*</c> for all of the owner's fiefs), owner hero, requester hero. The server stamps a
    /// validated message with the campaign day (<c>...:d123]</c>); only stamped messages change anything.
    /// </summary>
    public struct RightsChatTag
    {
        public RightsMessageKind Kind;

        /// <summary>Town or village StringId, or <see cref="PartnerRightsTable.AllFiefs"/> (answers only).</summary>
        public string SettlementId;

        /// <summary>Hero StringId of the fief's lord.</summary>
        public string OwnerId;

        /// <summary>Hero StringId of the player asking for rights.</summary>
        public string RequesterId;

        /// <summary>Stamped by the server after it validated and recorded the message.</summary>
        public bool Confirmed;

        /// <summary>Campaign day stamped by the server (confirmed tags only).</summary>
        public int Day;

        public bool IsAllFiefs => SettlementId == PartnerRightsTable.AllFiefs;

        public bool IsAnswer => Kind == RightsMessageKind.Grant || Kind == RightsMessageKind.Refuse || Kind == RightsMessageKind.Withdraw;

        /// <summary>The table value this message records (answers only).</summary>
        public PartnerDecision Decision
            => Kind == RightsMessageKind.Grant ? PartnerDecision.Granted
                : Kind == RightsMessageKind.Refuse ? PartnerDecision.Refused : PartnerDecision.None;

        public RightsChatTag AsConfirmed(int day)
        {
            var copy = this;
            copy.Confirmed = true;
            copy.Day = Math.Max(0, day);
            return copy;
        }
    }

    /// <summary>Facts about a tagged message, read from the game and Coop's player registry by the server.</summary>
    public struct RightsTagFacts
    {
        /// <summary>The sender controls the hero that sends this kind (the requester for an ask, else the owner).</summary>
        public bool SenderMatches;

        /// <summary>The recipient controls the other hero of the tag.</summary>
        public bool RecipientMatches;

        /// <summary>The named settlement exists and is a town or village (always true for all fiefs).</summary>
        public bool SettlementKnown;

        /// <summary>The owner hero is the named fief's lord; for all fiefs: holds at least one fief.</summary>
        public bool OwnerHoldsFief;
    }

    public enum RightsTagProblem
    {
        None = 0,
        /// <summary>A client sent a tag that only the server may stamp.</summary>
        ForgedConfirmation = 1,
        SameHero = 2,
        WrongSender = 3,
        WrongRecipient = 4,
        UnknownSettlement = 5,
        NotOwner = 6
    }

    public enum FiefMatch
    {
        Found = 0,
        NotFound = 1,
        Ambiguous = 2
    }

    /// <summary>
    /// Text side of the in-game recruiting-rights flow over Coop's chat: the tag format, the readable message
    /// texts, the server's validation and the owner's typed commands (<c>!grant</c>, <c>!refuse</c>, <c>!withdraw</c>).
    /// </summary>
    public static class RightsChat
    {
        /// <summary>Coop's chat limit (ChatMessageLimits.MaxMessageLength).</summary>
        public const int MaxMessageLength = 256;

        /// <summary>Space a client leaves for the server's day stamp.</summary>
        public const int StampReserve = 16;

        /// <summary>Longest message a client composes.</summary>
        public const int ClientMessageLength = MaxMessageLength - StampReserve;

        public const string TagStart = "[sns:";

        public const string GrantCommand = "!grant";
        public const string RefuseCommand = "!refuse";
        public const string WithdrawCommand = "!withdraw";

        /// <summary>Cheap pre-check before parsing (every chat line passes through it).</summary>
        public static bool MightContainTag(string text)
            => text != null && text.IndexOf(TagStart, StringComparison.Ordinal) >= 0;

        public static string FormatTag(RightsChatTag tag)
        {
            var sb = new StringBuilder(TagStart);
            sb.Append(KindWord(tag.Kind)).Append(':')
                .Append(tag.IsAllFiefs ? PartnerRightsTable.AllFiefs : EscapeId(tag.SettlementId)).Append(':')
                .Append(EscapeId(tag.OwnerId)).Append(':')
                .Append(EscapeId(tag.RequesterId));
            if (tag.Confirmed) sb.Append(":d").Append(Math.Max(0, tag.Day).ToString(CultureInfo.InvariantCulture));
            return sb.Append(']').ToString();
        }

        /// <summary>
        /// Readable text followed by the tag, at most <paramref name="maxLength"/> characters (the readable part is
        /// shortened if needed, never the tag). Null when even the tag alone doesn't fit.
        /// </summary>
        public static string Compose(string text, RightsChatTag tag, int maxLength = ClientMessageLength)
        {
            var formatted = FormatTag(tag);
            if (formatted.Length > maxLength) return null;
            text = (text ?? string.Empty).Trim();
            if (text.Length == 0) return formatted;
            var room = maxLength - formatted.Length - 1;
            if (room <= 3) return formatted;
            if (text.Length > room) text = text.Substring(0, room - 3).TrimEnd() + "...";
            return text + " " + formatted;
        }

        /// <summary>
        /// Finds the last tag in a chat line. <paramref name="text"/> is the line without the tag (what players read).
        /// </summary>
        public static bool TryParse(string message, out RightsChatTag tag, out string text)
        {
            tag = default;
            text = message;
            if (!MightContainTag(message)) return false;

            var start = message.LastIndexOf(TagStart, StringComparison.Ordinal);
            var end = message.IndexOf(']', start);
            if (end < 0) return false;

            var fields = message.Substring(start + TagStart.Length, end - start - TagStart.Length).Split(':');
            if (fields.Length != 4 && fields.Length != 5) return false;
            if (!TryParseKind(fields[0], out var kind)) return false;

            string settlement;
            if (fields[1] == PartnerRightsTable.AllFiefs) settlement = PartnerRightsTable.AllFiefs;
            else if (!TryUnescapeId(fields[1], out settlement)) return false;
            if (!TryUnescapeId(fields[2], out var owner) || !TryUnescapeId(fields[3], out var requester)) return false;
            if (kind == RightsMessageKind.Ask && settlement == PartnerRightsTable.AllFiefs) return false;

            var confirmed = false;
            var day = 0;
            if (fields.Length == 5)
            {
                var stamp = fields[4];
                if (stamp.Length < 2 || stamp[0] != 'd'
                    || !int.TryParse(stamp.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out day)) return false;
                confirmed = true;
            }

            tag = new RightsChatTag
            {
                Kind = kind,
                SettlementId = settlement,
                OwnerId = owner,
                RequesterId = requester,
                Confirmed = confirmed,
                Day = day
            };
            var before = message.Substring(0, start).Trim();
            var after = message.Substring(end + 1).Trim();
            text = before.Length == 0 ? after : after.Length == 0 ? before : before + " " + after;
            return true;
        }

        /// <summary>
        /// The server's check of a message a client sent (so a stamped tag from a client is forged). Order: forged
        /// stamp, same hero, sender, recipient, settlement, ownership.
        /// </summary>
        public static RightsTagProblem Check(RightsChatTag tag, RightsTagFacts facts)
        {
            if (tag.Confirmed) return RightsTagProblem.ForgedConfirmation;
            if (string.Equals(tag.OwnerId, tag.RequesterId, StringComparison.Ordinal)) return RightsTagProblem.SameHero;
            if (!facts.SenderMatches) return RightsTagProblem.WrongSender;
            if (!facts.RecipientMatches) return RightsTagProblem.WrongRecipient;
            if (!tag.IsAllFiefs && !facts.SettlementKnown) return RightsTagProblem.UnknownSettlement;
            if (!facts.OwnerHoldsFief) return RightsTagProblem.NotOwner;
            return RightsTagProblem.None;
        }

        /// <summary>The note the server sends back to the sender of a message it dropped.</summary>
        public static string ProblemText(RightsTagProblem problem, RightsMessageKind kind)
        {
            const string prefix = "Recruiting rights: ";
            switch (problem)
            {
                case RightsTagProblem.ForgedConfirmation:
                    return prefix + "only the host can confirm a recruiting-rights message; it was not sent.";
                case RightsTagProblem.SameHero:
                    return prefix + "you can't ask yourself for recruiting rights.";
                case RightsTagProblem.WrongSender:
                    return prefix + "that message names another character than yours; it was not sent.";
                case RightsTagProblem.WrongRecipient:
                    return prefix + "that player doesn't play the character named in the message; it was not sent.";
                case RightsTagProblem.UnknownSettlement:
                    return prefix + "that fief doesn't exist or has no recruits; the message was not sent.";
                case RightsTagProblem.NotOwner:
                    return prefix + (kind == RightsMessageKind.Ask
                        ? "that player is no longer the lord of the fief; the request was not sent."
                        : "you are not the lord of that fief (any more); the answer was not sent.");
                default:
                    return string.Empty;
            }
        }

        public static string AskText(string fiefName)
            => "May I have recruiting rights at " + Name(fiefName) + "?";

        /// <summary>The readable answer. <paramref name="fiefName"/> null or empty means all of the owner's fiefs.</summary>
        public static string AnswerText(RightsMessageKind kind, string fiefName)
        {
            var all = string.IsNullOrWhiteSpace(fiefName);
            switch (kind)
            {
                case RightsMessageKind.Grant:
                    return all ? "I grant you recruiting rights at all my fiefs." : "I grant you recruiting rights at " + fiefName.Trim() + ".";
                case RightsMessageKind.Refuse:
                    return all ? "I refuse you recruiting rights at all my fiefs." : "I refuse you recruiting rights at " + fiefName.Trim() + ".";
                case RightsMessageKind.Withdraw:
                    return all
                        ? "I withdraw my recruiting-rights answers for all my fiefs; the usual rule applies again."
                        : "I withdraw my recruiting-rights answer for " + fiefName.Trim() + "; the usual rule applies again.";
                default:
                    return AskText(fiefName);
            }
        }

        /// <summary>
        /// What applies at one fief once its own answer is withdrawn: the owner's answer for all their fiefs if there is
        /// one (a fief's own answer only overrides it), otherwise the partner policy. In words, after "...; ".
        /// </summary>
        public static string AfterWithdrawText(PartnerDecision allFiefsAnswer, PartnerPolicy policy)
        {
            switch (allFiefsAnswer)
            {
                case PartnerDecision.Granted:
                    return "the answer for all fiefs applies there again: rights granted";
                case PartnerDecision.Refused:
                    return "the answer for all fiefs applies there again: rights refused";
                default:
                    return FallbackText(policy);
            }
        }

        /// <summary>What applies without the owner's answer at a fief they keep to their own clan, in words.</summary>
        public const string ClosedFiefText = "only the owner's own clan recruits there (the Fiefs page of their Clan screen)";

        /// <summary>Middle-earth (DECISIONS ME18): a player's fief kept to their clan and to those they allow by name.</summary>
        public const string ClosedFiefTextMiddleEarth = "only the owner's own clan and those they allow recruit there (the Fiefs page of their Clan screen)";

        /// <summary>Middle-earth: what applies at an open fief while the owner hasn't answered.</summary>
        public const string SimpleRuleText = "the usual rule applies (lords of the realm recruit, and others with a good relation)";

        /// <summary>What applies while the owner hasn't answered (the partner policy setting), in words.</summary>
        public static string FallbackText(PartnerPolicy policy)
        {
            switch (policy)
            {
                case PartnerPolicy.AlwaysGrant:
                    return "rights are granted (the campaign's default for the other player's fiefs)";
                case PartnerPolicy.NeverGrant:
                    return "rights are refused (the campaign's default for the other player's fiefs)";
                default:
                    return "the relation rule applies (granted, granted for a fee or refused, as with any lord)";
            }
        }

        /// <summary>
        /// Recognises the owner's typed commands: <c>!grant</c>, <c>!refuse</c> or <c>!withdraw</c>, optionally followed
        /// by a fief name or <c>all</c> (case-insensitive). <paramref name="argument"/> is the trimmed rest ("" if none).
        /// </summary>
        public static bool TryParseCommand(string text, out RightsMessageKind kind, out string argument)
        {
            kind = RightsMessageKind.Grant;
            argument = string.Empty;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (text[0] != '!') return false;

            var split = 0;
            while (split < text.Length && !char.IsWhiteSpace(text[split])) split++;
            var word = text.Substring(0, split);
            if (string.Equals(word, GrantCommand, StringComparison.OrdinalIgnoreCase)) kind = RightsMessageKind.Grant;
            else if (string.Equals(word, RefuseCommand, StringComparison.OrdinalIgnoreCase)) kind = RightsMessageKind.Refuse;
            else if (string.Equals(word, WithdrawCommand, StringComparison.OrdinalIgnoreCase)) kind = RightsMessageKind.Withdraw;
            else return false;

            argument = text.Substring(split).Trim();
            return true;
        }

        public static bool IsAllFiefsArgument(string argument)
            => string.Equals(argument?.Trim(), "all", StringComparison.OrdinalIgnoreCase) || argument?.Trim() == PartnerRightsTable.AllFiefs;

        /// <summary>
        /// Finds a fief by what the owner typed: its id or its exact name (case-insensitive) first, else a unique
        /// name prefix. <paramref name="fiefs"/> are (id, name) pairs.
        /// </summary>
        public static FiefMatch MatchFief(string argument, IList<KeyValuePair<string, string>> fiefs, out string fiefId)
        {
            fiefId = null;
            argument = argument?.Trim();
            if (string.IsNullOrEmpty(argument) || fiefs == null || fiefs.Count == 0) return FiefMatch.NotFound;

            foreach (var fief in fiefs)
            {
                if (!string.Equals(fief.Key, argument, StringComparison.OrdinalIgnoreCase)) continue;
                fiefId = fief.Key;
                return FiefMatch.Found;
            }

            var result = Match(argument, fiefs, exact: true, out fiefId);
            return result != FiefMatch.NotFound ? result : Match(argument, fiefs, exact: false, out fiefId);
        }

        private static FiefMatch Match(string argument, IList<KeyValuePair<string, string>> fiefs, bool exact, out string fiefId)
        {
            fiefId = null;
            var found = 0;
            foreach (var fief in fiefs)
            {
                var name = fief.Value?.Trim();
                if (string.IsNullOrEmpty(name)) continue;
                var hit = exact
                    ? string.Equals(name, argument, StringComparison.OrdinalIgnoreCase)
                    : name.StartsWith(argument, StringComparison.OrdinalIgnoreCase);
                if (!hit || fief.Key == fiefId) continue;
                fiefId = fief.Key;
                found++;
            }

            if (found == 1) return FiefMatch.Found;
            fiefId = null;
            return found == 0 ? FiefMatch.NotFound : FiefMatch.Ambiguous;
        }

        public static string KindWord(RightsMessageKind kind)
        {
            switch (kind)
            {
                case RightsMessageKind.Ask: return "ask";
                case RightsMessageKind.Grant: return "grant";
                case RightsMessageKind.Refuse: return "refuse";
                case RightsMessageKind.Withdraw: return "withdraw";
                default: return "?";
            }
        }

        private static bool TryParseKind(string word, out RightsMessageKind kind)
        {
            kind = RightsMessageKind.Ask;
            switch (word)
            {
                case "ask": kind = RightsMessageKind.Ask; return true;
                case "grant": kind = RightsMessageKind.Grant; return true;
                case "refuse": kind = RightsMessageKind.Refuse; return true;
                case "withdraw": kind = RightsMessageKind.Withdraw; return true;
                default: return false;
            }
        }

        private static string Name(string fiefName) => string.IsNullOrWhiteSpace(fiefName) ? "your fief" : fiefName.Trim();

        /// <summary>Percent-escapes the characters the tag uses (and '*', which stands for all fiefs).</summary>
        public static string EscapeId(string id)
        {
            if (id == null) return string.Empty;
            var sb = new StringBuilder(id.Length);
            foreach (var c in id)
            {
                if (c == '%' || c == ':' || c == '[' || c == ']' || c == '*' || char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    if (c <= 0xFF) sb.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
                    else sb.Append("%u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        public static bool TryUnescapeId(string text, out string id)
        {
            id = null;
            if (string.IsNullOrEmpty(text)) return false;
            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '*' || c == '[' || char.IsWhiteSpace(c) || char.IsControl(c)) return false;
                if (c != '%')
                {
                    sb.Append(c);
                    continue;
                }

                var wide = i + 1 < text.Length && text[i + 1] == 'u';
                var digits = wide ? 4 : 2;
                var at = wide ? i + 2 : i + 1;
                if (at + digits > text.Length
                    || !int.TryParse(text.Substring(at, digits), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code))
                    return false;
                sb.Append((char)code);
                i = at + digits - 1;
            }

            id = sb.ToString();
            return PartnerRightsTable.IsValidId(id);
        }
    }
}
