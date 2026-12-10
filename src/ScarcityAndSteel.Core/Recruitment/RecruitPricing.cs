using System;
using System.Globalization;

namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>The price settings (spec 1.6 own fief, 1.7 premium; the rights fee comes from the rights decision).</summary>
    public struct RecruitPriceRules
    {
        /// <summary>recruit.own_fief.enabled: recruits in the buyer's own fiefs are cheaper.</summary>
        public bool OwnFiefEnabled;

        /// <summary>recruit.own_fief.price_percent: what a recruit costs in the buyer's own fief, in percent of the price.</summary>
        public double OwnFiefPercent;

        /// <summary>recruit.own_fief.free_by_policy: free in the own fief under the Serfdom or Noble Retinues policy.</summary>
        public bool FreeByPolicy;

        /// <summary>recruit.rights.premium_percent: added in any other lord's fief where rights are granted, to that lord.</summary>
        public double PremiumPercent;

        /// <summary>The spec defaults (DECISIONS RE36, RE38).</summary>
        public static RecruitPriceRules Defaults => new RecruitPriceRules
        {
            OwnFiefEnabled = true,
            OwnFiefPercent = 25,
            FreeByPolicy = true,
            PremiumPercent = 50
        };
    }

    /// <summary>Facts about one recruit purchase, read from synchronised game state.</summary>
    public struct RecruitPriceFacts
    {
        /// <summary>The buyer's clan owns the settlement (a village: the owner of its town or castle).</summary>
        public bool OwnFief;

        /// <summary>The owner clan's kingdom has the Serfdom or Noble Retinues policy (lords raise their tenants).</summary>
        public bool TenantLevyPolicy;

        /// <summary>Recruiting rights apply to this buyer (rights on; for AI lords only if they respect them).</summary>
        public bool RightsApply;

        /// <summary>The settlement has an owner clan with a living leader other than the buyer.</summary>
        public bool HasOwner;

        /// <summary>The rights decision for the buyer at the settlement (read when <see cref="RightsApply"/>).</summary>
        public RightsDecision Rights;
    }

    /// <summary>A recruit's price split into the game's price and the mod's adjustments (whole gold).</summary>
    public struct RecruitPrice
    {
        /// <summary>The price before the mod's adjustments (the game's, and other models').</summary>
        public int BasePrice;

        /// <summary>Taken off in the buyer's own fief (nobody receives it).</summary>
        public int Discount;

        /// <summary>The own fief is free: the price is 0 (below the game's usual minimum of 1).</summary>
        public bool Free;

        /// <summary>Added in another lord's fief where rights are granted; paid to that lord.</summary>
        public int Premium;

        /// <summary>The rights fee in the paid relation band; paid to the lord.</summary>
        public int Fee;

        /// <summary>What the buyer pays (before the game's minimum of 1, which <see cref="Free"/> lifts).</summary>
        public int Total
        {
            get
            {
                var total = (long)BasePrice - Discount + Premium + Fee;
                return total < 0 ? 0 : total > int.MaxValue ? int.MaxValue : (int)total;
            }
        }

        /// <summary>What the settlement's lord receives: the premium and the fee.</summary>
        public int ToLord
        {
            get
            {
                var sum = (long)Premium + Fee;
                return sum > int.MaxValue ? int.MaxValue : (int)sum;
            }
        }

        public bool Changed => Discount != 0 || Premium != 0 || Fee != 0 || Free;

        public static RecruitPrice Unchanged(int basePrice) => new RecruitPrice { BasePrice = basePrice < 0 ? 0 : basePrice };

        public override string ToString()
            => BasePrice + (Free ? " free" : Discount > 0 ? " -" + Discount : string.Empty)
               + (Premium > 0 ? " +premium " + Premium : string.Empty) + (Fee > 0 ? " +fee " + Fee : string.Empty)
               + " = " + Total;
    }

    /// <summary>
    /// Recruit prices at notables (spec 1.6 and 1.7):
    /// <list type="bullet">
    /// <item>own fief (the buyer's clan owns it): the price × <c>own_fief.price_percent</c> (25%, at least 1 gold),
    ///   free at 0% or when the owner clan's kingdom has the Serfdom or Noble Retinues policy (<c>free_by_policy</c>);
    ///   no premium or fee there;</item>
    /// <item>any other lord's fief where rights are granted (by relation, the other player's answer or the partner
    ///   policy, or bought): + <c>rights.premium_percent</c> (50%) of the price, paid to the lord; in the paid band the
    ///   rights fee (100%) comes on top, also to the lord;</item>
    /// <item>a settlement without an owner, refused rights, or rights that don't apply: the price unchanged.</item>
    /// </list>
    /// Shares are rounded half away from zero. Players and AI lords alike.
    /// </summary>
    public static class RecruitPricing
    {
        public static RecruitPrice Compose(int basePrice, RecruitPriceFacts facts, RecruitPriceRules rules)
        {
            var price = RecruitPrice.Unchanged(basePrice);
            if (price.BasePrice <= 0) return price;

            if (facts.OwnFief)
            {
                if (!rules.OwnFiefEnabled) return price;
                var percent = Clamp(rules.OwnFiefPercent, 0, 100);
                if ((rules.FreeByPolicy && facts.TenantLevyPolicy) || percent <= 0)
                {
                    price.Discount = price.BasePrice;
                    price.Free = true;
                    return price;
                }

                // At least 1 gold unless free (the game's own minimum price).
                var own = Share(price.BasePrice, percent / 100.0);
                price.Discount = price.BasePrice - (own < 1 ? 1 : own);
                return price;
            }

            if (!facts.RightsApply || !facts.HasOwner || !facts.Rights.CanRecruit) return price;
            price.Premium = Share(price.BasePrice, Math.Max(0, rules.PremiumPercent) / 100.0);
            if (facts.Rights.Outcome == RightsOutcome.Paid) price.Fee = RecruitingRights.Fee(price.BasePrice, facts.Rights.FeeFraction);
            return price;
        }

        /// <summary><paramref name="price"/> × <paramref name="fraction"/>, rounded half away from zero, never negative.</summary>
        public static int Share(int price, double fraction)
        {
            if (price <= 0 || !(fraction > 0)) return 0;
            var share = Math.Round(price * fraction, MidpointRounding.AwayFromZero);
            return share >= int.MaxValue ? int.MaxValue : (int)share;
        }

        /// <summary>
        /// The terms at another lord's fief in words, after "now: " in the partner-rights menu tooltip: "refused",
        /// "granted; recruits cost 150% of the price (the 50% premium goes to the lord)" or "granted for a fee;
        /// recruits cost 250% of the price (the 100% fee and 50% premium go to the lord)".
        /// </summary>
        public static string DescribeTerms(RightsDecision decision, double premiumPercent)
        {
            if (!decision.CanRecruit) return "refused";
            var premium = Math.Max(0, premiumPercent);
            var fee = decision.Outcome == RightsOutcome.Paid ? Math.Max(0, decision.FeeFraction * 100) : 0;
            var total = 100 + premium + fee;
            var head = fee > 0 ? "granted for a fee" : "granted";
            if (premium <= 0 && fee <= 0) return head + " (recruits at the normal price)";
            var toLord = fee > 0 && premium > 0 ? "the " + Percent(fee) + " fee and " + Percent(premium) + " premium go"
                : fee > 0 ? "the " + Percent(fee) + " fee goes"
                : "the " + Percent(premium) + " premium goes";
            return head + "; recruits cost " + Percent(total) + " of the price (" + toLord + " to the lord)";
        }

        /// <summary>The own-fief terms in words, for status lines and tooltips.</summary>
        public static string DescribeOwnFief(RecruitPriceRules rules)
        {
            if (!rules.OwnFiefEnabled) return "normal price";
            var percent = Clamp(rules.OwnFiefPercent, 0, 100);
            if (percent <= 0) return "free";
            return Percent(percent) + " of the price" + (rules.FreeByPolicy ? ", free under Serfdom or Noble Retinues" : string.Empty);
        }

        private static string Percent(double value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "%";

        private static double Clamp(double value, double min, double max)
            => double.IsNaN(value) ? min : value < min ? min : value > max ? max : value;
    }
}
