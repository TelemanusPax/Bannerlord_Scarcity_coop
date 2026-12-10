using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class RecruitPricingTests
    {
        private static readonly RecruitPriceRules Rules = RecruitPriceRules.Defaults;

        private static RecruitPriceFacts OwnFief(bool tenantLevyPolicy = false)
            => new RecruitPriceFacts { OwnFief = true, TenantLevyPolicy = tenantLevyPolicy, Rights = RightsDecision.Free() };

        private static RecruitPriceFacts OtherLord(RightsDecision rights, bool rightsApply = true, bool hasOwner = true)
            => new RecruitPriceFacts { RightsApply = rightsApply, HasOwner = hasOwner, Rights = rights };

        [Fact]
        public void Defaults_match_the_settings_catalogue()
        {
            var defaults = SettingsValues.Defaults();
            Assert.Equal(defaults.GetBool(K.RecruitOwnFief), Rules.OwnFiefEnabled);
            Assert.Equal(defaults.Get(K.RecruitOwnFiefPricePercent), Rules.OwnFiefPercent, 9);
            Assert.Equal(defaults.GetBool(K.RecruitOwnFiefFreeByPolicy), Rules.FreeByPolicy);
            Assert.Equal(defaults.Get(K.RecruitRightsPremiumPercent), Rules.PremiumPercent, 9);
        }

        [Fact]
        public void Own_fief_costs_a_quarter_of_the_price()
        {
            var price = RecruitPricing.Compose(100, OwnFief(), Rules);
            Assert.Equal(25, price.Total);
            Assert.Equal(75, price.Discount);
            Assert.False(price.Free);
            Assert.Equal(0, price.Premium);
            Assert.Equal(0, price.Fee);
            Assert.Equal(0, price.ToLord); // nobody receives the discount
            Assert.True(price.Changed);

            // Halves round away from zero (10 * 25% = 2.5 -> 3).
            Assert.Equal(3, RecruitPricing.Compose(10, OwnFief(), Rules).Total);
        }

        [Fact]
        public void Own_fief_price_is_at_least_one_gold_unless_free()
        {
            var price = RecruitPricing.Compose(1, OwnFief(), Rules); // 25% of 1 rounds to 0
            Assert.Equal(1, price.Total);
            Assert.False(price.Free);
            Assert.False(price.Changed);

            var rules = Rules;
            rules.OwnFiefPercent = 1;
            Assert.Equal(1, RecruitPricing.Compose(40, OwnFief(), rules).Total);
        }

        [Fact]
        public void Own_fief_is_free_under_Serfdom_or_Noble_Retinues()
        {
            var price = RecruitPricing.Compose(120, OwnFief(tenantLevyPolicy: true), Rules);
            Assert.True(price.Free);
            Assert.Equal(0, price.Total);
            Assert.Equal(120, price.Discount);
            Assert.Equal(0, price.ToLord);

            var rules = Rules;
            rules.FreeByPolicy = false;
            Assert.Equal(30, RecruitPricing.Compose(120, OwnFief(tenantLevyPolicy: true), rules).Total);
        }

        [Fact]
        public void Own_fief_percent_settings()
        {
            var rules = Rules;
            rules.OwnFiefPercent = 0;
            var free = RecruitPricing.Compose(80, OwnFief(), rules);
            Assert.True(free.Free);
            Assert.Equal(0, free.Total);

            rules.OwnFiefPercent = 100;
            Assert.False(RecruitPricing.Compose(80, OwnFief(), rules).Changed);

            rules.OwnFiefPercent = 250; // out of range: the full price, never more
            Assert.Equal(80, RecruitPricing.Compose(80, OwnFief(), rules).Total);

            rules.OwnFiefPercent = -5; // out of range: free
            Assert.True(RecruitPricing.Compose(80, OwnFief(), rules).Free);
        }

        [Fact]
        public void Own_fief_toggle_off_leaves_the_price_alone()
        {
            var rules = Rules;
            rules.OwnFiefEnabled = false;
            var price = RecruitPricing.Compose(100, OwnFief(tenantLevyPolicy: true), rules);
            Assert.False(price.Changed);
            Assert.Equal(100, price.Total);

            // No premium in one's own fief either (the rights are always granted there).
            var facts = OwnFief();
            facts.RightsApply = true;
            facts.HasOwner = true;
            Assert.Equal(100, RecruitPricing.Compose(100, facts, rules).Total);
        }

        [Fact]
        public void Granted_rights_elsewhere_add_the_premium_for_the_lord()
        {
            var price = RecruitPricing.Compose(100, OtherLord(RightsDecision.Free()), Rules);
            Assert.Equal(50, price.Premium);
            Assert.Equal(0, price.Fee);
            Assert.Equal(150, price.Total);
            Assert.Equal(50, price.ToLord);
            Assert.Equal(0, price.Discount);

            Assert.Equal(17, RecruitPricing.Compose(33, OtherLord(RightsDecision.Free()), Rules).Premium); // 16.5 -> 17
        }

        [Fact]
        public void Bought_rights_pay_premium_and_fee()
        {
            var price = RecruitPricing.Compose(100, OtherLord(RightsDecision.Paid(1.0)), Rules);
            Assert.Equal(50, price.Premium);
            Assert.Equal(100, price.Fee);
            Assert.Equal(250, price.Total);
            Assert.Equal(150, price.ToLord);

            // The fee keeps its own rounding (RecruitingRights.Fee).
            var half = RecruitPricing.Compose(45, OtherLord(RightsDecision.Paid(0.5)), Rules);
            Assert.Equal(RecruitingRights.Fee(45, 0.5), half.Fee);
            Assert.Equal(23, half.Premium);
        }

        [Fact]
        public void Premium_setting()
        {
            var rules = Rules;
            rules.PremiumPercent = 0;
            Assert.False(RecruitPricing.Compose(100, OtherLord(RightsDecision.Free()), rules).Changed);
            var feeOnly = RecruitPricing.Compose(100, OtherLord(RightsDecision.Paid(1.0)), rules);
            Assert.Equal(0, feeOnly.Premium);
            Assert.Equal(100, feeOnly.ToLord);

            rules.PremiumPercent = 500;
            Assert.Equal(600, RecruitPricing.Compose(100, OtherLord(RightsDecision.Free()), rules).Total);

            rules.PremiumPercent = -20; // never a discount
            Assert.Equal(100, RecruitPricing.Compose(100, OtherLord(RightsDecision.Free()), rules).Total);
        }

        [Fact]
        public void No_premium_without_an_owner_without_rights_or_when_rights_do_not_apply()
        {
            Assert.False(RecruitPricing.Compose(100, OtherLord(RightsDecision.Free(), hasOwner: false), Rules).Changed);
            Assert.False(RecruitPricing.Compose(100, OtherLord(RightsDecision.Free(), rightsApply: false), Rules).Changed);
            Assert.False(RecruitPricing.Compose(100, OtherLord(RightsDecision.Paid(1.0), rightsApply: false), Rules).Changed);
            Assert.False(RecruitPricing.Compose(100, OtherLord(RightsDecision.Refused(RightsRefusal.Relation)), Rules).Changed);
        }

        [Fact]
        public void A_price_of_nothing_stays_nothing()
        {
            Assert.Equal(0, RecruitPricing.Compose(0, OtherLord(RightsDecision.Paid(1.0)), Rules).Total);
            Assert.False(RecruitPricing.Compose(0, OwnFief(true), Rules).Free);
            var negative = RecruitPricing.Compose(-7, OtherLord(RightsDecision.Free()), Rules);
            Assert.Equal(0, negative.BasePrice);
            Assert.False(negative.Changed);
        }

        [Fact]
        public void Huge_prices_saturate()
        {
            var price = RecruitPricing.Compose(int.MaxValue, OtherLord(RightsDecision.Paid(10)), Rules);
            Assert.Equal(int.MaxValue, price.Total);
            Assert.Equal(int.MaxValue, price.ToLord);
            Assert.Equal(0, RecruitPricing.Share(100, double.NaN));
            Assert.Equal(0, RecruitPricing.Share(-100, 0.5));
        }

        [Fact]
        public void Terms_in_words_for_the_partner_rights_tooltip()
        {
            Assert.Equal("refused", RecruitPricing.DescribeTerms(RightsDecision.Refused(RightsRefusal.AtWar), 50));
            Assert.Equal("granted; recruits cost 150% of the price (the 50% premium goes to the lord)",
                RecruitPricing.DescribeTerms(RightsDecision.Free(), 50));
            Assert.Equal("granted for a fee; recruits cost 250% of the price (the 100% fee and 50% premium go to the lord)",
                RecruitPricing.DescribeTerms(RightsDecision.Paid(1.0), 50));
            Assert.Equal("granted for a fee; recruits cost 200% of the price (the 100% fee goes to the lord)",
                RecruitPricing.DescribeTerms(RightsDecision.Paid(1.0), 0));
            Assert.Equal("granted (recruits at the normal price)", RecruitPricing.DescribeTerms(RightsDecision.Free(), 0));
            Assert.Equal("granted; recruits cost 112.5% of the price (the 12.5% premium goes to the lord)",
                RecruitPricing.DescribeTerms(RightsDecision.Free(), 12.5));
        }

        [Fact]
        public void Own_fief_terms_in_words()
        {
            Assert.Equal("25% of the price, free under Serfdom or Noble Retinues", RecruitPricing.DescribeOwnFief(Rules));
            var rules = Rules;
            rules.FreeByPolicy = false;
            Assert.Equal("25% of the price", RecruitPricing.DescribeOwnFief(rules));
            rules.OwnFiefPercent = 0;
            Assert.Equal("free", RecruitPricing.DescribeOwnFief(rules));
            rules.OwnFiefEnabled = false;
            Assert.Equal("normal price", RecruitPricing.DescribeOwnFief(rules));
        }
    }
}
