using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Skills
{
    /// <summary>A perk as the tree sees it: id, the skill value it needs, and the perk it excludes (if any).</summary>
    public sealed class PerkInfo
    {
        public PerkInfo(string id, int required, string alternativeId = null)
        {
            Id = id;
            Required = required;
            AlternativeId = string.IsNullOrEmpty(alternativeId) ? null : alternativeId;
        }

        public string Id { get; }

        /// <summary>Skill value needed (vanilla PerkObject.RequiredSkillValue).</summary>
        public int Required { get; }

        /// <summary>The other perk of the pair: picking one rules out the other. Null for a single perk.</summary>
        public string AlternativeId { get; }

        public override string ToString() => Id + "@" + Required + (AlternativeId != null ? " | " + AlternativeId : string.Empty);
    }

    /// <summary>All perks of one skill that need the same skill value: one node of the tree.</summary>
    public sealed class PerkTier
    {
        public PerkTier(int required, IReadOnlyList<PerkInfo> perks)
        {
            Required = required;
            Perks = perks;
        }

        public int Required { get; }

        public IReadOnlyList<PerkInfo> Perks { get; }
    }

    /// <summary>What a perk looks like in the tree for one hero.</summary>
    public enum PerkState
    {
        /// <summary>The skill is below the perk's value.</summary>
        Locked = 0,

        /// <summary>Reached, but the tier below has no pick yet (vanilla asks for the perks in order).</summary>
        NeedsEarlierPick = 1,

        /// <summary>Can be picked now.</summary>
        Available = 2,

        /// <summary>The hero has it.</summary>
        Picked = 3,

        /// <summary>The hero took the other perk of the pair.</summary>
        OtherChosen = 4
    }

    /// <summary>Why a perk can't be picked (None: it can).</summary>
    public enum PerkPickProblem
    {
        None = 0,
        UnknownPerk = 1,
        AlreadyPicked = 2,
        OtherChosen = 3,
        SkillTooLow = 4,
        EarlierTierFirst = 5
    }

    /// <summary>
    /// The skill tree of one skill: nodes at every perk tier (v1.5.7 perks: a required skill value, mostly in pairs of
    /// alternatives), a mastery stretch above the last tier up to the level cap with milestone markers, and the rules
    /// for picking perks. The rules are vanilla's character screen rules (SkillVM/PerkVM): a perk needs its skill value,
    /// its alternative must not be taken, and the tier below must have a pick (vanilla's "previous perk selected").
    /// Used by the window on every machine and by the co-op host's check, so both always agree.
    /// </summary>
    public static class SkillTree
    {
        /// <summary>
        /// Groups perks into tiers by required value (ascending). Within a tier the input order is kept, except that a
        /// perk's alternative is moved right after it so pairs stay side by side. Perks without an id and repeated ids
        /// (first wins) are left out.
        /// </summary>
        public static IReadOnlyList<PerkTier> BuildTiers(IEnumerable<PerkInfo> perks)
        {
            var byRequired = new SortedDictionary<int, List<PerkInfo>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (perks != null)
            {
                foreach (var perk in perks)
                {
                    if (perk == null || string.IsNullOrEmpty(perk.Id) || !seen.Add(perk.Id)) continue;
                    if (!byRequired.TryGetValue(perk.Required, out var list))
                    {
                        list = new List<PerkInfo>();
                        byRequired.Add(perk.Required, list);
                    }

                    list.Add(perk);
                }
            }

            var tiers = new List<PerkTier>(byRequired.Count);
            foreach (var pair in byRequired) tiers.Add(new PerkTier(pair.Key, PairUp(pair.Value)));
            return tiers;
        }

        private static IReadOnlyList<PerkInfo> PairUp(List<PerkInfo> perks)
        {
            var ordered = new List<PerkInfo>(perks.Count);
            var placed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var perk in perks)
            {
                if (!placed.Add(perk.Id)) continue;
                ordered.Add(perk);
                if (perk.AlternativeId == null || placed.Contains(perk.AlternativeId)) continue;
                var alternative = perks.Find(p => string.Equals(p.Id, perk.AlternativeId, StringComparison.Ordinal));
                if (alternative == null) continue;
                placed.Add(alternative.Id);
                ordered.Add(alternative);
            }

            return ordered;
        }

        /// <summary>Index of the tier holding the perk, or -1.</summary>
        public static int TierOf(IReadOnlyList<PerkTier> tiers, string perkId)
        {
            if (tiers == null || string.IsNullOrEmpty(perkId)) return -1;
            for (var t = 0; t < tiers.Count; t++)
            {
                foreach (var perk in tiers[t].Perks)
                {
                    if (string.Equals(perk.Id, perkId, StringComparison.Ordinal)) return t;
                }
            }

            return -1;
        }

        /// <summary>The perk with this id, or null.</summary>
        public static PerkInfo Find(IReadOnlyList<PerkTier> tiers, string perkId)
        {
            var t = TierOf(tiers, perkId);
            if (t < 0) return null;
            foreach (var perk in tiers[t].Perks)
            {
                if (string.Equals(perk.Id, perkId, StringComparison.Ordinal)) return perk;
            }

            return null;
        }

        /// <summary>True if the hero has any perk of the tier.</summary>
        public static bool TierHasPick(PerkTier tier, Func<string, bool> isPicked)
        {
            if (tier == null || isPicked == null) return false;
            foreach (var perk in tier.Perks)
            {
                if (isPicked(perk.Id)) return true;
            }

            return false;
        }

        /// <summary>State of perk <paramref name="perk"/> (in tier <paramref name="tierIndex"/>) for a hero at <paramref name="level"/>.</summary>
        public static PerkState StateOf(IReadOnlyList<PerkTier> tiers, int tierIndex, PerkInfo perk, int level, Func<string, bool> isPicked)
        {
            if (perk == null || isPicked == null) return PerkState.Locked;
            if (isPicked(perk.Id)) return PerkState.Picked;
            if (perk.AlternativeId != null && isPicked(perk.AlternativeId)) return PerkState.OtherChosen;
            if (level < perk.Required) return PerkState.Locked;
            if (tierIndex > 0 && tiers != null && tierIndex <= tiers.Count && !TierHasPick(tiers[tierIndex - 1], isPicked))
                return PerkState.NeedsEarlierPick;
            return PerkState.Available;
        }

        /// <summary>Whether the hero may pick the perk now, and if not, why (the co-op host's check).</summary>
        public static PerkPickProblem CheckPick(IReadOnlyList<PerkTier> tiers, string perkId, int level, Func<string, bool> isPicked)
        {
            var tier = TierOf(tiers, perkId);
            var perk = tier < 0 ? null : Find(tiers, perkId);
            if (perk == null || isPicked == null) return PerkPickProblem.UnknownPerk;
            switch (StateOf(tiers, tier, perk, level, isPicked))
            {
                case PerkState.Picked:
                    return PerkPickProblem.AlreadyPicked;
                case PerkState.OtherChosen:
                    return PerkPickProblem.OtherChosen;
                case PerkState.Locked:
                    return PerkPickProblem.SkillTooLow;
                case PerkState.NeedsEarlierPick:
                    return PerkPickProblem.EarlierTierFirst;
                default:
                    return PerkPickProblem.None;
            }
        }

        /// <summary>Number of tiers with a perk the hero can pick right now (the "perks to pick" badge).</summary>
        public static int PicksWaiting(IReadOnlyList<PerkTier> tiers, int level, Func<string, bool> isPicked)
        {
            if (tiers == null || isPicked == null) return 0;
            var count = 0;
            for (var t = 0; t < tiers.Count; t++)
            {
                foreach (var perk in tiers[t].Perks)
                {
                    if (StateOf(tiers, t, perk, level, isPicked) != PerkState.Available) continue;
                    count++;
                    break;
                }
            }

            return count;
        }

        /// <summary>
        /// How far along the path from node value <paramref name="from"/> to <paramref name="to"/> a skill at
        /// <paramref name="level"/> is: 0 at or below <paramref name="from"/>, 1 at or above <paramref name="to"/>.
        /// </summary>
        public static double Fill(int level, int from, int to)
        {
            if (to <= from) return level >= to ? 1 : 0;
            if (level <= from) return 0;
            if (level >= to) return 1;
            return (level - from) / (double)(to - from);
        }

        /// <summary>
        /// Milestone markers of the mastery stretch: every multiple of <paramref name="step"/> above the last perk tier
        /// and below the cap, then the cap itself. Empty when the cap is not above the last tier; just the cap when the
        /// step is not positive.
        /// </summary>
        public static IReadOnlyList<int> Milestones(int lastTierRequired, int maxLevel, int step)
        {
            var list = new List<int>();
            if (maxLevel <= lastTierRequired) return list;
            if (step > 0)
            {
                var first = (lastTierRequired / step + 1) * (long)step;
                for (var value = first; value < maxLevel; value += step) list.Add((int)value);
            }

            list.Add(maxLevel);
            return list;
        }

        /// <summary>
        /// The next node above <paramref name="level"/>: the lowest perk tier or milestone value higher than it. The cap
        /// when nothing else is left below it; -1 once the skill is at the cap.
        /// </summary>
        public static int NextNode(int level, IReadOnlyList<PerkTier> tiers, IReadOnlyList<int> milestones, int maxLevel)
        {
            if (level >= maxLevel) return -1;
            var next = maxLevel;
            if (tiers != null)
            {
                foreach (var tier in tiers)
                {
                    if (tier.Required > level && tier.Required < next) next = tier.Required;
                }
            }

            if (milestones != null)
            {
                foreach (var value in milestones)
                {
                    if (value > level && value < next) next = value;
                }
            }

            return next;
        }

        /// <summary>
        /// The highest node at or below <paramref name="level"/>: a perk tier or milestone value, or 0 (the root). Where the
        /// overview's progress bar towards <see cref="NextNode"/> starts.
        /// </summary>
        public static int PreviousNode(int level, IReadOnlyList<PerkTier> tiers, IReadOnlyList<int> milestones)
        {
            var previous = 0;
            if (tiers != null)
            {
                foreach (var tier in tiers)
                {
                    if (tier.Required <= level && tier.Required > previous) previous = tier.Required;
                }
            }

            if (milestones != null)
            {
                foreach (var value in milestones)
                {
                    if (value <= level && value > previous) previous = value;
                }
            }

            return previous;
        }
    }
}
