using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Queries;

/// <summary>@BR-f09-review-tuan-038 @BR-f09-review-tuan-026 @BR-f09-review-tuan-027: một review của học viên — bản chụp bản mới nhất, chưa nộp → xem trước sống.</summary>
public sealed class GetMyReviewHandler(StudentPlanReader reader, ReviewWeekLoader loader, IWeeklyReviewRepository reviews,
    IReviewDraftRepository drafts, IReviewSnapshotSerializer snapshots)
{
    public async Task<Result<MyReviewDto>> HandleAsync(Guid phaseId, int week, CancellationToken ct = default)
    {
        var context = await reader.LoadAsync(ct); // NFR-f09-review-tuan-001: học viên theo token
        if (!context.IsSuccess)
            return context.Error!;
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct); // phase khác học viên / Nháp / Đã lên lịch → phase.not_found (404)
        if (!view.IsSuccess)
            return view.Error!;
        var (student, today, phase) = (context.Value.Student, context.Value.Today, view.Value.Phase);
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;
        // Chỉ đọc: KHÔNG MarkViewed — "Đã xem" chỉ do coach mở (Task 11)
        var review = await reviews.GetAsync(student.Id, phase.Id, week, ct);
        var draft = await drafts.GetForUpdateAsync(student.Id, phase.Id, week, ct); // không mở transaction → không giữ khoá
        return Build(student, phase, data, review, draft, today, loader, snapshots);
    }

    internal static MyReviewDto Build(Student student, Phase phase, ReviewWeekData data, WeeklyReview? review,
        ReviewDraft? draft, DateOnly today, ReviewWeekLoader loader, IReviewSnapshotSerializer snapshots)
    {
        string? blocked = null;
        try
        {
            ReviewPolicy.CheckWrite(student.CoachingStatus, data.Week, today);
            review?.EnsureDraftAllowed();
        }
        catch (DomainException e)
        {
            blocked = e.Code;
        }
        // @BR-f09-review-tuan-038: chưa nộp → tính sống; đã nộp → bản chụp của bản mới nhất
        var report = review is null ? WeekReportDto.From(loader.Report(data, draft?.Stress))
            : snapshots.Deserialize(review.Latest.Snapshot) is { } snap ? WeekReportDto.From(snap) : null;
        var source = draft is not null
            ? (draft.Stress, draft.Note, draft.PhotoUrl, draft.Videos)
            : review is not null ? (review.Latest.Stress, review.Latest.Note, review.Latest.PhotoUrl, review.Latest.Videos)
            : ((int?)null, (string?)null, (string?)null, (IReadOnlyList<ReviewVideo>)[]);
        var form = new MyReviewFormDto(source.Item1, source.Item2, source.Item3,
            source.Item4.Select(v => new MyReviewVideoDto(v.ExerciseId, v.ExerciseName, v.Link.Url)).ToList());
        var latestResponse = review?.LatestResponse;
        // @BR-f09-review-tuan-027: mục cần bổ sung của bản mới nhất
        var moreInfo = review?.Status == WeeklyReviewStatus.NeedsMoreInfo && latestResponse is { Kind: ReviewResponseKind.MoreInfo }
            ? new MyMoreInfoDto(latestResponse.Items, latestResponse.At) : null;
        // @BR-f09-review-tuan-026: phản hồi đã gửi — không ghi chú nội bộ
        var feedback = review?.Status == WeeklyReviewStatus.Responded && latestResponse is { Kind: ReviewResponseKind.Responded }
            ? new MyReviewFeedbackDto(latestResponse.WeekComment,
                latestResponse.ExerciseComments.Select(c => new MyExerciseCommentDto(c.ExerciseName, c.Comment)).ToList(), latestResponse.At)
            : null;
        return new MyReviewDto(phase.Id, phase.Name, data.Week.Number, phase.Weeks, data.Week.Start, data.Week.LastDay,
            review?.DeadlineAt ?? student.EffectiveReviewDeadline.DeadlineFor(data.Week.LastDay),
            MyReviewStatus.Of(review, draft is not null), review?.IsLate ?? false, review?.LatestNumber ?? 0, blocked is null, blocked, report, form,
            draft is not null, data.Exercises.Select(e => new MyWeekExerciseDto(e.ExerciseId, e.Name)).ToList(), moreInfo, feedback);
    }
}
