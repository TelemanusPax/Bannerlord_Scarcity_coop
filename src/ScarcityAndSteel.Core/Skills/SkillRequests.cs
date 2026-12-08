using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// A co-op player's request to spend a skill pool, as the hidden chat tag carries it to the server:
    /// <c>[sns:skill:Player_1:Riding:5]</c> raises one skill by up to 5 levels (the Skill pool window's "+1 level",
    /// Shift: +5); <c>[sns:skill:Player_1:*]</c> spends the pool automatically (the window's "Spend automatically").
    /// </summary>
    public struct SkillSpendRequest
    {
        /// <summary>StringId of the hero whose pool is spent.</summary>
        public string HeroId;

        /// <summary>StringId of the skill to raise, or <see cref="SkillRequests.AutoSkill"/> to spend automatically.</summary>
        public string SkillId;

        /// <summary>Most levels to buy (1 to <see cref="SkillRequests.MaxLevels"/>); 0 when spending automatically.</summary>
        public int Levels;

        public bool IsAuto => SkillId == SkillRequests.AutoSkill;

        public static SkillSpendRequest Raise(string heroId, string skillId, int levels)
            => new SkillSpendRequest { HeroId = heroId, SkillId = skillId, Levels = levels };

        public static SkillSpendRequest Auto(string heroId)
            => new SkillSpendRequest { HeroId = heroId, SkillId = SkillRequests.AutoSkill, Levels = 0 };
    }

    /// <summary>What the authority reads from the game and Coop's player registry about one request.</summary>
    public struct SkillRequestFacts
    {
        /// <summary>The campaign lets co-op players spend by hand (skills.pool.coop_requests).</summary>
        public bool RequestsOn;

        /// <summary>The skill XP pool is on (skills.pool.enabled).</summary>
        public bool PoolOn;

        /// <summary>This game may and can spend pools (the authority, with the game's skill XP methods found).</summary>
        public bool CanSpend;

        /// <summary>The hero exists, is alive and has a character developer.</summary>
        public bool HeroFound;

        /// <summary>The sender plays this hero.</summary>
        public bool SenderPlaysHero;

        /// <summary>Another player plays this hero; only that player may spend its pool.</summary>
        public bool HeroIsOtherPlayer;

        /// <summary>
        /// The hero's clan is the sender's player clan: the sender controls the clan's leader (or Coop registers the
        /// clan to the sender).
        /// </summary>
        public bool SenderLeadsHeroClan;

        /// <summary>The hero pools its skill XP (a hero of a player clan).</summary>
        public bool HeroPooled;

        /// <summary>Raises: the skill exists.</summary>
        public bool SkillKnown;

        /// <summary>Raises: the skill is already at the level cap.</summary>
        public bool AtMaxLevel;

        /// <summary>
        /// Raises: the pool pays for the skill's next level. Automatic spending: it would buy at least one level.
        /// </summary>
        public bool Affordable;
    }

    public enum SkillRequestProblem
    {
        None = 0,
        Unreadable = 1,
        RequestsOff = 2,
        PoolOff = 3,
        CannotSpend = 4,
        BadLevels = 5,
        UnknownHero = 6,
        NotYours = 7,
        NotPooled = 8,
        UnknownSkill = 9,
        AtMaxLevel = 10,
        NotEnoughXp = 11,
        NothingToSpend = 12
    }

    /// <summary>
    /// Co-op manual spending of skill pools over Coop's chat: the request tag, the server's check and the notes it
    /// sends back. Distinct from the recruiting-rights tags (<c>[sns:ask:...]</c> and so on): a skill tag never parses
    /// as a rights tag and the other way round.
    /// </summary>
    public static class SkillRequests
    {
        public const string TagStart = "[sns:skill:";

        /// <summary>Skill field of a request to spend the pool automatically.</summary>
        public const string AutoSkill = "*";

        /// <summary>Most levels one request may buy (the window asks for 1, or 5 with Shift).</summary>
        public const int MaxLevels = 100;

        /// <summary>Longest hero or skill id a tag carries.</summary>
        public const int MaxIdLength = 64;

        /// <summary>Every note the server sends back starts with this (clients recognise the answers by it).</summary>
        public const string NotePrefix = "Skill pool: ";

        /// <summary>What a client shows when the host's game let the request through to Coop's own router.</summary>
        public const string HostIgnoredText =
            NotePrefix + "the host didn't take the request (its Scarcity & Steel chat check isn't running); the host spends every pool automatically.";

        /// <summary>Cheap pre-check (every chat line passes through it on the server).</summary>
        public static bool MightContainRequest(string text)
            => text != null && text.IndexOf(TagStart, StringComparison.Ordinal) >= 0;

        /// <summary>A hero or skill id the tag can carry: 1 to 64 ASCII letters, digits, '_', '-' or '.'.</summary>
        public static bool IsSafeId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxIdLength) return false;
            foreach (var c in id)
            {
                var ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.';
                if (!ok) return false;
            }

            return true;
        }

        /// <summary>Safe ids; 1 to <see cref="MaxLevels"/> levels for a raise, none for automatic spending.</summary>
        public static bool IsValid(SkillSpendRequest request)
        {
            if (!IsSafeId(request.HeroId)) return false;
            if (request.IsAuto) return request.Levels == 0;
            return IsSafeId(request.SkillId) && request.Levels >= 1 && request.Levels <= MaxLevels;
        }

        /// <summary>The tag for a request, or null when the request can't be expressed (see <see cref="IsValid"/>).</summary>
        public static string FormatTag(SkillSpendRequest request)
        {
            if (!IsValid(request)) return null;
            return request.IsAuto
                ? TagStart + request.HeroId + ":" + AutoSkill + "]"
                : TagStart + request.HeroId + ":" + request.SkillId + ":" + request.Levels.ToString(CultureInfo.InvariantCulture) + "]";
        }

        /// <summary>
        /// Reads a request. The whole message (trimmed) must be exactly one tag: safe ids, and for a raise a level count
        /// from 1 to <see cref="MaxLevels"/> in plain digits (no sign, no leading zero); automatic spending has none.
        /// </summary>
        public static bool TryParse(string message, out SkillSpendRequest request)
        {
            request = default;
            if (message == null) return false;
            var text = message.Trim();
            if (text.Length <= TagStart.Length + 1 || !text.StartsWith(TagStart, StringComparison.Ordinal) || text[text.Length - 1] != ']')
                return false;

            var fields = text.Substring(TagStart.Length, text.Length - TagStart.Length - 1).Split(':');
            if (fields.Length == 2)
            {
                if (fields[1] != AutoSkill || !IsSafeId(fields[0])) return false;
                request = SkillSpendRequest.Auto(fields[0]);
                return true;
            }

            if (fields.Length != 3 || !IsSafeId(fields[0]) || !IsSafeId(fields[1]) || !TryParseLevels(fields[2], out var levels)) return false;
            request = SkillSpendRequest.Raise(fields[0], fields[1], levels);
            return true;
        }

        private static bool TryParseLevels(string text, out int levels)
        {
            levels = 0;
            if (string.IsNullOrEmpty(text) || text.Length > 3 || text[0] == '0') return false;
            foreach (var c in text)
            {
                if (c < '0' || c > '9') return false;
            }

            levels = int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
            return levels >= 1 && levels <= MaxLevels;
        }

        /// <summary>
        /// The server's check of a request. Order: requests allowed, pool on, spending possible, level count, hero,
        /// ownership (the sender's own character, or a hero of the sender's clan that no other player plays), pooled,
        /// then for a raise skill, level cap and cost; for automatic spending whether anything is affordable.
        /// </summary>
        public static SkillRequestProblem Check(SkillSpendRequest request, SkillRequestFacts facts)
        {
            if (!facts.RequestsOn) return SkillRequestProblem.RequestsOff;
            if (!facts.PoolOn) return SkillRequestProblem.PoolOff;
            if (!facts.CanSpend) return SkillRequestProblem.CannotSpend;
            if (request.IsAuto ? request.Levels != 0 : (request.Levels < 1 || request.Levels > MaxLevels)) return SkillRequestProblem.BadLevels;
            if (!IsSafeId(request.HeroId) || !facts.HeroFound) return SkillRequestProblem.UnknownHero;
            if (!facts.SenderPlaysHero && (facts.HeroIsOtherPlayer || !facts.SenderLeadsHeroClan)) return SkillRequestProblem.NotYours;
            if (!facts.HeroPooled) return SkillRequestProblem.NotPooled;
            if (request.IsAuto) return facts.Affordable ? SkillRequestProblem.None : SkillRequestProblem.NothingToSpend;
            if (!IsSafeId(request.SkillId) || !facts.SkillKnown) return SkillRequestProblem.UnknownSkill;
            if (facts.AtMaxLevel) return SkillRequestProblem.AtMaxLevel;
            return facts.Affordable ? SkillRequestProblem.None : SkillRequestProblem.NotEnoughXp;
        }

        /// <summary>
        /// Fills the skill facts of <paramref name="facts"/> from the hero's slots with the pool's own maths: a raise is
        /// affordable when <see cref="SkillPool.CanRaise"/> says the pool pays for the skill's next level; automatic
        /// spending when <see cref="SkillPool.AutoInvest"/> would buy at least one level (run on a copy).
        /// </summary>
        public static SkillRequestFacts WithPoolFacts(SkillRequestFacts facts, SkillSpendRequest request, IReadOnlyList<SkillSlot> slots,
            Func<int, double> xpRequired, int maxLevel, AutoInvestMode mode)
        {
            facts.SkillKnown = false;
            facts.AtMaxLevel = false;
            facts.Affordable = false;
            if (slots == null || xpRequired == null) return facts;

            if (request.IsAuto)
            {
                var copy = new SkillSlot[slots.Count];
                for (var i = 0; i < copy.Length; i++)
                {
                    if (slots[i] == null) return facts;
                    copy[i] = slots[i].Clone();
                }

                facts.SkillKnown = true;
                facts.Affordable = SkillPool.AutoInvest(copy, xpRequired, maxLevel, mode, 1) > 0;
                return facts;
            }

            var index = IndexOf(slots, request.SkillId);
            if (index < 0) return facts;
            facts.SkillKnown = true;
            facts.AtMaxLevel = slots[index].Level >= maxLevel;
            facts.Affordable = SkillPool.CanRaise(slots, index, xpRequired, maxLevel);
            return facts;
        }

        /// <summary>Index of the slot with this skill id (ordinal), or -1.</summary>
        public static int IndexOf(IReadOnlyList<SkillSlot> slots, string skillId)
        {
            if (slots == null || string.IsNullOrEmpty(skillId)) return -1;
            for (var i = 0; i < slots.Count; i++)
            {
                if (slots[i] != null && string.Equals(slots[i].Id, skillId, StringComparison.Ordinal)) return i;
            }

            return -1;
        }

        /// <summary>The note the server sends the requester when it spends nothing (names optional).</summary>
        public static string ProblemText(SkillRequestProblem problem, string heroName = null, string skillName = null)
        {
            var hero = string.IsNullOrWhiteSpace(heroName) ? "that character" : heroName.Trim();
            var skill = string.IsNullOrWhiteSpace(skillName) ? "that skill" : skillName.Trim();
            switch (problem)
            {
                case SkillRequestProblem.Unreadable:
                    return NotePrefix + "the request couldn't be read; nothing was spent.";
                case SkillRequestProblem.RequestsOff:
                    return NotePrefix + "spending by hand is off in this campaign; the host spends every pool automatically (put focus points into the skills you want to train).";
                case SkillRequestProblem.PoolOff:
                    return NotePrefix + "the skill XP pool is switched off in this campaign.";
                case SkillRequestProblem.CannotSpend:
                    return NotePrefix + "the host's game can't spend skill XP (see the host's Scarcity & Steel log).";
                case SkillRequestProblem.BadLevels:
                    return NotePrefix + "a request buys 1 to " + MaxLevels.ToString(CultureInfo.InvariantCulture) + " levels; nothing was spent.";
                case SkillRequestProblem.UnknownHero:
                    return NotePrefix + "that character doesn't exist or is no longer alive.";
                case SkillRequestProblem.NotYours:
                    return NotePrefix + "you can only spend your own character's pool and those of your clan's companions and family.";
                case SkillRequestProblem.NotPooled:
                    return NotePrefix + hero + " has no skill pool (only player clans pool their skill XP).";
                case SkillRequestProblem.UnknownSkill:
                    return NotePrefix + "unknown skill; nothing was spent.";
                case SkillRequestProblem.AtMaxLevel:
                    return NotePrefix + hero + "'s " + skill + " is already at the maximum level.";
                case SkillRequestProblem.NotEnoughXp:
                    return NotePrefix + hero + "'s pool can't pay for the next level of " + skill + " yet.";
                case SkillRequestProblem.NothingToSpend:
                    return NotePrefix + "nothing affordable to spend for " + hero + " right now.";
                default:
                    return string.Empty;
            }
        }

        /// <summary>The note after a raise: "Skill pool: Rolf: Riding +2 (now 57)."</summary>
        public static string RaisedText(string heroName, string skillName, int raised, int level)
            => NotePrefix + Name(heroName) + ": " + Name(skillName) + " +" + raised.ToString(CultureInfo.InvariantCulture)
               + " (now " + level.ToString(CultureInfo.InvariantCulture) + ").";

        /// <summary>The note after automatic spending: "Skill pool: Rolf: spent automatically, 3 levels."</summary>
        public static string AutoSpentText(string heroName, int raised)
            => NotePrefix + Name(heroName) + ": spent automatically, " + raised.ToString(CultureInfo.InvariantCulture)
               + (raised == 1 ? " level." : " levels.");

        /// <summary>A server note about a skill pool request (clients recognise the answers by the prefix).</summary>
        public static bool IsNote(string text) => text != null && text.StartsWith(NotePrefix, StringComparison.Ordinal);

        /// <summary>The note without its prefix, for the window's status line.</summary>
        public static string WithoutPrefix(string note)
            => IsNote(note) ? note.Substring(NotePrefix.Length) : note ?? string.Empty;

        /// <summary>
        /// Answers after which a client stops sending requests for the session: requests off, pool off, or the host's
        /// game can't spend. The other answers concern one request only.
        /// </summary>
        public static bool ClosesRequests(string note)
            => note != null && (note == ProblemText(SkillRequestProblem.RequestsOff) || note == ProblemText(SkillRequestProblem.PoolOff)
                                || note == ProblemText(SkillRequestProblem.CannotSpend) || note == HostIgnoredText);

        private static string Name(string name) => string.IsNullOrWhiteSpace(name) ? "?" : name.Trim();
    }
}
