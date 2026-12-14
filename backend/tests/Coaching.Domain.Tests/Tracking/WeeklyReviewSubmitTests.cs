using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class WeeklyReviewSubmitTests
{
    private static readonly DateTimeOffset Deadline = ReviewDeadline.Default.DeadlineFor(D(11, 23));
    private static ReviewContent Content(int stress, string? note = null) => ReviewContent.Create(stress, note, null, [], []);

    private static WeeklyReview Submitted(DateTimeOffset at, int stress = 4, string? note = null) =>
        WeeklyReview.Submit(Guid.NewGuid(), Guid.NewGuid(), 2, Deadline, Content(stress, note), "{\"v\":1}", at);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-021 @ADR-f09-review-tuan-001
    [Fact]
    public void BR021_First_submission_creates_version_1()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));

        Assert.Equal((WeeklyReviewStatus.Submitted, 1, 1), (review.Status, review.LatestNumber, review.Submissions.Count));
        Assert.Equal(Vn(D(11, 23), 7, 30), review.SubmittedAt);
        Assert.Equal("{\"v\":1}", review.Latest.Snapshot);
    }

    // @BR-f09-review-tuan-008
    [Theory]
    [InlineData(23, 23, 59, 59, false)]
    [InlineData(24, 0, 0, 0, true)]
    [InlineData(24, 8, 0, 0, true)]
    public void BR008_Late_when_first_version_after_deadline(int day, int hour, int minute, int second, bool late) =>
        Assert.Equal(late, Submitted(Vn(D(11, day), hour, minute, second)).IsLate);

    // @BR-f09-review-tuan-007: hạn chốt lúc nộp bản 1
    [Fact]
    public void BR007_Deadline_is_fixed_at_first_submission()
    {
        var review = Submitted(Vn(D(11, 24), 8));
        review.Resubmit(1, Content(5), "{}", Vn(D(11, 25), 8));

        Assert.Equal(Deadline, review.DeadlineAt);
    }

    // @BR-f09-review-tuan-009
    [Fact]
    public void BR009_Late_label_only_from_first_version()
    {
        var onTime = Submitted(Vn(D(11, 23), 7, 30));
        onTime.Resubmit(1, Content(5), "{}", Vn(D(11, 26), 9));
        var late = Submitted(Vn(D(11, 24), 8));
        late.Resubmit(1, Content(5), "{}", Vn(D(11, 24), 9));

        Assert.False(onTime.IsLate);
        Assert.True(late.IsLate);
    }

    // @BR-f09-review-tuan-021 @BR-f09-review-tuan-022: bản 2 thêm vào, bản 1 giữ nguyên nội dung + thời điểm
    [Fact]
    public void BR022_Resubmit_adds_version_and_keeps_previous()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30), 4, "Bản đầu");
        review.Resubmit(1, Content(5, "Bản sau"), "{\"v\":2}", Vn(D(11, 23), 20));

        Assert.Equal(2, review.LatestNumber);
        var v1 = review.Version(1);
        Assert.Equal((4, "Bản đầu", Vn(D(11, 23), 7, 30)), (v1.Stress, v1.Note, v1.SubmittedAt));
        Assert.Equal((5, "Bản sau"), (review.Latest.Stress, review.Latest.Note));
        Assert.Equal(Vn(D(11, 23), 20), review.SubmittedAt);
    }

    // @BR-f09-review-tuan-023
    [Theory]
    [InlineData(WeeklyReviewStatus.Submitted)]
    [InlineData(WeeklyReviewStatus.Viewed)]
    [InlineData(WeeklyReviewStatus.NeedsMoreInfo)]
    public void BR023_Resubmit_returns_to_submitted(WeeklyReviewStatus status)
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        Move(review, status);

        review.Resubmit(1, Content(5), "{}", Vn(D(11, 23), 20));

        Assert.Equal(WeeklyReviewStatus.Submitted, review.Status);
    }

    // @BR-f09-review-tuan-023
    [Fact]
    public void BR023_Responded_cannot_be_resubmitted()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        Move(review, WeeklyReviewStatus.Responded);

        Assert.Equal(ReviewCodes.AlreadyResponded, Rejected(() => review.Resubmit(1, Content(5), "{}", Vn(D(11, 23), 20))));
        Assert.Equal(1, review.LatestNumber);
    }

    // NFR-f09-review-tuan-004 @ADR-f09-review-tuan-005: nộp lại dựa trên bản đã cũ
    [Fact]
    public void NFR004_Resubmit_on_stale_version_is_rejected()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        review.Resubmit(1, Content(5), "{}", Vn(D(11, 23), 8));

        Assert.Equal(ReviewCodes.Stale, Rejected(() => review.Resubmit(1, Content(6), "{}", Vn(D(11, 23), 9))));
    }

    // @BR-f09-review-tuan-010: nộp phải có stress
    [Fact]
    public void BR010_Submit_requires_stress() =>
        Assert.Equal(ReviewCodes.StressRequired, Rejected(() => WeeklyReview.Submit(Guid.NewGuid(), Guid.NewGuid(), 2, Deadline,
            ReviewContent.Create(null, "Ok", null, [], []), "{}", Vn(D(11, 23), 8))));

    // @BR-f09-review-tuan-017
    [Theory]
    [InlineData(WeeklyReviewStatus.Submitted)]
    [InlineData(WeeklyReviewStatus.Viewed)]
    [InlineData(WeeklyReviewStatus.NeedsMoreInfo)]
    public void BR017_Draft_allowed_until_responded(WeeklyReviewStatus status)
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        Move(review, status);

        review.EnsureDraftAllowed();

        Assert.Equal(status, review.Status);
    }

    // @BR-f09-review-tuan-017
    [Fact]
    public void BR017_Draft_not_allowed_after_responded()
    {
        var review = Submitted(Vn(D(11, 23), 7, 30));
        Move(review, WeeklyReviewStatus.Responded);

        Assert.Equal(ReviewCodes.AlreadyResponded, Rejected(review.EnsureDraftAllowed));
    }

    private static void Move(WeeklyReview review, WeeklyReviewStatus status)
    {
        var at = Vn(D(11, 23), 21);
        switch (status)
        {
            case WeeklyReviewStatus.Viewed: review.MarkViewed(1); break;
            case WeeklyReviewStatus.NeedsMoreInfo: review.RequestMoreInfo(1, ["A"], Guid.NewGuid(), at); break;
            case WeeklyReviewStatus.Responded: review.Respond(1, new ReviewFeedback("Ok", [], null), [], Guid.NewGuid(), at); break;
        }
    }
}
