using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Spec 1.6: recruits in the buyer's own fiefs (the buyer's clan owns the town or castle; a village belongs to the
    /// owner of its town or castle) cost <c>recruit.own_fief.price_percent</c> (25%) of the price, and nothing while the
    /// owner clan's kingdom has the Serfdom or Noble Retinues policy (<c>free_by_policy</c>; the mod adds no laws of its
    /// own, so these game laws stand in for the spec's "government policies / laws"). Players and AI lords alike, the
    /// same on every machine. The price itself is set by the recruit price decorator of the rights feature
    /// (<see cref="SnsRightsRecruitCostModel"/>, Core: <see cref="RecruitPricing"/>), which runs whether or not the
    /// rights are on; this feature only owns the toggle and the status line.
    /// </summary>
    public sealed class OwnFiefPriceFeature : Feature
    {
        internal const string FeatureId = "recruit.own_fief";

        public override string Id => FeatureId;
        public override string ToggleKey => K.RecruitOwnFief;

        public override string Describe() => "recruits in own fiefs: " + RecruitPricing.DescribeOwnFief(RecruitPrices.CurrentRules());
    }
}
