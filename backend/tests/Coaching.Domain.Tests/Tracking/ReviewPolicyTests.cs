using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewPolicyTests
{
    private static readonly ReviewWeek Week2 = new(2, D(11, 17), D(11, 23), 0);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-004
    [Fact]
    public void BR004_Write_allowed_from_last_day()
    {
        ReviewPolicy.CheckWrite(CoachingStatus.Active, Week2, D(11, 23));
        Assert.Equal(ReviewCodes.WeekNotEnded, Rejected(() => ReviewPolicy.CheckWrite(CoachingStatus.Active, Week2, D(11, 22))));
    }

    // @BR-f09-review-tuan-020
    [Fact]
    public void BR020_Ended_coaching_cannot_write_paused_can()
    {
        Assert.Equal(ReviewCodes.CoachingEnded, Rejected(() => ReviewPolicy.CheckWrite(CoachingStatus.Ended, Week2, D(11, 23))));
        ReviewPolicy.CheckWrite(CoachingStatus.Paused, Week2, D(11, 23));
    }
}
