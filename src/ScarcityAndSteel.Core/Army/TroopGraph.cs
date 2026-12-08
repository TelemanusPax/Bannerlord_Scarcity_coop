using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Army
{
    /// <summary>
    /// Troop upgrade trees reduced to what the templates need. A troop line's role comes from where it ends up: the
    /// role vector of a troop is the share of each <see cref="TroopRole"/> among the troops it can finally become,
    /// assuming each upgrade branch is equally likely (a leaf troop is 100% its own role). So a Khuzait Nomad counts as
    /// a quarter each of infantry, archer, cavalry and horse archer, and a Noble's Son as a horse archer.
    /// </summary>
    public sealed class TroopGraph
    {
        private readonly Dictionary<string, Node> _nodes = new Dictionary<string, Node>(StringComparer.Ordinal);
        private bool _cached;

        public int Count => _nodes.Count;

        /// <summary>Adds a troop (once; later calls for the same id are ignored).</summary>
        public void AddTroop(string id, int tier, TroopRole ownRole)
        {
            if (string.IsNullOrEmpty(id) || _nodes.ContainsKey(id)) return;
            Invalidate();
            _nodes[id] = new Node(id, tier, ownRole);
        }

        public void AddUpgrade(string fromId, string toId)
        {
            if (fromId == null || toId == null || string.Equals(fromId, toId, StringComparison.Ordinal)) return;
            if (!_nodes.TryGetValue(fromId, out var from) || from.Upgrades.Contains(toId)) return;
            Invalidate();
            from.Upgrades.Add(toId);
        }

        private void Invalidate()
        {
            if (!_cached) return;
            foreach (var n in _nodes.Values) n.Vector = null;
            _cached = false;
        }

        public bool Contains(string id) => id != null && _nodes.ContainsKey(id);

        public int TierOf(string id) => id != null && _nodes.TryGetValue(id, out var n) ? n.Tier : 0;

        public IReadOnlyList<string> UpgradesOf(string id) =>
            id != null && _nodes.TryGetValue(id, out var n) ? (IReadOnlyList<string>)n.Upgrades : Array.Empty<string>();

        /// <summary>Role vector (sums to 1) of a troop, or null for an unknown troop.</summary>
        public double[] RoleVector(string id)
        {
            if (id == null || !_nodes.TryGetValue(id, out var node)) return null;
            return (double[])Vector(node, 0).Clone();
        }

        /// <summary>True when <paramref name="troopId"/> is <paramref name="rootId"/> or one of its upgrades (any depth).</summary>
        public bool IsInLine(string troopId, string rootId)
        {
            if (troopId == null || rootId == null || !_nodes.ContainsKey(rootId)) return false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<string>();
            stack.Push(rootId);
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (!seen.Add(id)) continue;
                if (string.Equals(id, troopId, StringComparison.Ordinal)) return true;
                if (!_nodes.TryGetValue(id, out var n)) continue;
                foreach (var u in n.Upgrades) stack.Push(u);
            }

            return false;
        }

        /// <summary>
        /// The troop of another line that best stands in for <paramref name="troopId"/>: start at
        /// <paramref name="newRootId"/> and keep upgrading toward the branch whose role vector is most
        /// <see cref="Similarity">similar</see> to the original troop's, until the original tier (or the end of the
        /// line) is reached. Deterministic (ties go to the ordinally first id). Null when either troop is unknown.
        /// </summary>
        public string Equivalent(string troopId, string newRootId)
        {
            if (!_nodes.TryGetValue(troopId ?? string.Empty, out var original) || !_nodes.TryGetValue(newRootId ?? string.Empty, out var current))
            {
                return null;
            }

            var want = Vector(original, 0);
            var guard = 0;
            while (current.Tier < original.Tier && current.Upgrades.Count > 0 && guard++ < 32)
            {
                Node best = null;
                var bestScore = double.NegativeInfinity;
                foreach (var id in current.Upgrades)
                {
                    if (!_nodes.TryGetValue(id, out var candidate)) continue;
                    var score = Similarity(want, Vector(candidate, 0));
                    if (best == null || score > bestScore || (score == bestScore && string.CompareOrdinal(candidate.Id, best.Id) < 0))
                    {
                        best = candidate;
                        bestScore = score;
                    }
                }

                if (best == null) break;
                current = best;
            }

            return current.Id;
        }

        // How well one role stands in for another: the same role fully; a bow and a crossbow largely; a horse
        // archer partly for a horseman or a foot archer; foot and horse melee a little. Symmetric.
        private static readonly double[,] RoleSimilarity =
        {
            //            Inf  Arch  Xbow  Cav   HA
            /* Inf  */ { 1.0, 0.0, 0.0, 0.2, 0.0 },
            /* Arch */ { 0.0, 1.0, 0.7, 0.0, 0.4 },
            /* Xbow */ { 0.0, 0.7, 1.0, 0.0, 0.2 },
            /* Cav  */ { 0.2, 0.0, 0.0, 1.0, 0.5 },
            /* HA   */ { 0.0, 0.4, 0.2, 0.5, 1.0 }
        };

        /// <summary>
        /// How well a troop with role vector <paramref name="b"/> stands in for one with <paramref name="a"/>: 1 for
        /// the same pure role, 0 for unrelated roles, partial credit for related ones (bow and crossbow, horse archer
        /// and horseman or archer).
        /// </summary>
        public static double Similarity(IReadOnlyList<double> a, IReadOnlyList<double> b)
        {
            var sum = 0d;
            for (var r = 0; r < ArmyTemplates.RoleCount; r++)
            {
                if (a[r] == 0) continue;
                for (var s = 0; s < ArmyTemplates.RoleCount; s++) sum += a[r] * b[s] * RoleSimilarity[r, s];
            }

            return sum;
        }

        private double[] Vector(Node node, int depth)
        {
            if (node.Vector != null) return node.Vector;
            _cached = true;
            var v = new double[ArmyTemplates.RoleCount];
            if (node.Upgrades.Count == 0 || depth > 32 || node.Visiting)
            {
                v[(int)node.Role] = 1;
                if (node.Upgrades.Count == 0 || depth > 32) node.Vector = v;
                return v;
            }

            node.Visiting = true;
            var known = 0;
            foreach (var id in node.Upgrades)
            {
                if (!_nodes.TryGetValue(id, out var child)) continue;
                var cv = Vector(child, depth + 1);
                for (var r = 0; r < v.Length; r++) v[r] += cv[r];
                known++;
            }

            node.Visiting = false;
            if (known == 0)
            {
                v[(int)node.Role] = 1;
            }
            else
            {
                for (var r = 0; r < v.Length; r++) v[r] /= known;
            }

            node.Vector = v;
            return v;
        }

        private sealed class Node
        {
            public Node(string id, int tier, TroopRole role)
            {
                Id = id;
                Tier = tier;
                Role = role;
            }

            public string Id { get; }
            public int Tier { get; }
            public TroopRole Role { get; }
            public List<string> Upgrades { get; } = new List<string>(2);
            public double[] Vector { get; set; }
            public bool Visiting { get; set; }
        }
    }
}
