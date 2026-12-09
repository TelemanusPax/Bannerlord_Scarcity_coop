using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Diplomacy
{
    /// <summary>A settlement on the campaign map: its StringId and position.</summary>
    public readonly struct MapPlace
    {
        public MapPlace(string id, float x, float y)
        {
            Id = id;
            X = x;
            Y = y;
        }

        public string Id { get; }
        public float X { get; }
        public float Y { get; }
    }

    /// <summary>
    /// Chooses a war's claims: the enemy towns on the border between the two realms, i.e. the ones nearest to the
    /// claimant's own towns and castles. Deterministic: ties go to the lower StringId (ordinal).
    /// </summary>
    public static class ClaimPicker
    {
        /// <summary>
        /// Up to <paramref name="count"/> ids from <paramref name="enemyTowns"/>, nearest first (distance to the
        /// nearest of <paramref name="ownPlaces"/>). Empty when the claimant has no places to measure from.
        /// </summary>
        public static List<string> NearestTowns(IReadOnlyList<MapPlace> enemyTowns, IReadOnlyList<MapPlace> ownPlaces, int count)
        {
            var result = new List<string>();
            if (enemyTowns == null || ownPlaces == null || ownPlaces.Count == 0 || count <= 0) return result;

            var scored = new List<KeyValuePair<string, float>>(enemyTowns.Count);
            foreach (var town in enemyTowns)
            {
                if (string.IsNullOrEmpty(town.Id)) continue;
                var best = float.MaxValue;
                foreach (var own in ownPlaces)
                {
                    var dx = town.X - own.X;
                    var dy = town.Y - own.Y;
                    var d = dx * dx + dy * dy;
                    if (d < best) best = d;
                }

                scored.Add(new KeyValuePair<string, float>(town.Id, best));
            }

            scored.Sort((a, b) =>
            {
                var c = a.Value.CompareTo(b.Value);
                return c != 0 ? c : string.CompareOrdinal(a.Key, b.Key);
            });

            foreach (var pair in scored)
            {
                if (result.Count >= count) break;
                if (!result.Contains(pair.Key)) result.Add(pair.Key);
            }

            return result;
        }
    }

    /// <summary>
    /// "Reunify the Empire": the three kingdoms that split the Calradic Empire each claim every town the Empire built
    /// that another realm holds. The claimants are the game's own three empire kingdoms (StringIds "empire",
    /// "empire_w", "empire_s"), whoever rules them; a new kingdom of imperial culture (a player's or a rebel one) is
    /// not a claimant. Who built a town is its founding culture (see docs/features/diplomacy.md), not its current one.
    /// </summary>
    public static class Empire
    {
        /// <summary>The game's culture id of the Empire.</summary>
        public const string CultureId = "empire";

        private static readonly string[] ClaimantIds = { "empire", "empire_w", "empire_s" };

        public static bool IsClaimant(string kingdomId)
        {
            if (string.IsNullOrEmpty(kingdomId)) return false;
            foreach (var id in ClaimantIds)
            {
                if (string.Equals(id, kingdomId, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        public static bool IsImperialPair(string a, string b) =>
            IsClaimant(a) && IsClaimant(b) && !string.Equals(a, b, StringComparison.Ordinal);

        /// <summary>Whether a town of this founding culture, held by <paramref name="holderId"/>, is claimed by <paramref name="claimantId"/>.</summary>
        public static bool Claims(string claimantId, string foundingCulture, string holderId) =>
            IsClaimant(claimantId) && string.Equals(foundingCulture, CultureId, StringComparison.Ordinal) &&
            !string.Equals(claimantId, holderId, StringComparison.Ordinal);
    }
}
