using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>
    /// The best food state a machine has for one town or castle. The authority (single-player, the co-op host's
    /// server) has the live state. A co-op player's game has the state from the save it joined with, replaced by the
    /// authority's answer to a "food.state" query once one arrives.
    /// </summary>
    internal sealed class FoodView
    {
        private static readonly Dictionary<string, KeyValuePair<string, FoodState>> Parsed =
            new Dictionary<string, KeyValuePair<string, FoodState>>(StringComparer.Ordinal);

        private readonly FoodState _answer;
        private readonly FoodState _local;

        private FoodView(FoodDataSource source, string id, TownFood town, FoodState answer, FoodState local)
        {
            Source = source;
            Town = town ?? new TownFood(id);
            _answer = answer;
            _local = local;
        }

        public FoodDataSource Source { get; }

        /// <summary>The town's state (a new empty one when nothing is known yet). Treat it as read only.</summary>
        public TownFood Town { get; }

        /// <summary>The day the authority wrote the answer, or -1.</summary>
        public long AnswerDay => _answer?.Day ?? -1;

        /// <summary>
        /// A bound village's record. An answer carries every record the authority has for the town's villages, so a
        /// village missing from it has none (recovered).
        /// </summary>
        public VillageFood Village(string id) => _answer != null ? _answer.Village(id) : _local?.Village(id);

        public static FoodView For(Town town)
        {
            var id = town?.Settlement?.StringId;
            var local = FoodCampaignBehavior.Instance?.State;
            if (NetworkRole.IsAuthority || string.IsNullOrEmpty(id))
                return new FoodView(FoodDataSource.Live, id, local?.Town(id), null, local);

            var answer = AnswerFor(id);
            if (answer != null) return new FoodView(FoodDataSource.Answer, id, answer.Town(id), answer, local);
            return new FoodView(FoodDataSource.Save, id, local?.Town(id), null, local);
        }

        /// <summary>The authority's last answer about this town, parsed (kept until a newer answer comes).</summary>
        private static FoodState AnswerFor(string id)
        {
            var raw = SnsNet.Cached(FoodGame.TopicState, id);
            if (string.IsNullOrEmpty(raw)) return null;
            lock (Parsed)
            {
                if (Parsed.TryGetValue(id, out var known) && ReferenceEquals(known.Key, raw)) return known.Value;
                var state = FoodSerializer.Read(raw, out var problem);
                if (problem != null) Log.Debug("[" + FoodGame.FeatureId + "] answer for " + id + ": " + problem);
                Parsed[id] = new KeyValuePair<string, FoodState>(raw, state);
                return state;
            }
        }

        public static void Forget()
        {
            lock (Parsed) Parsed.Clear();
        }
    }
}
