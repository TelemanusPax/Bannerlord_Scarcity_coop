using ScarcityAndSteel.Core.Recruitment;
using Xunit;

namespace ScarcityAndSteel.Tests.Recruitment
{
    public class CampaignOpeningTests
    {
        [Theory]
        [InlineData(0, true)]
        [InlineData(0.4, true)]
        [InlineData(1.99, true)]
        [InlineData(2, false)]
        [InlineData(300, false)]
        [InlineData(-5, false)]   // a clock that stands before the start date says nothing
        public void Middle_earths_realms_raise_their_first_armies_in_the_first_two_days(double day, bool opening)
            => Assert.Equal(opening, CampaignOpening.Covers(true, day));

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void Calradia_has_no_opening_days(double day) => Assert.False(CampaignOpening.Covers(false, day));
    }
}
