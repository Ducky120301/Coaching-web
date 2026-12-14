using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Queries;

/// <summary>@BR-f09-review-tuan-024 @BR-f09-review-tuan-025 @BR-f09-review-tuan-026: danh sách review + phản hồi của coach cho học viên theo token.</summary>
public sealed class ListMyReviewsHandler(StudentPlanReader reader, IWeeklyReviewRepository reviews, IReviewDraftRepository drafts)
{
    public async Task<Result<MyReviewListDto>> HandleAsync(CancellationToken ct = default)
    {
        var context = await reader.LoadAsync(ct); // NFR-f09-review-tuan-001
        if (!context.IsSuccess)
            return context.Error!;
        var (student, today) = (context.Value.Student, context.Value.Today);
        var own = await reviews.ListByStudentAsync(student.Id, ct);
        var draftKeys = (await drafts.ListByStudentAsync(student.Id, ct)).Select(d => (d.PhaseId, d.WeekNumber)).ToHashSet();
        var weeks = new List<MyReviewWeekDto>();
        foreach (var phase in context.Value.Phases.OrderByDescending(p => p.StartDate))
        {
            // @BR-f09-review-tuan-024: tuần đã tới ngày cuối, mới nhất trước
            foreach (var week in ReviewWeeks.Ended(phase, today))
            {
                var review = own.FirstOrDefault(r => r.PhaseId == phase.Id && r.WeekNumber == week.Number);
                var deadline = review?.DeadlineAt ?? student.EffectiveReviewDeadline.DeadlineFor(week.LastDay);
                weeks.Add(new MyReviewWeekDto(phase.Id, phase.Name, week.Number, week.Start, week.LastDay, deadline,
                    MyReviewStatus.Of(review, draftKeys.Contains((phase.Id, week.Number))), review?.IsLate ?? false,
                    review?.SubmittedAt, RespondedAt(review)));
            }
        }
        var phaseName = context.Value.Phases.ToDictionary(p => p.Id, p => p.Name);
        // @BR-f09-review-tuan-026: chỉ phản hồi đã gửi (không yêu cầu bổ sung), mới nhất trước, không ghi chú nội bộ
        var feedback = own.Where(r => r.Status == WeeklyReviewStatus.Responded && phaseName.ContainsKey(r.PhaseId))
            .Select(r => (Review: r, Response: r.Responses.Where(x => x.Kind == ReviewResponseKind.Responded).MaxBy(x => x.At)))
            .Where(x => x.Response is not null)
            .OrderByDescending(x => x.Response!.At)
            .Select(x => new MyFeedbackDto(x.Review.PhaseId, phaseName[x.Review.PhaseId], x.Review.WeekNumber, x.Response!.At, x.Response.WeekComment,
                x.Response.ExerciseComments.Select(c => new MyExerciseCommentDto(c.ExerciseName, c.Comment)).ToList()))
            .ToList();
        return new MyReviewListDto(weeks, feedback);
    }

    /// <summary>
    /// @BR-f09-review-tuan-026: ngày coach phản hồi chỉ khi review Đã phản hồi (= phản hồi gần nhất của bản mới nhất). WeeklyReview.RespondedAt là hành
    /// động coach gần nhất (cả yêu cầu bổ sung) và nộp lại không xoá → không dùng thẳng cho Cần bổ sung / bản nộp lại.
    /// </summary>
    private static DateTimeOffset? RespondedAt(WeeklyReview? review) => review?.Status == WeeklyReviewStatus.Responded
        ? review.LatestResponse is { Kind: ReviewResponseKind.Responded } response ? response.At : review.RespondedAt // review cũ F08 không có phản hồi chi tiết
        : null;
}

/// <summary>@BR-f09-review-tuan-025: trạng thái học viên thấy — chưa có review: Nháp nếu có nháp, không thì Chưa nộp.</summary>
public static class MyReviewStatus
{
    public static string Of(WeeklyReview? review, bool hasDraft) => review is null
        ? (hasDraft ? "Draft" : "NotSubmitted")
        : review.Status.ToString();
}
