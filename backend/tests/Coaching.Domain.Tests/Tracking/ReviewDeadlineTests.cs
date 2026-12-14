using Coaching.Domain.Common;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class ReviewDeadlineTests
{
    // @BR-f09-review-tuan-005
    [Fact]
    public void BR005_Default_deadline_is_23_59_59_of_last_day() =>
        Assert.Equal(Vn(D(11, 23), 23, 59, 59), ReviewDeadline.Default.DeadlineFor(D(11, 23)));

    // @BR-f09-review-tuan-006
    [Theory]
    [InlineData(1, 23, 59, 24, 23)]
    [InlineData(0, 20, 0, 23, 20)]
    public void BR006_Custom_deadline_adds_days_and_uses_time(int days, int hour, int minute, int expectedDay, int expectedHour)
    {
        var deadline = ReviewDeadline.Create(days, new TimeOnly(hour, minute));

        Assert.Equal(Vn(D(11, expectedDay), expectedHour, minute, 59), deadline.DeadlineFor(D(11, 23)));
    }

    // @BR-f09-review-tuan-055
    [Theory]
    [InlineData(7)]
    [InlineData(-1)]
    public void BR055_Offset_outside_0_to_6_is_rejected(int days) =>
        Assert.Equal(ReviewCodes.DeadlineInvalid, Assert.Throws<DomainException>(() => ReviewDeadline.Create(days, new TimeOnly(23, 59))).Code);

    // @ADR-f09-review-tuan-003: so tới giây — 23:59:59.999 vẫn đúng hạn, 00:00:00 hôm sau trễ
    [Fact]
    public void ADR003_Late_compares_to_the_second()
    {
        var deadline = ReviewDeadline.Default.DeadlineFor(D(11, 23));

        Assert.False(ReviewDeadline.IsLate(Vn(D(11, 23), 23, 59, 59, 999), deadline));
        Assert.True(ReviewDeadline.IsLate(Vn(D(11, 24), 0), deadline));
    }

    // @BR-f09-review-tuan-056: bỏ hạn riêng → hạn mặc định
    [Fact]
    public void BR056_Removing_custom_deadline_falls_back_to_default()
    {
        var student = Student.Create(Guid.NewGuid(), Guid.NewGuid(), "Hoàng Minh Đức", Email.Create("duc@example.com"), Vn(D(11, 1), 8));
        student.SetReviewDeadline(ReviewDeadline.Create(1, new TimeOnly(23, 59)), Vn(D(11, 20), 8));
        student.SetReviewDeadline(null, Vn(D(11, 25), 8));

        Assert.Null(student.ReviewDeadline);
        Assert.Equal(Vn(D(11, 30), 23, 59, 59), student.EffectiveReviewDeadline.DeadlineFor(D(11, 30)));
    }
}
