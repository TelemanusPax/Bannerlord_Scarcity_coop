using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RecruitFeeLedgerTests
    {
        private sealed class Notable
        {
        }

        private sealed class Fief
        {
            public Fief(string name) => Name = name;

            public string Name { get; }
        }

        [Fact]
        public void Each_slot_counts_once()
        {
            var ledger = new RecruitFeeLedger<Notable, Fief>();
            var a = new Notable();
            var b = new Notable();
            Assert.True(ledger.TryClaimSlot(a, 0));
            Assert.False(ledger.TryClaimSlot(a, 0));
            Assert.True(ledger.TryClaimSlot(a, 1));
            Assert.True(ledger.TryClaimSlot(b, 0));
            Assert.False(ledger.TryClaimSlot(null, 2));
            Assert.False(ledger.TryClaimSlot(b, -1));
        }

        [Fact]
        public void Fees_add_up_per_settlement_in_first_seen_order()
        {
            var ledger = new RecruitFeeLedger<Notable, Fief>();
            var town = new Fief("town");
            var village = new Fief("village");
            Assert.False(ledger.HasFees);

            ledger.AddFee(village, 30);
            ledger.AddFee(town, 40);
            ledger.AddFee(village, 25);
            ledger.AddFee(town, 0);
            ledger.AddFee(town, -10);
            ledger.AddFee(null, 99);

            Assert.True(ledger.HasFees);
            var fees = ledger.Fees;
            Assert.Equal(2, fees.Count);
            Assert.Same(village, fees[0].Key);
            Assert.Equal(55, fees[0].Value);
            Assert.Same(town, fees[1].Key);
            Assert.Equal(40, fees[1].Value);
            Assert.Equal(95, ledger.Total);
        }

        [Fact]
        public void Zero_fees_leave_nothing_to_pay()
        {
            var ledger = new RecruitFeeLedger<Notable, Fief>();
            ledger.AddFee(new Fief("town"), 0);
            Assert.False(ledger.HasFees);
            Assert.Empty(ledger.Fees);
            Assert.Equal(0, ledger.Total);
        }

        [Fact]
        public void Huge_sums_saturate()
        {
            var ledger = new RecruitFeeLedger<Notable, Fief>();
            var town = new Fief("town");
            ledger.AddFee(town, long.MaxValue - 1);
            ledger.AddFee(town, 5);
            ledger.AddFee(new Fief("village"), 5);
            Assert.Equal(long.MaxValue, ledger.Fees[0].Value);
            Assert.Equal(long.MaxValue, ledger.Total);
        }

        [Theory]
        [InlineData(1000, 900, true)]
        [InlineData(1000, 1000, false)]
        [InlineData(1000, 1200, false)]
        public void Lords_are_paid_only_when_the_buyer_paid(long before, long after, bool committed)
        {
            Assert.Equal(committed, RecruitFeeLedger<Notable, Fief>.PurchaseCommitted(before, after));
        }

        [Fact]
        public void Gold_before_is_kept()
        {
            var ledger = new RecruitFeeLedger<Notable, Fief> { GoldBefore = 1234 };
            Assert.Equal(1234, ledger.GoldBefore);
        }
    }
}
