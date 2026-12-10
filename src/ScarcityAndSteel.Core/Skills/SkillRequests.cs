using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>
    /// A co-op player's request from the skill tree, as the hidden chat tag carries it to the server:
    /// <c>[sns:skill:Player_1:Riding:5]</c> raises one skill by up to 5 levels (the tree's "+1", "+5" and "to the next
    /// node" buttons); <c>[sns:skill:Player_1:*]</c> spends the pool automatically; <c>[sns:skill:Player_1:+ridingNomadicTraditions]</c>
    /// picks a perk ('+' can't appear in an id, so a perk tag never reads as a skill tag);
    /// <c>[sns:skill:Player_1:+ridingNomadicTraditions:635]</c> takes it as the second perk of its tier for at most
    /// 635 pool XP (the price the player's tree showed).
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

        /// <summary>
        /// Second perk of a tier: the most pool XP the player agreed to pay (the price their tree showed, 1 to
        /// <see cref="SkillRequests.MaxPerkCost"/>). 0 for the other requests, including an ordinary perk pick.
        /// </summary>
        public long Cost;

        public bool IsAuto => SkillId == SkillRequests.AutoSkill;

        public bool IsPerk => SkillId == SkillRequests.PerkSkill;

        /// <summary>A perk pick that takes the second perk of a tier, paid with pool XP.</summary>
        public bool IsSecondPerk => IsPerk && Cost > 0;

        public static SkillSpendRequest Raise(string heroId, string skillId, int levels)
            => new SkillSpendRequest { HeroId = heroId, SkillId = skillId, Levels = levels };

        public static SkillSpendRequest Auto(string heroId)
            => new SkillSpendRequest { HeroId = heroId, SkillId = SkillRequests.AutoSkill, Levels = 0 };

        public static SkillSpendRequest Perk(string heroId, string perkId)
            => new SkillSpendRequest { HeroId = heroId, SkillId = SkillRequests.PerkSkill, Levels = 0, PerkId = perkId };

        public static SkillSpendRequest SecondPerk(string heroId, string perkId, long cost)
            => new SkillSpendRequest { HeroId = heroId, SkillId = SkillRequests.PerkSkill, Levels = 0, PerkId = perkId, Cost = cost };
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

        /// <summary>
        /// The sender's own character belongs to the hero's clan: after Coop's "join clan" both players of the merged
        /// clan develop its companions and family, the joined player's own included (DECISIONS CO23).
        /// </summary>
        public bool SenderInHeroClan;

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

        /// <summary>
        /// Perk picks: the tree's verdict for this hero (<see cref="SkillTree.CheckPick"/>, for a second perk
        /// <see cref="SkillTree.CheckSecondPick"/>).
        /// </summary>
        public PerkPickProblem PerkCheck;

        /// <summary>Second perks: the campaign lets heroes take both perks of a tier (skills.tree.both_perks).</summary>
        public bool SecondPerksOn;

        /// <summary>Second perks: the authority's price for the perk (<see cref="SkillTree.SecondPerkCost"/>; 0 if unknown).</summary>
        public long SecondCost;

        /// <summary>Second perks: the hero's pool holds at least <see cref="SecondCost"/>.</summary>
        public bool SecondAffordable;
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
        PerkEarlierTierFirst = 17,
        SecondPerkOff = 18,
        SecondPerkNeedsFirst = 19,
        SecondPerkPriceChanged = 20,
        SecondPerkNotEnoughXp = 21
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

        /// <summary>Highest second-perk price a tag carries (12 digits; the game's XP numbers stay far below it).</summary>
        public const long MaxPerkCost = 999999999999L;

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
        /// also needs a safe perk id, and a price from 0 to <see cref="MaxPerkCost"/>: above 0 for a second perk).
        /// </summary>
        public static bool IsValid(SkillSpendRequest request)
        {
            if (!IsSafeId(request.HeroId)) return false;
            if (request.IsPerk) return request.Levels == 0 && IsSafeId(request.PerkId) && request.Cost >= 0 && request.Cost <= MaxPerkCost;
            if (request.Cost != 0) return false;
            if (request.IsAuto) return request.Levels == 0 && request.PerkId == null;
            return request.PerkId == null && IsSafeId(request.SkillId) && request.Levels >= 1 && request.Levels <= MaxLevels;
        }

        /// <summary>The tag for a request, or null when the request can't be expressed (see <see cref="IsValid"/>).</summary>
        public static string FormatTag(SkillSpendRequest request)
        {
            if (!IsValid(request)) return null;
            if (request.IsAuto) return TagStart + request.HeroId + ":" + AutoSkill + "]";
            if (request.IsSecondPerk)
                return TagStart + request.HeroId + ":" + PerkSkill + request.PerkId + ":" + request.Cost.ToString(CultureInfo.InvariantCulture) + "]";
            if (request.IsPerk) return TagStart + request.HeroId + ":" + PerkSkill + request.PerkId + "]";
            return TagStart + request.HeroId + ":" + request.SkillId + ":" + request.Levels.ToString(CultureInfo.InvariantCulture) + "]";
        }

        /// <summary>
        /// Reads a request. The whole message (trimmed) must be exactly one tag: safe ids, and for a raise a level count
        /// from 1 to <see cref="MaxLevels"/> in plain digits (no sign, no leading zero); automatic spending and perk
        /// picks have none; a second perk carries its price from 1 to <see cref="MaxPerkCost"/> in plain digits.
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

            if (fields.Length != 3 || !IsSafeId(fields[0])) return false;
            if (fields[1].StartsWith(PerkSkill, StringComparison.Ordinal))
            {
                var secondId = fields[1].Substring(PerkSkill.Length);
                if (!IsSafeId(secondId) || !TryParseCost(fields[2], out var cost)) return false;
                request = SkillSpendRequest.SecondPerk(fields[0], secondId, cost);
                return true;
            }

            if (!IsSafeId(fields[1]) || !TryParseLevels(fields[2], out var levels)) return false;
            request = SkillSpendRequest.Raise(fields[0], fields[1], levels);
            return true;
        }

        private static bool TryParseLevels(string text, out int levels)
        {
            levels = 0;
            if (!IsPlainNumber(text, MaxLevels.ToString(CultureInfo.InvariantCulture).Length)) return false;
            levels = int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
            return levels >= 1 && levels <= MaxLevels;
        }

        private static bool TryParseCost(string text, out long cost)
        {
            cost = 0;
            if (!IsPlainNumber(text, MaxPerkCost.ToString(CultureInfo.InvariantCulture).Length)) return false;
            cost = long.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);
            return cost >= 1 && cost <= MaxPerkCost;
        }

        /// <summary>1 to <paramref name="maxDigits"/> ASCII digits without a leading zero.</summary>
        private static bool IsPlainNumber(string text, int maxDigits)
        {
            if (string.IsNullOrEmpty(text) || text.Length > maxDigits || text[0] == '0') return false;
            foreach (var c in text)
            {
                if (c < '0' || c > '9') return false;
            }

            return true;
        }

        /// <summary>
        /// The server's check of a request. Order: requests allowed; for a perk pick then the authority, hero,
        /// ownership (the sender's own character, or a hero of the sender's clan that no other player plays), perk and
        /// the tree's verdict; for spending pool on, spending possible, level count, hero, ownership, pooled, then for
        /// a raise skill, level cap and cost, for automatic spending whether anything is affordable. A second perk
        /// checks like a perk pick, plus second perks and the pool on and spending possible (after the authority),
        /// pooled (after ownership), and last the price (not above what the player agreed to) and whether the pool pays.
        /// </summary>
        public static SkillRequestProblem Check(SkillSpendRequest request, SkillRequestFacts facts)
        {
            if (!facts.RequestsOn) return SkillRequestProblem.RequestsOff;
            if (request.IsPerk) return CheckPerk(request, facts);
            if (!facts.PoolOn) return SkillRequestProblem.PoolOff;
            if (!facts.CanSpend) return SkillRequestProblem.CannotSpend;
            if (request.IsAuto ? request.Levels != 0 : (request.Levels < 1 || request.Levels > MaxLevels)) return SkillRequestProblem.BadLevels;
            if (!IsSafeId(request.HeroId) || !facts.HeroFound) return SkillRequestProblem.UnknownHero;
            if (!facts.SenderPlaysHero && (facts.HeroIsOtherPlayer || !(facts.SenderLeadsHeroClan || facts.SenderInHeroClan)))
                return SkillRequestProblem.NotYours;
            if (!facts.HeroPooled) return SkillRequestProblem.NotPooled;
            if (request.IsAuto) return facts.Affordable ? SkillRequestProblem.None : SkillRequestProblem.NothingToSpend;
            if (!IsSafeId(request.SkillId) || !facts.SkillKnown) return SkillRequestProblem.UnknownSkill;
            if (facts.AtMaxLevel) return SkillRequestProblem.AtMaxLevel;
            return facts.Affordable ? SkillRequestProblem.None : SkillRequestProblem.NotEnoughXp;
        }

        private static SkillRequestProblem CheckPerk(SkillSpendRequest request, SkillRequestFacts facts)
        {
            var second = request.IsSecondPerk;
            if (!facts.CanPickPerks) return SkillRequestProblem.CannotSpend;
            if (second)
            {
                if (!facts.SecondPerksOn || !facts.PoolOn) return SkillRequestProblem.SecondPerkOff;
                if (!facts.CanSpend) return SkillRequestProblem.CannotSpend;
            }

            if (request.Levels != 0 || request.Cost < 0 || request.Cost > MaxPerkCost) return SkillRequestProblem.BadLevels;
            if (!IsSafeId(request.HeroId) || !facts.HeroFound) return SkillRequestProblem.UnknownHero;
            if (!facts.SenderPlaysHero && (facts.HeroIsOtherPlayer || !(facts.SenderLeadsHeroClan || facts.SenderInHeroClan)))
                return SkillRequestProblem.NotYours;
            if (second && !facts.HeroPooled) return SkillRequestProblem.NotPooled;
            if (!IsSafeId(request.PerkId) || !facts.PerkKnown) return SkillRequestProblem.UnknownPerk;
            switch (facts.PerkCheck)
            {
                case PerkPickProblem.None:
                    break;
                case PerkPickProblem.AlreadyPicked:
                    return SkillRequestProblem.PerkAlreadyPicked;
                case PerkPickProblem.OtherChosen:
                    return SkillRequestProblem.PerkOtherChosen;
                case PerkPickProblem.SkillTooLow:
                    return SkillRequestProblem.PerkSkillTooLow;
                case PerkPickProblem.EarlierTierFirst:
                    return SkillRequestProblem.PerkEarlierTierFirst;
                case PerkPickProblem.FirstPerkMissing:
                    return SkillRequestProblem.SecondPerkNeedsFirst;
                default:
                    return SkillRequestProblem.UnknownPerk;
            }

            if (!second) return SkillRequestProblem.None;
            if (facts.SecondCost < 1 || facts.SecondCost > request.Cost) return SkillRequestProblem.SecondPerkPriceChanged;
            return facts.SecondAffordable ? SkillRequestProblem.None : SkillRequestProblem.SecondPerkNotEnoughXp;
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
        /// null: the perk is unknown). A second perk gets <see cref="SkillTree.CheckSecondPick"/>'s verdict.
        /// </summary>
        public static SkillRequestFacts WithPerkFacts(SkillRequestFacts facts, SkillSpendRequest request, IReadOnlyList<PerkTier> tiers,
            int skillLevel, Func<string, bool> isPicked)
        {
            facts.PerkKnown = false;
            facts.PerkCheck = PerkPickProblem.UnknownPerk;
            if (!request.IsPerk || tiers == null || isPicked == null) return facts;
            facts.PerkCheck = request.IsSecondPerk
                ? SkillTree.CheckSecondPick(tiers, request.PerkId, skillLevel, isPicked)
                : SkillTree.CheckPick(tiers, request.PerkId, skillLevel, isPicked);
            facts.PerkKnown = facts.PerkCheck != PerkPickProblem.UnknownPerk;
            return facts;
        }

        /// <summary>
        /// Fills the second-perk price facts: the authority's own price for the perk (<see cref="SkillTree.SecondPerkCost"/>
        /// at <paramref name="percent"/>) and whether the hero's pool (all of <paramref name="slots"/>) holds it. Unknown
        /// perk, no slots or not a second perk: price 0, not affordable.
        /// </summary>
        public static SkillRequestFacts WithSecondPerkPrice(SkillRequestFacts facts, SkillSpendRequest request, IReadOnlyList<PerkTier> tiers,
            IReadOnlyList<SkillSlot> slots, Func<int, double> xpRequired, int percent)
        {
            facts.SecondCost = 0;
            facts.SecondAffordable = false;
            if (!request.IsSecondPerk || tiers == null || slots == null || xpRequired == null) return facts;
            var perk = SkillTree.Find(tiers, request.PerkId);
            if (perk == null) return facts;
            foreach (var slot in slots)
            {
                if (slot == null) return facts;
            }

            facts.SecondCost = SkillTree.SecondPerkCost(perk.Required, percent, xpRequired);
            facts.SecondAffordable = CanPay(slots, facts.SecondCost, xpRequired);
            return facts;
        }

        /// <summary>True if the pool of <paramref name="slots"/> holds at least <paramref name="cost"/> XP.</summary>
        public static bool CanPay(IReadOnlyList<SkillSlot> slots, long cost, Func<int, double> xpRequired)
        {
            if (slots == null || xpRequired == null) return false;
            return SkillPool.Total(slots, xpRequired) + 1e-6 >= cost;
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
                case SkillRequestProblem.SecondPerkOff:
                    return NotePrefix + "taking both perks of a tier is switched off in this campaign (or the skill XP pool is).";
                case SkillRequestProblem.SecondPerkNeedsFirst:
                    return NotePrefix + hero + " must take the other perk of the pair to " + Perk(skillName) + " first.";
                case SkillRequestProblem.SecondPerkPriceChanged:
                    return NotePrefix + "the host's price for " + Perk(skillName) + " is higher than your skill tree showed (its settings differ); nothing was spent.";
                case SkillRequestProblem.SecondPerkNotEnoughXp:
                    return NotePrefix + hero + "'s pool can't pay for " + Perk(skillName) + " yet.";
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

        /// <summary>The note after a second perk: "Skill tree: Rolf also took Nomadic Traditions (635 XP from the pool)."</summary>
        public static string SecondPerkPickedText(string heroName, string perkName, long cost)
            => NotePrefix + Name(heroName) + " also took " + Name(perkName) + " (" + Xp(cost) + " from the pool).";

        /// <summary>An XP amount as the tree shows it: "6,350 XP" (invariant thousands separators).</summary>
        public static string Xp(long amount) => amount.ToString("N0", CultureInfo.InvariantCulture) + " XP";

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
