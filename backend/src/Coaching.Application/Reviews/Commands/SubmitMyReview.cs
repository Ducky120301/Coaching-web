using Coaching.Application.Abstractions;
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Reviews.Queries;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Reviews.Commands;

/// <summary>Url nullable để thiếu link báo review.link_invalid (không phải lỗi bind chung).</summary>
public sealed record MyReviewVideoInput(Guid ExerciseId, string? Url);

public sealed record SubmitMyReviewCommand(int? BasedOn, int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos);

/// <summary>
/// Thân POST …/submissions. Stress nhận dạng số thập phân để số lẻ / quá lớn báo 400 <c>review.stress_invalid</c> thay vì lỗi bind chung
/// "request.invalid" (như ADR-f12-nhat-ky-checkin-006).
/// </summary>
public sealed record SubmitMyReviewRequest(int? BasedOn, decimal? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos)
{
    public Result<SubmitMyReviewCommand> ToCommand() => MyReviewInput.Stress(Stress) is { IsSuccess: true } stress
        ? new SubmitMyReviewCommand(BasedOn, stress.Value, Note, PhotoUrl, Videos)
        : MyReviewInput.StressInvalid;
}

/// <summary>Nội dung học viên gửi (nháp hoặc bản nộp) → <see cref="ReviewContent"/>.</summary>
internal static class MyReviewInput
{
    public static readonly Error StressInvalid = new(ReviewCodes.StressInvalid, "Mức stress từ 1 đến 10.");

    // @BR-f09-review-tuan-010: stress là số nguyên (khoảng 1–10 do ReviewContent kiểm)
    public static Result<int?> Stress(decimal? stress) => stress switch
    {
        null => (int?)null,
        { } s when s == decimal.Truncate(s) && s is >= int.MinValue and <= int.MaxValue => (int?)(int)s,
        _ => StressInvalid,
    };

    /// <summary>Video thiếu link → chuỗi rỗng → review.link_invalid (DriveLink); phần tử null → bài rỗng → review.exercise_not_in_week.</summary>
    public static ReviewContent Content(int? stress, string? note, string? photoUrl, IReadOnlyList<MyReviewVideoInput>? videos,
        IReadOnlyList<WeekExercise> weekExercises) =>
        ReviewContent.Create(stress, note, photoUrl,
            (videos ?? []).Select(v => (v?.ExerciseId ?? Guid.Empty, v?.Url ?? string.Empty)), weekExercises);
}

/// <summary>
/// @ADR-f09-review-tuan-005 NFR-f09-review-tuan-004: nộp / nộp lại trong MỘT transaction, khoá khoảng khoá review của tuần (UPDLOCK, HOLDLOCK);
/// basedOn ≠ bản mới nhất → 409 review.stale. @BR-f09-review-tuan-035: bản chụp tính lúc nộp. @BR-f09-review-tuan-018: xoá nháp.
/// </summary>
public sealed class SubmitMyReviewHandler(StudentPlanReader reader, ReviewWeekLoader loader, IWeeklyReviewRepository reviews,
    IReviewDraftRepository drafts, IReviewSnapshotSerializer snapshots, IUnitOfWork unitOfWork, IClock clock, ILogger<SubmitMyReviewHandler> logger)
{
    public async Task<Result<MyReviewDto>> HandleAsync(Guid phaseId, int week, SubmitMyReviewCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.BasedOn is not { } basedOn || basedOn < 0) // validator
            return ReviewErrors.Stale;
        var context = await reader.LoadAsync(ct); // NFR-f09-review-tuan-001: học viên theo token
        if (!context.IsSuccess)
            return context.Error!;
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct);
        if (!view.IsSuccess)
            return view.Error!;
        var (student, today, phase) = (context.Value.Student, context.Value.Today, view.Value.Phase);
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;
        var at = clock.UtcNow;

        Result<MyReviewDto> result;
        try
        {
            result = await unitOfWork.ExecuteInTransactionAsync<MyReviewDto>(async token =>
            {
                var review = await reviews.GetForUpdateAsync(student.Id, phase.Id, week, token);
                try
                {
                    // @BR-f09-review-tuan-004 @BR-f09-review-tuan-020
                    ReviewPolicy.CheckWrite(student.CoachingStatus, data.Week, today);
                    var content = MyReviewInput.Content(command.Stress, command.Note, command.PhotoUrl, command.Videos, data.Exercises);
                    content.EnsureSubmittable();
                    var snapshot = snapshots.Serialize(loader.Report(data, content.Stress));
                    if (review is null)
                    {
                        if (basedOn != 0)
                            return ReviewErrors.Stale;
                        // @BR-f09-review-tuan-007 @BR-f09-review-tuan-008: hạn chốt lúc nộp bản 1
                        review = WeeklyReview.Submit(student.Id, phase.Id, week, student.EffectiveReviewDeadline.DeadlineFor(data.Week.LastDay),
                            content, snapshot, at);
                        reviews.Add(review);
                    }
                    else
                    {
                        // @BR-f09-review-tuan-021 @BR-f09-review-tuan-023
                        review.Resubmit(basedOn, content, snapshot, at);
                    }
                }
                catch (DomainException e)
                {
                    return ReviewErrors.From(e);
                }
                // @BR-f09-review-tuan-018: nộp một bản mới xoá nháp
                if (await drafts.GetForUpdateAsync(student.Id, phase.Id, week, token) is { } draft)
                    drafts.Remove(draft);
                await unitOfWork.SaveChangesAsync(token);
                return GetMyReviewHandler.Build(student, phase, data, review, null, today, loader, snapshots);
            }, ct);
        }
        catch (UniqueConstraintException)
        {
            return ReviewErrors.Stale; // NFR-f09-review-tuan-004: lưới cuối của unique index
        }
        if (result.IsSuccess)
            logger.LogInformation("Nộp review phase {PhaseId} tuần {Week} bản {Number} (trễ: {Late})", phase.Id, week, result.Value.LatestNumber, result.Value.Late);
        return result;
    }
}
