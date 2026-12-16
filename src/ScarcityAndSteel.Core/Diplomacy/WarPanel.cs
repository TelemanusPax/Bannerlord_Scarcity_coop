using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Diplomacy
{
    /// <summary>A claim as one realm sees it in the Wars section.</summary>
    public enum ClaimView
    {
        /// <summary>Our claim, and we hold the town now.</summary>
        OursTaken,

        /// <summary>Our claim, still held by the enemy.</summary>
        OursHeldByEnemy,

        /// <summary>Our claim, held by a third realm now.</summary>
        OursElsewhere,

        /// <summary>The enemy's claim on our town, which we still hold.</summary>
        TheirsHeld,

        /// <summary>The enemy's claim on our town, which they took.</summary>
        TheirsLost,

        /// <summary>The enemy's claim on our town, held by a third realm now.</summary>
        TheirsElsewhere,
    }

    /// <summary>How good a row is for the realm (maps to the Governance window's tones).</summary>
    public enum RowTone
    {
        Neutral,
        Good,
        Warning,
        Bad,
    }

    /// <summary>One claim on a settlement, for the settlement's "War goals" section.</summary>
    public readonly struct SettlementClaim
    {
        public SettlementClaim(string claimant, string enemy, ClaimKind kind, bool reunify)
        {
            Claimant = claimant;
            Enemy = enemy;
            Kind = kind;
            Reunify = reunify;
        }

        public string Claimant { get; }

        /// <summary>The other side of the war the claim belongs to (null for a reunify claim).</summary>
        public string Enemy { get; }

        public ClaimKind Kind { get; }

        public bool Reunify { get; }
    }

    /// <summary>The content decisions of the Wars and War goals sections, as pure functions.</summary>
    public static class WarPanel
    {
        public static ClaimView ViewOf(bool ours, ClaimState state)
        {
            switch (state)
            {
                case ClaimState.Taken:
                    return ours ? ClaimView.OursTaken : ClaimView.TheirsLost;
                case ClaimState.Elsewhere:
                    return ours ? ClaimView.OursElsewhere : ClaimView.TheirsElsewhere;
                default:
                    return ours ? ClaimView.OursHeldByEnemy : ClaimView.TheirsHeld;
            }
        }

        public static RowTone ToneOf(ClaimView view)
        {
            switch (view)
            {
                case ClaimView.OursTaken:
                case ClaimView.TheirsHeld:
                    return RowTone.Good;
                case ClaimView.TheirsLost:
                    return RowTone.Bad;
                case ClaimView.TheirsElsewhere:
                    return RowTone.Warning;
                default:
                    return RowTone.Neutral;
            }
        }

        /// <summary>Own exhaustion: bad from the seek-peace exhaustion, a warning from half of it.</summary>
        public static RowTone OwnExhaustionTone(float exhaustion, WarTuning t)
        {
            var peaceAt = t?.PeaceAt ?? 60f;
            if (exhaustion >= peaceAt) return RowTone.Bad;
            if (exhaustion >= peaceAt / 2f) return RowTone.Warning;
            return RowTone.Neutral;
        }

        /// <summary>The enemy's exhaustion: good for us once the enemy would seek peace.</summary>
        public static RowTone EnemyExhaustionTone(float exhaustion, WarTuning t)
        {
            var peaceAt = t?.PeaceAt ?? 60f;
            return exhaustion >= peaceAt ? RowTone.Good : RowTone.Neutral;
        }

        /// <summary>A war's claims in display order for <paramref name="realm"/>: ours first, then theirs; by kind, then id.</summary>
        public static List<WarClaim> Ordered(WarRecord war, string realm)
        {
            var list = new List<WarClaim>();
            if (war == null) return list;
            list.AddRange(war.Claims);
            list.Sort((a, b) =>
            {
                var oa = string.Equals(a.Claimant, realm, StringComparison.Ordinal) ? 0 : 1;
                var ob = string.Equals(b.Claimant, realm, StringComparison.Ordinal) ? 0 : 1;
                if (oa != ob) return oa.CompareTo(ob);
                if (a.Kind != b.Kind) return a.Kind.CompareTo(b.Kind);
                return string.CompareOrdinal(a.Settlement, b.Settlement);
            });
            return list;
        }

        /// <summary>
        /// Everyone claiming one settlement: claims of ongoing wars in <paramref name="ledger"/> (when war goals are
        /// on), then "Reunify the Empire" claims of the living claimants (<paramref name="claimants"/>) when the
        /// settlement is a town the Empire built (<paramref name="foundingCulture"/>) that the claimant doesn't hold.
        /// </summary>
        public static List<SettlementClaim> ClaimsOn(string settlement, bool isTown, string holder, string foundingCulture,
            WarLedger ledger, IEnumerable<string> claimants, bool claimsOn, bool reunifyOn)
        {
            var list = new List<SettlementClaim>();
            if (string.IsNullOrEmpty(settlement)) return list;
            if (claimsOn && ledger != null)
            {
                foreach (var w in ledger.Wars)
                {
                    if (!w.IsActive) continue;
                    foreach (var c in w.Claims)
                    {
                        if (string.Equals(c.Settlement, settlement, StringComparison.Ordinal))
                            list.Add(new SettlementClaim(c.Claimant, w.OtherSide(c.Claimant), c.Kind, false));
                    }
                }

                list.Sort((a, b) => string.CompareOrdinal(a.Claimant, b.Claimant));
            }

            if (reunifyOn && isTown && claimants != null)
            {
                var reunify = new List<SettlementClaim>();
                foreach (var k in claimants)
                {
                    if (!Empire.Claims(k, foundingCulture, holder)) continue;
                    reunify.Add(new SettlementClaim(k, null, ClaimKind.War, true));
                }

                reunify.Sort((a, b) => string.CompareOrdinal(a.Claimant, b.Claimant));
                list.AddRange(reunify);
            }

            return list;
        }

        /// <summary>
        /// Which of the wars that started within the same hour are told one by one: all of them when they are few, else
        /// those of <paramref name="realm"/> (Middle-earth's great war opens some seventy in one day).
        /// <paramref name="others"/> counts the rest.
        /// </summary>
        public static List<WarRecord> Told(IReadOnlyList<WarRecord> wars, string realm, int few, out int others)
        {
            others = 0;
            var told = new List<WarRecord>();
            if (wars == null) return told;
            foreach (var war in wars)
            {
                if (war == null) continue;
                if (wars.Count <= few || (realm != null && war.Involves(realm))) told.Add(war);
                else others++;
            }

            return told;
        }

        /// <summary>Claims a side made when a war started (for the "war declared" message): kind War, in id order.</summary>
        public static List<string> ClaimsBy(WarRecord war, string claimant, ClaimKind kind)
        {
            var list = new List<string>();
            if (war == null) return list;
            foreach (var c in war.Claims)
            {
                if (c.Kind == kind && string.Equals(c.Claimant, claimant, StringComparison.Ordinal)) list.Add(c.Settlement);
            }

            list.Sort(StringComparer.Ordinal);
            return list;
        }

        /// <summary>Claims taken by their claimant by the end of a war (for the "peace" message), in claimant then id order.</summary>
        public static List<WarClaim> TakenAtEnd(WarRecord war)
        {
            var list = new List<WarClaim>();
            if (war == null) return list;
            foreach (var c in war.Claims)
            {
                if (c.FinalOwner != null && string.Equals(c.FinalOwner, c.Claimant, StringComparison.Ordinal)) list.Add(c);
            }

            list.Sort((a, b) =>
            {
                var k = string.CompareOrdinal(a.Claimant, b.Claimant);
                return k != 0 ? k : string.CompareOrdinal(a.Settlement, b.Settlement);
            });
            return list;
        }
    }
}
