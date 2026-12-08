using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// Bookkeeping for one purchase of several recruits whose price included recruiting-rights fees: every volunteer
    /// slot counts once (the purchase itself takes a slot only once), fees add up per settlement in the order they
    /// were first seen, and the lords are paid only if the purchase went through (the buyer's gold dropped).
    /// </summary>
    /// <typeparam name="TSeller">The notable offering the volunteers.</typeparam>
    /// <typeparam name="TSettlement">The settlement whose lord receives the fee.</typeparam>
    public sealed class RecruitFeeLedger<TSeller, TSettlement>
        where TSeller : class
        where TSettlement : class
    {
        private readonly HashSet<KeyValuePair<TSeller, int>> _slots = new HashSet<KeyValuePair<TSeller, int>>();
        private readonly List<TSettlement> _order = new List<TSettlement>();
        private readonly Dictionary<TSettlement, long> _fees = new Dictionary<TSettlement, long>();

        /// <summary>The buyer's gold before the purchase.</summary>
        public long GoldBefore { get; set; }

        /// <summary>Claims a volunteer slot; false if it was already claimed in this purchase or is invalid.</summary>
        public bool TryClaimSlot(TSeller seller, int index)
            => seller != null && index >= 0 && _slots.Add(new KeyValuePair<TSeller, int>(seller, index));

        /// <summary>Adds a fee owed to the lord of <paramref name="settlement"/>; zero or negative fees are ignored.</summary>
        public void AddFee(TSettlement settlement, long fee)
        {
            if (settlement == null || fee <= 0) return;
            if (_fees.TryGetValue(settlement, out var sum))
            {
                _fees[settlement] = sum > long.MaxValue - fee ? long.MaxValue : sum + fee;
                return;
            }

            _fees.Add(settlement, fee);
            _order.Add(settlement);
        }

        public bool HasFees => _order.Count > 0;

        /// <summary>The fees per settlement, in the order the settlements were first seen.</summary>
        public IReadOnlyList<KeyValuePair<TSettlement, long>> Fees
        {
            get
            {
                var list = new List<KeyValuePair<TSettlement, long>>(_order.Count);
                foreach (var settlement in _order) list.Add(new KeyValuePair<TSettlement, long>(settlement, _fees[settlement]));
                return list;
            }
        }

        public long Total
        {
            get
            {
                long total = 0;
                foreach (var fee in _fees.Values) total = total > long.MaxValue - fee ? long.MaxValue : total + fee;
                return total;
            }
        }

        /// <summary>A purchase took the buyer's gold (it failed, or bought nothing, when the gold didn't drop).</summary>
        public static bool PurchaseCommitted(long goldBefore, long goldAfter) => goldAfter < goldBefore;
    }
}
