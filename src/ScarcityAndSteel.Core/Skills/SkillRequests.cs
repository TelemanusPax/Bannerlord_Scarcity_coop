using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// A co-op player's request from the skill tree, as the hidden chat tag carries it to the server:
    /// <c>[sns:skill:Player_1:Riding:5]</c> raises one skill by up to 5 levels (the tree's "+1", "+5" and "to the next
    /// node" buttons); <c>[sns:skill:Player_1:*]</c> spends the pool automatically; <c>[sns:skill:Player_1:+ridingNomadicTraditions]</c>
    /// picks a perk ('+' can't appear in an id, so a perk tag never reads as a skill tag).
    /// </summary>
    public struct SkillSpendRequest
    {
        /// <summary>StringId of the hero whose pool is spent or who takes the perk.</summary>
        public string HeroId;

        /// <summary>
        /// StringId of the skill to raise, <see cref="SkillRequests.AutoSkill"/> to spend automatically, or
        /// <see cref="SkillRequests.PerkSkill"/> for a perk pick.
        /// </summary>
        public string SkillId;

        /// <summary>Most levels to buy (1 to <see cref="SkillRequests.MaxLevels"/>); 0 when spending automatically or picking a perk.</summary>
        public int Levels;

        /// <summary>StringId of the perk to pick; null for the other requests.</summary>
        public string PerkId;

        public bool IsAuto => SkillId == SkillRequests.AutoSkill;

        public bool IsPerk => SkillId == SkillRequests.PerkSkill;

        public static SkillSpendRequest Raise(string heroId, string skillId, int levels)
            => new SkillSpendRequest { HeroId = heroId, SkillId = skillId, Levels = levels };

        public static SkillSpendRequest Auto(string heroId)
            => new SkillSpendRequest { HeroId = heroId, SkillId = SkillRequests.AutoSkill, Levels = 0 };

        public static SkillSpendRequest Perk(string heroId, string perkId)
            => new SkillSpendRequest { HeroId = heroId, SkillId = SkillRequests.PerkSkill, Levels = 0, PerkId = perkId };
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

        /// <summary>This game may hand out perks (the authority).</summary>
        public bool CanPickPerks;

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

        /// <summary>Perk picks: the perk exists and belongs to a skill.</summary>
        public bool PerkKnown;

        /// <summary>Perk picks: the tree's verdict for this hero (<see cref="SkillTree.CheckPick"/>).</summary>
        public PerkPickProblem PerkCheck;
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
        NothingToSpend = 12,
        UnknownPerk = 13,
        PerkAlreadyPicked = 14,
        PerkOtherChosen = 15,
        PerkSkillTooLow = 16,
        PerkEarlierTierFirst = 17
    }

    /// <summary>
    /// Co-op requests from the skill tree over Coop's chat: the request tag, the server's check and the notes it sends
    /// back. Distinct from the recruiting-rights tags (<c>[sns:ask:...]</c> and so on): a skill tag never parses as a
    /// rights tag and the other way round.
    /// </summary>
    public static class SkillRequests
    {
        public const string TagStart = "[sns:skill:";

        /// <summary>Skill field of a request to spend the pool automatically.</summary>
        public const string AutoSkill = "*";

        /// <summary>Skill field of a perk pick (the tag carries it as '+' in front of the perk id).</summary>
        public const string PerkSkill = "+";

        /// <summary>Most levels one request may buy: up to the highest level the game's XP numbers can hold.</summary>
        public const int MaxLevels = SkillXpCurve.HighestRepresentableLevel;

        /// <summary>Longest hero, skill or perk id a tag carries.</summary>
        public const int MaxIdLength = 64;

        /// <summary>Every note the server sends back starts with this (clients recognise the answers by it).</summary>
        public const string NotePrefix = "Skill tree: ";

        /// <summary>What a client shows when the host's game let the request through to Coop's own router.</summary>
        public const string HostIgnoredText =
            NotePrefix + "the host didn't take the request (its Scarcity & Steel chat check isn't running); the host spends every pool automatically.";

        /// <summary>Cheap pre-check (every chat line passes through it on the server).</summary>
        public static bool MightContainRequest(string text)
            => text != null && text.IndexOf(TagStart, StringComparison.Ordinal) >= 0;

        /// <summary>A hero, skill or perk id the tag can carry: 1 to 64 ASCII letters, digits, '_', '-' or '.'.</summary>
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

        /// <summary>
        /// Safe ids; 1 to <see cref="MaxLevels"/> levels for a raise, none for automatic spending or a perk pick (which
        /// also needs a safe perk id).
        /// </summary>
        public static bool IsValid(SkillSpendRequest request)
        {
            if (!IsSafeId(request.HeroId)) return false;
            if (request.IsAuto) return request.Levels == 0 && request.PerkId == null;
            if (request.IsPerk) return request.Levels == 0 && IsSafeId(request.PerkId);
            return request.PerkId == null && IsSafeId(request.SkillId) && request.Levels >= 1 && request.Levels <= MaxLevels;
        }

        /// <summary>The tag for a request, or null when the request can't be expressed (see <see cref="IsValid"/>).</summary>
        public static string FormatTag(SkillSpendRequest request)
        {
            if (!IsValid(request)) return null;
            if (request.IsAuto) return TagStart + request.HeroId + ":" + AutoSkill + "]";
            if (request.IsPerk) return TagStart + request.HeroId + ":" + PerkSkill + request.PerkId + "]";
            return TagStart + request.HeroId + ":" + request.SkillId + ":" + request.Levels.ToString(CultureInfo.InvariantCulture) + "]";
        }

        /// <summary>
        /// Reads a request. The whole message (trimmed) must be exactly one tag: safe ids, and for a raise a level count
        /// from 1 to <see cref="MaxLevels"/> in plain digits (no sign, no leading zero); automatic spending and perk
        /// picks have none.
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
                if (!IsSafeId(fields[0])) return false;
                if (fields[1] == AutoSkill)
                {
                    request = SkillSpendRequest.Auto(fields[0]);
                    return true;
                }

                if (fields[1].Length <= PerkSkill.Length || !fields[1].StartsWith(PerkSkill, StringComparison.Ordinal)) return false;
                var perkId = fields[1].Substring(PerkSkill.Length);
                if (!IsSafeId(perkId)) return false;
                request = SkillSpendRequest.Perk(fields[0], perkId);
                return true;
            }

            if (fields.Length != 3 || !IsSafeId(fields[0]) || !IsSafeId(fields[1]) || !TryParseLevels(fields[2], out var levels)) return false;
            request = SkillSpendRequest.Raise(fields[0], fields[1], levels);
            return true;
        }

        private static bool TryParseLevels(string text, out int levels)
        {
            levels = 0;
            var digits = MaxLevels.ToString(CultureInfo.InvariantCulture).Length;
            if (string.IsNullOrEmpty(text) || text.Length > digits || text[0] == '0') return false;
            foreach (var c in text)
            {
                if (c < '0' || c > '9') return false;
            }

            levels = int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
            return levels >= 1 && levels <= MaxLevels;
        }

        /// <summary>
        /// The server's check of a request. Order: requests allowed; for a perk pick then the authority, hero,
        /// ownership (the sender's own character, or a hero of the sender's clan that no other player plays), perk and
        /// the tree's verdict; for spending pool on, spending possible, level count, hero, ownership, pooled, then for
        /// a raise skill, level cap and cost, for automatic spending whether anything is affordable.
        /// </summary>
        public static SkillRequestProblem Check(SkillSpendRequest request, SkillRequestFacts facts)
        {
            if (!facts.RequestsOn) return SkillRequestProblem.RequestsOff;
            if (request.IsPerk) return CheckPerk(request, facts);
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

        private static SkillRequestProblem CheckPerk(SkillSpendRequest request, SkillRequestFacts facts)
        {
            if (!facts.CanPickPerks) return SkillRequestProblem.CannotSpend;
            if (request.Levels != 0) return SkillRequestProblem.BadLevels;
            if (!IsSafeId(request.HeroId) || !facts.HeroFound) return SkillRequestProblem.UnknownHero;
            if (!facts.SenderPlaysHero && (facts.HeroIsOtherPlayer || !facts.SenderLeadsHeroClan)) return SkillRequestProblem.NotYours;
            if (!IsSafeId(request.PerkId) || !facts.PerkKnown) return SkillRequestProblem.UnknownPerk;
            switch (facts.PerkCheck)
            {
                case PerkPickProblem.None:
                    return SkillRequestProblem.None;
                case PerkPickProblem.AlreadyPicked:
                    return SkillRequestProblem.PerkAlreadyPicked;
                case PerkPickProblem.OtherChosen:
                    return SkillRequestProblem.PerkOtherChosen;
                case PerkPickProblem.SkillTooLow:
                    return SkillRequestProblem.PerkSkillTooLow;
                case PerkPickProblem.EarlierTierFirst:
                    return SkillRequestProblem.PerkEarlierTierFirst;
                default:
                    return SkillRequestProblem.UnknownPerk;
            }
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
            if (slots == null || xpRequired == null || request.IsPerk) return facts;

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

        /// <summary>
        /// Fills the perk facts from the perk's skill tree and the hero's level in that skill (<paramref name="tiers"/>
        /// null: the perk is unknown).
        /// </summary>
        public static SkillRequestFacts WithPerkFacts(SkillRequestFacts facts, SkillSpendRequest request, IReadOnlyList<PerkTier> tiers,
            int skillLevel, Func<string, bool> isPicked)
        {
            facts.PerkKnown = false;
            facts.PerkCheck = PerkPickProblem.UnknownPerk;
            if (!request.IsPerk || tiers == null || isPicked == null) return facts;
            facts.PerkCheck = SkillTree.CheckPick(tiers, request.PerkId, skillLevel, isPicked);
            facts.PerkKnown = facts.PerkCheck != PerkPickProblem.UnknownPerk;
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

        /// <summary>
        /// The note the server sends the requester when it does nothing (names optional; for the perk problems the
        /// second name is the perk's).
        /// </summary>
        public static string ProblemText(SkillRequestProblem problem, string heroName = null, string skillName = null)
        {
            var hero = string.IsNullOrWhiteSpace(heroName) ? "that character" : heroName.Trim();
            var skill = string.IsNullOrWhiteSpace(skillName) ? "that skill" : skillName.Trim();
            switch (problem)
            {
                case SkillRequestProblem.Unreadable:
                    return NotePrefix + "the request couldn't be read; nothing was changed.";
                case SkillRequestProblem.RequestsOff:
                    return NotePrefix + "spending by hand is off in this campaign; the host spends every pool automatically.";
                case SkillRequestProblem.PoolOff:
                    return NotePrefix + "the skill XP pool is switched off in this campaign.";
                case SkillRequestProblem.CannotSpend:
                    return NotePrefix + "the host's game can't spend skill XP or hand out perks (see the host's Scarcity & Steel log).";
                case SkillRequestProblem.BadLevels:
                    return NotePrefix + "a request buys 1 to " + MaxLevels.ToString(CultureInfo.InvariantCulture) + " levels; nothing was spent.";
                case SkillRequestProblem.UnknownHero:
                    return NotePrefix + "that character doesn't exist or is no longer alive.";
                case SkillRequestProblem.NotYours:
                    return NotePrefix + "you can only develop your own character and your clan's companions and family.";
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
                case SkillRequestProblem.UnknownPerk:
                    return NotePrefix + "unknown perk; nothing was picked.";
                case SkillRequestProblem.PerkAlreadyPicked:
                    return NotePrefix + hero + " already has " + Perk(skillName) + ".";
                case SkillRequestProblem.PerkOtherChosen:
                    return NotePrefix + hero + " already took the other perk of the pair to " + Perk(skillName) + ".";
                case SkillRequestProblem.PerkSkillTooLow:
                    return NotePrefix + hero + "'s skill is still too low for " + Perk(skillName) + ".";
                case SkillRequestProblem.PerkEarlierTierFirst:
                    return NotePrefix + hero + " must pick a perk of the tier below " + Perk(skillName) + " first.";
                default:
                    return string.Empty;
            }
        }

        /// <summary>The note after a raise: "Skill tree: Rolf: Riding +2 (now 57)."</summary>
        public static string RaisedText(string heroName, string skillName, int raised, int level)
            => NotePrefix + Name(heroName) + ": " + Name(skillName) + " +" + raised.ToString(CultureInfo.InvariantCulture)
               + " (now " + level.ToString(CultureInfo.InvariantCulture) + ").";

        /// <summary>The note after automatic spending: "Skill tree: Rolf: spent automatically, 3 levels."</summary>
        public static string AutoSpentText(string heroName, int raised)
            => NotePrefix + Name(heroName) + ": spent automatically, " + raised.ToString(CultureInfo.InvariantCulture)
               + (raised == 1 ? " level." : " levels.");

        /// <summary>The note after a perk pick: "Skill tree: Rolf took Nomadic Traditions."</summary>
        public static string PerkPickedText(string heroName, string perkName)
            => NotePrefix + Name(heroName) + " took " + Name(perkName) + ".";

        /// <summary>A server note about a skill tree request (clients recognise the answers by the prefix).</summary>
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

        private static string Perk(string name) => string.IsNullOrWhiteSpace(name) ? "that perk" : name.Trim();
    }
}
