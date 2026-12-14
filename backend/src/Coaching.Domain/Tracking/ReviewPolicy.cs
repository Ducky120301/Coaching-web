using Coaching.Domain.Common;
using Coaching.Domain.Students;

namespace Coaching.Domain.Tracking;

/// <summary>Mã lỗi review — tech-design F09 §3.</summary>
public static class ReviewCodes
{
    public const string NotFound = "review.not_found";
    public const string NotSubmitted = "review.not_submitted";
    public const string WeekNotEnded = "review.week_not_ended";
    public const string CoachingEnded = "review.coaching_ended";
    public const string AlreadyResponded = "review.already_responded";
    public const string NotPending = "review.not_pending";
    public const string Stale = "review.stale";
    public const string MarkInvalid = "review.mark_invalid";
    public const string StressRequired = "review.stress_required";
    public const string StressInvalid = "review.stress_invalid";
    public const string NoteTooLong = "review.note_too_long";
    public const string LinkInvalid = "review.link_invalid";
    public const string LinkTooLong = "review.link_too_long";
    public const string ExerciseNotInWeek = "review.exercise_not_in_week";
    public const string DuplicateExercise = "review.duplicate_exercise";
    public const string FeedbackEmpty = "review.feedback_empty";
    public const string CommentTooLong = "review.comment_too_long";
    public const string ItemsEmpty = "review.items_empty";
    public const string ItemsTooMany = "review.items_too_many";
    public const string ItemInvalid = "review.item_invalid";
    public const string DeadlineInvalid = "review.deadline_invalid";
}

/// <summary>@ADR-f09-review-tuan-003: học viên ghi (lưu nháp, nộp, nộp lại) review của một tuần được không.</summary>
public static class ReviewPolicy
{
    public static void CheckWrite(CoachingStatus coaching, ReviewWeek week, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(week);
        // @BR-f09-review-tuan-020
        if (coaching == CoachingStatus.Ended)
            throw new DomainException(ReviewCodes.CoachingEnded, "Bạn đã kết thúc coaching, không nộp thêm được.");
        // @BR-f09-review-tuan-004 (nộp) — cùng mốc cho lưu nháp (@BR-f09-review-tuan-016)
        if (today < week.LastDay)
            throw new DomainException(ReviewCodes.WeekNotEnded, "Tuần này chưa tới ngày cuối.");
    }
}
