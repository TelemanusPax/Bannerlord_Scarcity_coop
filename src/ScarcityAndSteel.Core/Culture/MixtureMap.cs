using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Culture
{
    /// <summary>
    /// Who pulls on whom: neighbours within the radius (with a distance weight) and bound-village links. Built once
    /// from the fixed settlement layout; sites are kept in ordinal StringId order so every machine iterates alike.
    /// </summary>
    public sealed class MixtureMap
    {
        private readonly MixtureSite[] _sites;
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly int[][] _neighbours;
        private readonly double[][] _closeness;
        private readonly int[] _bound;
        private readonly int[][] _boundVillages;

        public MixtureMap(IEnumerable<MixtureSite> sites, double radius)
        {
            if (sites == null) throw new ArgumentNullException(nameof(sites));
            var list = new List<MixtureSite>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var s in sites)
            {
                if (s != null && seen.Add(s.Id)) list.Add(s);
            }

            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            _sites = list.ToArray();
            for (var i = 0; i < _sites.Length; i++) _index[_sites[i].Id] = i;

            Radius = radius > 0 ? radius : 0;
            var r2 = Radius * Radius;
            _neighbours = new int[_sites.Length][];
            _closeness = new double[_sites.Length][];
            var ns = new List<int>();
            var ks = new List<double>();
            for (var i = 0; i < _sites.Length; i++)
            {
                ns.Clear();
                ks.Clear();
                for (var j = 0; j < _sites.Length; j++)
                {
                    if (i == j || r2 <= 0) continue;
                    var dx = _sites[i].X - _sites[j].X;
                    var dy = _sites[i].Y - _sites[j].Y;
                    var d2 = dx * dx + dy * dy;
                    if (d2 >= r2) continue;
                    var k = 1 - d2 / r2;
                    ns.Add(j);
                    ks.Add(k * k);
                }

                _neighbours[i] = ns.ToArray();
                _closeness[i] = ks.ToArray();
            }

            _bound = new int[_sites.Length];
            var villages = new List<int>[_sites.Length];
            for (var i = 0; i < _sites.Length; i++)
            {
                _bound[i] = -1;
                var site = _sites[i];
                if (site.Kind != SettlementKind.Village || site.BoundId == null) continue;
                if (!_index.TryGetValue(site.BoundId, out var b) || b == i || _sites[b].Kind == SettlementKind.Village) continue;
                _bound[i] = b;
                (villages[b] ?? (villages[b] = new List<int>())).Add(i);
            }

            _boundVillages = new int[_sites.Length][];
            for (var i = 0; i < _sites.Length; i++) _boundVillages[i] = villages[i]?.ToArray() ?? Array.Empty<int>();
        }

        public double Radius { get; }

        public int Count => _sites.Length;

        public MixtureSite this[int index] => _sites[index];

        public int IndexOf(string id)
        {
            if (id == null) return -1;
            return _index.TryGetValue(id, out var i) ? i : -1;
        }

        /// <summary>Neighbours of site <paramref name="index"/> within the radius, in ascending index order.</summary>
        public IReadOnlyList<int> NeighboursOf(int index) => _neighbours[index];

        /// <summary>Closeness weights matching <see cref="NeighboursOf"/>: (1 - (d/R)^2)^2, 1 next door, 0 at the radius.</summary>
        public IReadOnlyList<double> ClosenessOf(int index) => _closeness[index];

        /// <summary>For a village, the index of its fortification; otherwise -1.</summary>
        public int BoundOf(int index) => _bound[index];

        /// <summary>For a town or castle, the indices of its villages.</summary>
        public IReadOnlyList<int> VillagesOf(int index) => _boundVillages[index];
    }
}
