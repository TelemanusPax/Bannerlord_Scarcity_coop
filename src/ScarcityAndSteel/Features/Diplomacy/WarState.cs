using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Features.Culture;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// What every part of the war area reads: the war ledger this machine sees, exhaustion, claims and the
    /// "Reunify the Empire" goal. Exhaustion is computed from the game's own per-war statistics (StanceLink: troop
    /// casualties, sieges and town sieges won, raids won, war start date), which the game saves and Coop
    /// synchronises, so it is the same on every machine. Main thread only.
    /// </summary>
    internal static class WarState
    {
        internal const string FeatureId = "war";

        /// <summary>SnsNet query a co-op player's game sends for the authority's ledger (key <see cref="QueryKey"/>).</summary>
        internal const string QueryTopic = "war.state";

        internal const string QueryKey = "all";

        private static WarTuning _tuning;

        internal static WarTuning Tuning()
        {
            var values = Settings.Current;
            var t = _tuning;
            if (t == null || !ReferenceEquals(t.Source, values))
            {
                t = WarTuning.From(values);
                _tuning = t;
            }

            return t;
        }

        /// <summary>
        /// The ledger this machine sees: the authority's own; in a co-op player's game the last "war.state" answer, or
        /// the copy in the save it joined with. Null when no campaign runs.
        /// </summary>
        internal static WarLedger Ledger => WarBehavior.Instance?.View;

        internal static Kingdom FindKingdom(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var k in Kingdom.All)
            {
                if (k != null && string.Equals(k.StringId, id, StringComparison.Ordinal)) return k;
            }

            return null;
        }

        /// <summary>The faction holding a settlement now (StringId), or null.</summary>
        internal static string OwnerOf(string settlementId)
        {
            if (string.IsNullOrEmpty(settlementId)) return null;
            return Settlement.Find(settlementId)?.MapFaction?.StringId;
        }

        internal static string NameOf(string settlementId)
        {
            var s = string.IsNullOrEmpty(settlementId) ? null : Settlement.Find(settlementId);
            return s?.Name?.ToString() ?? settlementId;
        }

        internal static string KingdomName(string kingdomId)
        {
            var k = FindKingdom(kingdomId);
            if (k != null) return k.Name?.ToString() ?? kingdomId;
            foreach (var clan in Clan.All)
            {
                if (clan != null && string.Equals(clan.StringId, kingdomId, StringComparison.Ordinal)) return clan.Name?.ToString() ?? kingdomId;
            }

            return kingdomId;
        }

        // ------------------------------------------------------------------ exhaustion

        /// <summary><paramref name="self"/>'s exhaustion in its war with <paramref name="enemy"/> (0 when not at war or off).</summary>
        internal static float Exhaustion(IFaction self, IFaction enemy)
        {
            var t = Tuning();
            if (!t.Exhaustion || !TryStats(self, enemy, out var stats)) return 0f;
            return WarExhaustion.Compute(stats, t);
        }

        /// <summary>The game's statistics of <paramref name="self"/>'s ongoing war with <paramref name="enemy"/>.</summary>
        internal static bool TryStats(IFaction self, IFaction enemy, out WarStats stats)
        {
            stats = default;
            if (self == null || enemy == null || ReferenceEquals(self, enemy)) return false;
            var stance = self.GetStanceWith(enemy);
            if (stance == null || !stance.IsAtWar) return false;
            stats = WarExhaustion.FromGameStats(stance.GetCasualties(self), stance.GetSuccessfulSieges(self),
                stance.GetSuccessfulSieges(enemy), stance.GetSuccessfulTownSieges(enemy), stance.GetSuccessfulRaids(enemy),
                stance.WarStartDate.ElapsedDaysUntilNow);
            return true;
        }

        /// <summary>
        /// The highest exhaustion of <paramref name="kingdom"/> in its ongoing wars with other kingdoms. Wars without end are
        /// left out: they would hold the realm back from every other war for good.
        /// </summary>
        internal static float WorstOngoingExhaustion(Kingdom kingdom)
        {
            if (kingdom == null || !Tuning().Exhaustion) return 0f;
            var worst = 0f;
            foreach (var other in Kingdom.All)
            {
                if (other == null || other == kingdom || other.IsEliminated || !kingdom.IsAtWarWith(other)) continue;
                var exhaustion = Exhaustion(kingdom, other);
                if (exhaustion > worst && !EndlessWars.Between(kingdom, other)) worst = exhaustion;
            }

            return worst;
        }

        /// <summary>Exhaustion <paramref name="kingdom"/> still carries from its last war with <paramref name="other"/>.</summary>
        internal static float Residual(Kingdom kingdom, Kingdom other)
        {
            var t = Tuning();
            if (kingdom == null || other == null || !t.Exhaustion) return 0f;
            var last = Ledger?.LastEnded(kingdom.StringId, other.StringId);
            if (last == null) return 0f;
            var days = (float)((CampaignTime.Now.ToHours - last.EndHour) / CampaignTime.HoursInDay);
            return WarExhaustion.Residual(last.ExhaustionOf(kingdom.StringId), days, t.RecoveryPerWeek);
        }

        // ------------------------------------------------------------------ claims

        /// <summary>
        /// Who built a settlement (culture StringId). The culture area keeps every settlement's builders' culture in
        /// its saved mixture (Settlement.Culture follows the people there); without that record the settlement's own
        /// culture is still the builders' (the game re-reads it from the map data and never changes it).
        /// </summary>
        internal static string FoundingCulture(Settlement settlement)
        {
            if (settlement == null) return null;
            string builder = null;
            try
            {
                builder = CultureMixtureBehavior.Instance?.EntryOf(settlement)?.BuilderCulture;
            }
            catch (Exception ex)
            {
                Log.Debug("[" + FeatureId + "] builders' culture of " + settlement.StringId + " unreadable: " + ex.Message);
            }

            return !string.IsNullOrEmpty(builder) ? builder : settlement.Culture?.StringId;
        }

        /// <summary>Whether "Reunify the Empire" is on and <paramref name="faction"/> is one of the three living empire kingdoms.</summary>
        internal static bool IsReunifyClaimant(IFaction faction) =>
            faction is Kingdom k && !k.IsEliminated && Empire.IsClaimant(k.StringId) && Tuning().Reunify;

        internal static bool IsImperialPair(IFaction a, IFaction b) =>
            a != null && b != null && !ReferenceEquals(a, b) && IsReunifyClaimant(a) && IsReunifyClaimant(b);

        /// <summary>The living reunify claimants' StringIds (empty when the goal is off).</summary>
        internal static List<string> ReunifyClaimants()
        {
            var list = new List<string>(3);
            if (!Tuning().Reunify) return list;
            foreach (var k in Kingdom.All)
            {
                if (k != null && !k.IsEliminated && Empire.IsClaimant(k.StringId)) list.Add(k.StringId);
            }

            return list;
        }

        /// <summary>
        /// Towns the Empire built that <paramref name="claimant"/> does not hold, optionally only those
        /// <paramref name="holder"/> holds. Empty unless the claimant carries "Reunify the Empire".
        /// </summary>
        internal static List<Settlement> ReunifyTargets(Kingdom claimant, IFaction holder = null)
        {
            var list = new List<Settlement>();
            if (!IsReunifyClaimant(claimant)) return list;
            if (holder != null)
            {
                foreach (var s in holder.Settlements)
                {
                    if (IsReunifyTarget(claimant, s)) list.Add(s);
                }

                return list;
            }

            foreach (var s in Settlement.All)
            {
                if (IsReunifyTarget(claimant, s)) list.Add(s);
            }

            return list;
        }

        private static bool IsReunifyTarget(Kingdom claimant, Settlement s) =>
            s != null && s.IsTown && s.IsActive && !ReferenceEquals(s.MapFaction, claimant) &&
            Empire.Claims(claimant.StringId, FoundingCulture(s), s.MapFaction?.StringId);

        /// <summary><paramref name="side"/>'s claims against <paramref name="other"/>, counted against who holds each town now.</summary>
        internal static ClaimTally Tally(Kingdom side, Kingdom other)
        {
            if (side == null || other == null) return default;
            var t = Tuning();
            var war = t.Claims ? Ledger?.Active(side.StringId, other.StringId) : null;
            List<string> reunify = null;
            if (IsReunifyClaimant(side))
            {
                var towns = ReunifyTargets(side, other);
                if (towns.Count > 0)
                {
                    reunify = new List<string>(towns.Count);
                    foreach (var s in towns) reunify.Add(s.StringId);
                }
            }

            return WarDecisions.Tally(side.StringId, other.StringId, war, reunify, OwnerOf);
        }

        /// <summary>
        /// Every claim the AI should pursue now: claims of ongoing wars (when war goals are on) and reunify claims on
        /// towns held by a kingdom the claimant is at war with. Pairs of (claimant kingdom, claimed town).
        /// </summary>
        internal static void CollectPursuedClaims(List<KeyValuePair<Kingdom, Settlement>> into)
        {
            into.Clear();
            var t = Tuning();
            var ledger = Ledger;
            if (t.Claims && ledger != null)
            {
                foreach (var w in ledger.Wars)
                {
                    if (!w.IsActive) continue;
                    foreach (var c in w.Claims)
                    {
                        var k = FindKingdom(c.Claimant);
                        var s = Settlement.Find(c.Settlement);
                        if (k != null && s != null && !k.IsEliminated) into.Add(new KeyValuePair<Kingdom, Settlement>(k, s));
                    }
                }
            }

            if (!t.Reunify) return;
            foreach (var k in Kingdom.All)
            {
                if (!IsReunifyClaimant(k)) continue;
                foreach (var s in ReunifyTargets(k))
                {
                    if (s.MapFaction != null && k.IsAtWarWith(s.MapFaction)) into.Add(new KeyValuePair<Kingdom, Settlement>(k, s));
                }
            }
        }
    }
}
