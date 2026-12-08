using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Culture
{
    /// <summary>
    /// The daily culture drift (spec section 9). Pure and deterministic: the same state, map, inputs and parameters
    /// give bit-identical results on every machine (only +, -, *, / on doubles in a fixed order, then integer
    /// parts per million by largest remainder), which is what lets every co-op machine replay the step itself.
    ///
    /// For each settlement the new mixture is the normalised sum of
    ///  * its own mixture times its inertia (a town is heavier than a village),
    ///  * every neighbour within the radius: pull * closeness * the neighbour's source weight (a town pulls harder
    ///    than a village) * the neighbour's mixture squared per culture (a settlement strongly of one culture radiates
    ///    more of it; a mixed one radiates less of everything),
    ///  * bound links (village and its fortification pull each other) with the same emission,
    ///  * the governor's culture (villages feel their fortification's governor more weakly),
    ///  * the realm's culture, with a weight that grows with every uninterrupted day of tenure and never stops
    ///    growing, so the realm always wins in the end; tenure restarts when the land passes to a realm of another
    ///    culture, so a border that keeps changing hands never turns.
    /// </summary>
    public static class CultureDrift
    {
        public const int Million = 1000000;

        /// <summary>An entry that is 100% one culture.</summary>
        public static MixtureEntry Pure(string culture, string builderCulture = null)
        {
            if (string.IsNullOrEmpty(culture)) throw new ArgumentException("culture required", nameof(culture));
            var entry = new MixtureEntry(builderCulture ?? culture);
            entry.Parts[culture] = Million;
            return entry;
        }

        /// <summary>
        /// Adds an entry for every site that has none: 100% of its current culture, built by that culture. When the
        /// current realm shares that culture the clock starts at <paramref name="initialTenureDays"/> (the realm has
        /// held its own land for a long time before the campaign starts, so its weight already anchors the mixture);
        /// a realm of another culture starts from day 0 like a fresh conquest. Returns how many were added.
        /// </summary>
        public static int EnsureEntries(MixtureMap map, MixtureState state, IReadOnlyDictionary<string, string> currentCultures,
            IReadOnlyDictionary<string, SiteInputs> inputs, int initialTenureDays)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (state == null) throw new ArgumentNullException(nameof(state));
            var added = 0;
            for (var i = 0; i < map.Count; i++)
            {
                var id = map[i].Id;
                if (state.Find(id) != null) continue;
                if (currentCultures == null || !currentCultures.TryGetValue(id, out var culture) || string.IsNullOrEmpty(culture)) continue;
                var entry = Pure(culture);
                var realm = inputs != null && inputs.TryGetValue(id, out var inp) ? inp.RealmCulture : null;
                entry.RealmCulture = realm;
                entry.TenureDays = string.Equals(realm, culture, StringComparison.Ordinal) ? Math.Max(0, initialTenureDays) : 0;
                state.Entries[id] = entry;
                added++;
            }

            return added;
        }

        /// <summary>Advances every settlement of the map by one day. Sites without an entry are skipped (and do not pull).</summary>
        public static void Step(MixtureMap map, MixtureState state, IReadOnlyDictionary<string, SiteInputs> inputs, DriftParameters p)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (p == null) throw new ArgumentNullException(nameof(p));

            var n = map.Count;
            var entries = new MixtureEntry[n];
            var siteInputs = new SiteInputs[n];
            var cultureSet = new SortedSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < n; i++)
            {
                entries[i] = state.Find(map[i].Id);
                if (inputs != null && inputs.TryGetValue(map[i].Id, out var inp)) siteInputs[i] = inp;
                if (entries[i] == null) continue;
                foreach (var kv in entries[i].Parts) cultureSet.Add(kv.Key);
                if (siteInputs[i].RealmCulture != null) cultureSet.Add(siteInputs[i].RealmCulture);
                if (siteInputs[i].GovernorCulture != null) cultureSet.Add(siteInputs[i].GovernorCulture);
            }

            var cultures = new string[cultureSet.Count];
            cultureSet.CopyTo(cultures);
            var c = cultures.Length;
            var cultureIndex = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var k = 0; k < c; k++) cultureIndex[cultures[k]] = k;

            // Yesterday's shares and emissions (squares), plus today's realm clock.
            var share = new double[n][];
            var emit = new double[n][];
            var realmIndex = new int[n];
            var realmPull = new double[n];
            var governorIndex = new int[n];
            for (var i = 0; i < n; i++)
            {
                realmIndex[i] = -1;
                governorIndex[i] = -1;
                var entry = entries[i];
                if (entry == null) continue;
                var s = new double[c];
                var e = new double[c];
                foreach (var kv in entry.Parts)
                {
                    var k = cultureIndex[kv.Key];
                    s[k] = kv.Value / (double)Million;
                    e[k] = s[k] * s[k];
                }

                share[i] = s;
                emit[i] = e;

                var realm = siteInputs[i].RealmCulture;
                if (string.Equals(realm, entry.RealmCulture, StringComparison.Ordinal))
                {
                    if (realm != null && entry.TenureDays < int.MaxValue - 1) entry.TenureDays++;
                }
                else
                {
                    entry.RealmCulture = realm;
                    entry.TenureDays = 0;
                }

                if (realm != null)
                {
                    realmIndex[i] = cultureIndex[realm];
                    realmPull[i] = p.RealmPull(entry.TenureDays);
                }

                if (map[i].Kind != SettlementKind.Village && siteInputs[i].GovernorCulture != null)
                {
                    governorIndex[i] = cultureIndex[siteInputs[i].GovernorCulture];
                }
            }

            // Today's mixtures, all computed from yesterday's (order of settlements does not matter).
            var next = new int[n][];
            var acc = new double[c];
            for (var i = 0; i < n; i++)
            {
                if (share[i] == null) continue;
                var site = map[i];
                var inertia = p.Inertia(site.Kind);
                for (var k = 0; k < c; k++) acc[k] = inertia * share[i][k];

                var neighbours = map.NeighboursOf(i);
                var closeness = map.ClosenessOf(i);
                for (var t = 0; t < neighbours.Count; t++)
                {
                    var j = neighbours[t];
                    if (emit[j] == null) continue;
                    var w = p.NeighbourPull * closeness[t] * p.Source(map[j].Kind);
                    AddScaled(acc, emit[j], w);
                }

                var bound = map.BoundOf(i);
                if (bound >= 0 && emit[bound] != null) AddScaled(acc, emit[bound], p.BoundPull * p.Source(map[bound].Kind));
                var villages = map.VillagesOf(i);
                for (var t = 0; t < villages.Count; t++)
                {
                    var v = villages[t];
                    if (emit[v] != null) AddScaled(acc, emit[v], p.BoundPull * p.Source(map[v].Kind));
                }

                if (site.Kind != SettlementKind.Village)
                {
                    if (governorIndex[i] >= 0) acc[governorIndex[i]] += p.GovernorPull;
                }
                else if (bound >= 0 && governorIndex[bound] >= 0)
                {
                    acc[governorIndex[bound]] += p.GovernorPull * p.VillageGovernorFactor;
                }

                if (realmIndex[i] >= 0) acc[realmIndex[i]] += realmPull[i];

                var total = 0d;
                for (var k = 0; k < c; k++) total += acc[k];
                if (!(total > 0)) continue;
                for (var k = 0; k < c; k++) acc[k] /= total;
                next[i] = Apportion(acc, Million);
            }

            for (var i = 0; i < n; i++)
            {
                var entry = entries[i];
                if (entry == null || next[i] == null) continue;
                long moved = 0;
                for (var k = 0; k < c; k++) moved += Math.Abs((long)next[i][k] - entry.PartsOf(cultures[k]));
                entry.MovedToday = (int)(moved / 2);
                entry.Parts.Clear();
                for (var k = 0; k < c; k++)
                {
                    if (next[i][k] > 0) entry.Parts[cultures[k]] = next[i][k];
                }
            }
        }

        /// <summary>
        /// Splits <paramref name="total"/> integer parts in proportion to <paramref name="shares"/> (which should add up
        /// to 1) by largest remainder; ties go to the lower index. The result always adds up to exactly
        /// <paramref name="total"/>.
        /// </summary>
        public static int[] Apportion(IReadOnlyList<double> shares, int total)
        {
            var count = shares.Count;
            var result = new int[count];
            var remainder = new double[count];
            long assigned = 0;
            for (var k = 0; k < count; k++)
            {
                var v = shares[k] > 0 ? shares[k] * total : 0;
                var f = Math.Floor(v);
                result[k] = (int)f;
                remainder[k] = v - f;
                assigned += result[k];
            }

            var left = total - assigned;
            if (left == 0 || count == 0) return result;
            var order = new int[count];
            for (var k = 0; k < count; k++) order[k] = k;
            Array.Sort(order, (a, b) =>
            {
                var cmp = remainder[b].CompareTo(remainder[a]);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });
            for (var t = 0; left > 0; t = (t + 1) % count)
            {
                result[order[t]]++;
                left--;
            }

            for (var t = count - 1; left < 0; t = (t + count - 1) % count)
            {
                if (result[order[t]] <= 0) continue;
                result[order[t]]--;
                left++;
            }

            return result;
        }

        private static void AddScaled(double[] acc, double[] values, double weight)
        {
            if (!(weight > 0)) return;
            for (var k = 0; k < acc.Length; k++) acc[k] += weight * values[k];
        }
    }
}
