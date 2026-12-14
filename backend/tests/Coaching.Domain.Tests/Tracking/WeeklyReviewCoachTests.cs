using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class WeeklyReviewCoachTests
{
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly WeekExercise Shoulder = new(Guid.NewGuid(), "Machine shoulder press");
    private static readonly WeekExercise Incline = new(Guid.NewGuid(), "Incline dumbbell press");
    private static readonly IReadOnlyList<WeekExercise> Exercises = [Shoulder, Incline];
    private const string Drive = "https://drive.google.com/file/d/7Qp/view";

    private static WeeklyReview Submitted()
    {
        var content = ReviewContent.Create(4, null, "https://drive.google.com/drive/folders/1aX", [(Incline.ExerciseId, Drive)], Exercises);
        return WeeklyReview.Submit(Guid.NewGuid(), Guid.NewGuid(), 2, ReviewDeadline.Default.DeadlineFor(D(11, 23)), content, "{}", Vn(D(11, 23), 7, 30));
    }

    private static ReviewFeedback OnlyWeek(string? text) => new(text, [], null);

    private static string Rejected(Action act) => Assert.Throws<DomainException>(act).Code;

    // @BR-f09-review-tuan-039
    [Fact]
    public void BR039_Opening_latest_submitted_marks_viewed()
    {
        var review = Submitted();
        review.MarkViewed(1);
        Assert.Equal(WeeklyReviewStatus.Viewed, review.Status);
    }

    // @BR-f09-review-tuan-039: mở bản cũ khi đã có bản mới không đổi
    [Fact]
    public void BR039_Opening_old_version_keeps_status()
    {
        var review = Submitted();
        review.Resubmit(1, ReviewContent.Create(5, null, null, [], Exercises), "{}", Vn(D(11, 23), 20));
        review.MarkViewed(1);
        Assert.Equal(WeeklyReviewStatus.Submitted, review.Status);
    }

    // @BR-f09-review-tuan-039: Cần bổ sung / Đã phản hồi giữ nguyên
    [Fact]
    public void BR039_Opening_handled_review_keeps_status()
    {
        var asked = Submitted();
        asked.RequestMoreInfo(1, ["Cấp quyền xem video form"], Coach, Vn(D(11, 23), 21));
        asked.MarkViewed(1);
        var done = Submitted();
        done.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 21));
        done.MarkViewed(1);

        Assert.Equal((WeeklyReviewStatus.NeedsMoreInfo, WeeklyReviewStatus.Responded), (asked.Status, done.Status));
    }

    // @BR-f09-review-tuan-040 @BR-f09-review-tuan-043
    [Fact]
    public void BR040_Week_and_exercise_comment_responds()
    {
        var review = Submitted();
        review.Respond(1, new ReviewFeedback("Tuần tốt.", [(Shoulder.ExerciseId, "Hạ ghế 1 nấc.")], "Theo dõi vai trái thêm 2 tuần"),
            Exercises, Coach, Vn(D(11, 23), 21));

        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
        var response = review.LatestResponse!;
        Assert.Equal(("Tuần tốt.", "Machine shoulder press", "Theo dõi vai trái thêm 2 tuần"),
            (response.WeekComment, Assert.Single(response.ExerciseComments).ExerciseName, response.InternalNote));
        Assert.Equal(Vn(D(11, 23), 21), review.RespondedAt);
    }

    // @BR-f09-review-tuan-040: chỉ một nhận xét bài là đủ
    [Fact]
    public void BR040_Single_exercise_comment_is_enough()
    {
        var review = Submitted();
        review.Respond(1, new ReviewFeedback(null, [(Shoulder.ExerciseId, "Hạ ghế 1 nấc.")], null), Exercises, Coach, Vn(D(11, 23), 21));
        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
    }

    // @BR-f09-review-tuan-040
    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData(null, "Theo dõi vai trái thêm 2 tuần")]
    public void BR040_Feedback_without_comment_is_rejected(string? week, string? internalNote)
    {
        var review = Submitted();
        Assert.Equal(ReviewCodes.FeedbackEmpty, Rejected(() => review.Respond(1, new ReviewFeedback(week, [], internalNote), Exercises, Coach, Vn(D(11, 23), 21))));
        Assert.Equal(WeeklyReviewStatus.Submitted, review.Status);
    }

    // @BR-f09-review-tuan-041
    [Fact]
    public void BR041_Comments_and_internal_note_up_to_2000()
    {
        var review = Submitted();
        Assert.Equal(ReviewCodes.CommentTooLong, Rejected(() => review.Respond(1, OnlyWeek(new string('a', 2001)), Exercises, Coach, Vn(D(11, 23), 21))));
        Assert.Equal(ReviewCodes.CommentTooLong,
            Rejected(() => review.Respond(1, new ReviewFeedback("Ok", [], new string('a', 2001)), Exercises, Coach, Vn(D(11, 23), 21))));
        review.Respond(1, OnlyWeek(new string('a', 2000)), Exercises, Coach, Vn(D(11, 23), 21));
    }

    // @BR-f09-review-tuan-041
    [Fact]
    public void BR041_Exercise_comment_up_to_2000() =>
        Assert.Equal(ReviewCodes.CommentTooLong, Rejected(() => Submitted().Respond(1,
            new ReviewFeedback(null, [(Shoulder.ExerciseId, new string('a', 2001))], null), Exercises, Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-043
    [Fact]
    public void BR043_Viewed_then_respond()
    {
        var review = Submitted();
        review.MarkViewed(1);
        review.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 21));
        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
    }

    // @BR-f09-review-tuan-039
    [Fact]
    public void BR039_Opening_new_version_after_resubmit_marks_viewed()
    {
        var review = Submitted();
        review.Resubmit(1, ReviewContent.Create(5, null, null, [], Exercises), "{}", Vn(D(11, 23), 20));
        review.MarkViewed(2);
        Assert.Equal(WeeklyReviewStatus.Viewed, review.Status);
    }

    // @BR-f09-review-tuan-042
    [Fact]
    public void BR042_Exercise_comment_only_for_week_exercises() =>
        Assert.Equal(ReviewCodes.ExerciseNotInWeek,
            Rejected(() => Submitted().Respond(1, new ReviewFeedback(null, [(Guid.NewGuid(), "Xuống sâu hơn.")], null), Exercises, Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-060
    [Fact]
    public void BR060_One_comment_per_exercise() =>
        Assert.Equal(ReviewCodes.DuplicateExercise, Rejected(() => Submitted().Respond(1,
            new ReviewFeedback(null, [(Shoulder.ExerciseId, "A"), (Shoulder.ExerciseId, "B")], null), Exercises, Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-043: phản hồi chốt review Cần bổ sung; Đã phản hồi không phản hồi thêm
    [Fact]
    public void BR043_Respond_from_needs_more_info_but_not_twice()
    {
        var review = Submitted();
        review.RequestMoreInfo(1, ["Cấp quyền xem video form"], Coach, Vn(D(11, 23), 21));
        review.Respond(1, OnlyWeek("Chốt tuần 2."), Exercises, Coach, Vn(D(11, 24), 8));

        Assert.Equal(WeeklyReviewStatus.Responded, review.Status);
        Assert.Equal(ReviewCodes.AlreadyResponded, Rejected(() => review.Respond(1, OnlyWeek("Bổ sung thêm."), Exercises, Coach, Vn(D(11, 24), 9))));
    }

    // NFR-f09-review-tuan-004: phản hồi bản cũ
    [Fact]
    public void NFR004_Respond_on_stale_version_is_rejected()
    {
        var review = Submitted();
        review.Resubmit(1, ReviewContent.Create(5, null, null, [], Exercises), "{}", Vn(D(11, 23), 8));
        Assert.Equal(ReviewCodes.Stale, Rejected(() => review.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 9))));
    }

    // @BR-f09-review-tuan-044 @BR-f09-review-tuan-047
    [Fact]
    public void BR047_More_info_moves_to_needs_more_info()
    {
        var review = Submitted();
        review.MarkViewed(1);
        review.RequestMoreInfo(1, [" Quay lại video góc nghiêng "], Coach, Vn(D(11, 23), 21));

        Assert.Equal(WeeklyReviewStatus.NeedsMoreInfo, review.Status);
        Assert.Equal(["Quay lại video góc nghiêng"], review.LatestResponse!.Items);
    }

    // @BR-f09-review-tuan-044
    [Fact]
    public void BR044_More_info_without_item_is_rejected() =>
        Assert.Equal(ReviewCodes.ItemsEmpty, Rejected(() => Submitted().RequestMoreInfo(1, [], Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-045
    [Fact]
    public void BR045_Up_to_10_items()
    {
        Submitted().RequestMoreInfo(1, Enumerable.Range(1, 10).Select(i => $"Mục {i}").ToList(), Coach, Vn(D(11, 23), 21));
        Assert.Equal(ReviewCodes.ItemsTooMany,
            Rejected(() => Submitted().RequestMoreInfo(1, Enumerable.Range(1, 11).Select(i => $"Mục {i}").ToList(), Coach, Vn(D(11, 23), 21))));
    }

    // @BR-f09-review-tuan-046
    [Theory]
    [InlineData("   ")]
    [InlineData(null)]
    public void BR046_Blank_item_is_rejected(string? item) =>
        Assert.Equal(ReviewCodes.ItemInvalid, Rejected(() => Submitted().RequestMoreInfo(1, [item!], Coach, Vn(D(11, 23), 21))));

    // @BR-f09-review-tuan-046
    [Fact]
    public void BR046_Item_up_to_200_chars()
    {
        Submitted().RequestMoreInfo(1, [new string('a', 200)], Coach, Vn(D(11, 23), 21));
        Assert.Equal(ReviewCodes.ItemInvalid, Rejected(() => Submitted().RequestMoreInfo(1, [new string('a', 201)], Coach, Vn(D(11, 23), 21))));
    }

    // @BR-f09-review-tuan-047
    [Fact]
    public void BR047_More_info_only_from_submitted_or_viewed()
    {
        var done = Submitted();
        done.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 21));
        var asked = Submitted();
        asked.RequestMoreInfo(1, ["A"], Coach, Vn(D(11, 23), 21));

        Assert.Equal(ReviewCodes.NotPending, Rejected(() => done.RequestMoreInfo(1, ["B"], Coach, Vn(D(11, 24), 8))));
        Assert.Equal(ReviewCodes.NotPending, Rejected(() => asked.RequestMoreInfo(1, ["B"], Coach, Vn(D(11, 24), 8))));
    }

    // @BR-f09-review-tuan-052: đánh dấu link bản mới nhất ở mọi trạng thái
    [Fact]
    public void BR052_Mark_links_of_latest_version_in_any_status()
    {
        var review = Submitted();
        review.MarkLink(1, null, LinkMark.Ok);
        review.MarkLink(1, Incline.ExerciseId, LinkMark.NoAccess);
        review.Respond(1, OnlyWeek("Tuần tốt."), Exercises, Coach, Vn(D(11, 23), 21));
        review.MarkLink(1, Incline.ExerciseId, LinkMark.Ok);

        Assert.Equal((LinkMark.Ok, LinkMark.Ok), (review.Latest.PhotoMark, Assert.Single(review.Latest.Videos).Mark));
    }

    // @BR-f09-review-tuan-052
    [Theory]
    [InlineData(LinkMark.Unchecked)]
    [InlineData((LinkMark)99)]
    public void BR052_Mark_must_be_ok_or_no_access(LinkMark mark)
    {
        var review = Submitted();
        Assert.Equal(ReviewCodes.MarkInvalid, Rejected(() => review.MarkLink(1, null, mark)));
        Assert.Equal(LinkMark.Unchecked, review.Latest.PhotoMark);
    }

    // @BR-f09-review-tuan-052
    [Fact]
    public void BR052_Old_version_links_cannot_be_marked()
    {
        var review = Submitted();
        review.Resubmit(1, ReviewContent.Create(5, null, "https://drive.google.com/drive/folders/1aX", [], Exercises), "{}", Vn(D(11, 23), 20));
        Assert.Equal(ReviewCodes.Stale, Rejected(() => review.MarkLink(1, null, LinkMark.Ok)));
        Assert.Equal(LinkMark.Unchecked, review.Version(1).PhotoMark);
    }

    // @BR-f09-review-tuan-053
    [Fact]
    public void BR053_New_version_links_start_unchecked_old_marks_kept()
    {
        var review = Submitted();
        review.MarkLink(1, Incline.ExerciseId, LinkMark.NoAccess);
        review.Resubmit(1, ReviewContent.Create(5, null, "https://drive.google.com/drive/folders/1aX", [(Incline.ExerciseId, Drive)], Exercises),
            "{}", Vn(D(11, 23), 20));

        Assert.Equal(LinkMark.Unchecked, Assert.Single(review.Latest.Videos).Mark);
        Assert.Equal(LinkMark.Unchecked, review.Latest.PhotoMark);
        Assert.Equal(LinkMark.NoAccess, Assert.Single(review.Version(1).Videos).Mark);
    }
}
