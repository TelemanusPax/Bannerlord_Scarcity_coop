using System;
using System.Collections.Generic;
using System.Text;

namespace ScarcityAndSteel.Core.Culture
{
    /// <summary>Settlement kinds that take part in the culture mixture. Hideouts and special places do not.</summary>
    public enum SettlementKind
    {
        Village = 0,
        Castle = 1,
        Town = 2
    }

    /// <summary>Fixed facts about one settlement: where it is and, for a village, the fortification it belongs to.</summary>
    public sealed class MixtureSite
    {
        public MixtureSite(string id, SettlementKind kind, double x, double y, string boundId = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Kind = kind;
            X = x;
            Y = y;
            BoundId = string.IsNullOrEmpty(boundId) ? null : boundId;
        }

        public string Id { get; }
        public SettlementKind Kind { get; }
        public double X { get; }
        public double Y { get; }

        /// <summary>For a village, the StringId of its bound town or castle; otherwise null.</summary>
        public string BoundId { get; }
    }

    /// <summary>
    /// The inputs of one settlement that can change from day to day. They are read from synchronised game state
    /// (owner realm, governor), so every machine in a co-op session feeds the same values into the step.
    /// </summary>
    public readonly struct SiteInputs
    {
        public SiteInputs(string realmCulture, string governorCulture)
        {
            RealmCulture = string.IsNullOrEmpty(realmCulture) ? null : realmCulture;
            GovernorCulture = string.IsNullOrEmpty(governorCulture) ? null : governorCulture;
        }

        /// <summary>Culture of the realm that holds the settlement (its kingdom, or the clan itself without one).</summary>
        public string RealmCulture { get; }

        /// <summary>Culture of a town's or castle's governor; null without one. Ignored for villages (they use their fortification's).</summary>
        public string GovernorCulture { get; }
    }

    /// <summary>
    /// Weights of the daily drift step. Everything is per day and relative to a village's inertia of 1, so a pull of
    /// 0.02 moves a village about 2% of the way toward the puller's culture per day (less once others pull back).
    /// </summary>
    public sealed class DriftParameters
    {
        /// <summary>Neighbours closer than this (map units) pull; the pull fades smoothly to zero at the radius.</summary>
        public double Radius { get; set; } = 50;

        /// <summary>Pull of a neighbour of source weight 1 standing right next to the settlement.</summary>
        public double NeighbourPull { get; set; } = 0.025;

        /// <summary>Pull along a bound-village link (village to its fortification and back), times the source weight.</summary>
        public double BoundPull { get; set; } = 0.02;

        public double TownSource { get; set; } = 1.0;
        public double CastleSource { get; set; } = 0.6;
        public double VillageSource { get; set; } = 0.3;

        public double TownInertia { get; set; } = 2.0;
        public double CastleInertia { get; set; } = 1.5;
        public double VillageInertia { get; set; } = 1.0;

        /// <summary>Pull of a town's or castle's governor toward the governor's own culture.</summary>
        public double GovernorPull { get; set; } = 0.006;

        /// <summary>Villages feel their fortification's governor at this fraction of the governor pull.</summary>
        public double VillageGovernorFactor { get; set; } = 0.5;

        /// <summary>Realm pull on the first day of tenure.</summary>
        public double RealmBase { get; set; } = 0.002;

        /// <summary>Realm pull added for every uninterrupted day of tenure (it never stops growing, so the realm always wins).</summary>
        public double RealmGrowth { get; set; } = 0.00012;

        public double Source(SettlementKind kind)
        {
            switch (kind)
            {
                case SettlementKind.Town: return TownSource;
                case SettlementKind.Castle: return CastleSource;
                default: return VillageSource;
            }
        }

        public double Inertia(SettlementKind kind)
        {
            switch (kind)
            {
                case SettlementKind.Town: return TownInertia;
                case SettlementKind.Castle: return CastleInertia;
                default: return VillageInertia;
            }
        }

        /// <summary>Realm pull after <paramref name="tenureDays"/> uninterrupted days.</summary>
        public double RealmPull(int tenureDays) => RealmBase + RealmGrowth * Math.Max(0, tenureDays);
    }

    /// <summary>The persistent culture state of one settlement.</summary>
    public sealed class MixtureEntry
    {
        public MixtureEntry(string builderCulture)
        {
            BuilderCulture = builderCulture;
        }

        /// <summary>Culture the settlement was built by (its culture when the mixture started). Scenes and map look stay this.</summary>
        public string BuilderCulture { get; set; }

        /// <summary>Culture of the realm whose uninterrupted tenure is being counted; null when no realm pulls.</summary>
        public string RealmCulture { get; set; }

        /// <summary>Uninterrupted days under realms of <see cref="RealmCulture"/>.</summary>
        public int TenureDays { get; set; }

        /// <summary>How much the mixture moved in the last daily step, in parts per million (half the summed absolute change).</summary>
        public int MovedToday { get; set; }

        /// <summary>Culture StringId to parts per million; the values add up to exactly <see cref="CultureDrift.Million"/>.</summary>
        public SortedDictionary<string, int> Parts { get; } = new SortedDictionary<string, int>(StringComparer.Ordinal);

        public int PartsOf(string culture)
        {
            if (culture == null) return 0;
            return Parts.TryGetValue(culture, out var value) ? value : 0;
        }

        public double Share(string culture) => PartsOf(culture) / (double)CultureDrift.Million;

        /// <summary>
        /// The culture with the largest share. On an exact tie <paramref name="preferOnTie"/> wins if it is among the
        /// tied cultures, otherwise the ordinally first one.
        /// </summary>
        public string Leader(string preferOnTie = null)
        {
            string best = null;
            var bestParts = -1;
            foreach (var kv in Parts)
            {
                if (kv.Value > bestParts)
                {
                    best = kv.Key;
                    bestParts = kv.Value;
                }
            }

            if (preferOnTie != null && bestParts >= 0 && PartsOf(preferOnTie) == bestParts) return preferOnTie;
            return best;
        }

        public bool IsValid()
        {
            if (Parts.Count == 0) return false;
            long total = 0;
            foreach (var kv in Parts)
            {
                if (kv.Value < 0 || string.IsNullOrEmpty(kv.Key)) return false;
                total += kv.Value;
            }

            return total == CultureDrift.Million;
        }

        public MixtureEntry Clone()
        {
            var copy = new MixtureEntry(BuilderCulture)
            {
                RealmCulture = RealmCulture,
                TenureDays = TenureDays,
                MovedToday = MovedToday
            };
            foreach (var kv in Parts) copy.Parts[kv.Key] = kv.Value;
            return copy;
        }
    }

    /// <summary>Culture mixtures of every settlement plus the day of the last step. Saved as one string.</summary>
    public sealed class MixtureState
    {
        /// <summary>Campaign day index of the last daily step (or of initialisation); -1 when never set.</summary>
        public long LastStepDay { get; set; } = -1;

        public Dictionary<string, MixtureEntry> Entries { get; } = new Dictionary<string, MixtureEntry>(StringComparer.Ordinal);

        public MixtureEntry Find(string settlementId)
        {
            if (settlementId == null) return null;
            Entries.TryGetValue(settlementId, out var entry);
            return entry;
        }

        /// <summary>A short stable hash of the whole state, for comparing machines in a co-op session.</summary>
        public string Fingerprint()
        {
            var hash = 2166136261u;
            void Mix(string s)
            {
                foreach (var ch in s ?? string.Empty)
                {
                    hash ^= ch;
                    hash *= 16777619u;
                }

                hash ^= '|';
                hash *= 16777619u;
            }

            Mix(LastStepDay.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var ids = new List<string>(Entries.Keys);
            ids.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (var id in ids)
            {
                var e = Entries[id];
                sb.Clear();
                sb.Append(id).Append(';').Append(e.RealmCulture).Append(';').Append(e.TenureDays);
                foreach (var kv in e.Parts) sb.Append(';').Append(kv.Key).Append('=').Append(kv.Value);
                Mix(sb.ToString());
            }

            return hash.ToString("x8");
        }
    }
}
