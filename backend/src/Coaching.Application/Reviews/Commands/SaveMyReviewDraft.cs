using Coaching.Application.Abstractions;
using Coaching.Application.Client;
using Coaching.Application.Common;
using Coaching.Application.Reviews.Queries;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews.Commands;

public sealed record SaveMyReviewDraftCommand(int? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos);

/// <summary>Thân PUT …/draft — stress số thập phân như <see cref="SubmitMyReviewRequest"/>.</summary>
public sealed record SaveMyReviewDraftRequest(decimal? Stress, string? Note, string? PhotoUrl, IReadOnlyList<MyReviewVideoInput>? Videos)
{
    public Result<SaveMyReviewDraftCommand> ToCommand() => MyReviewInput.Stress(Stress) is { IsSuccess: true } stress
        ? new SaveMyReviewDraftCommand(stress.Value, Note, PhotoUrl, Videos)
        : MyReviewInput.StressInvalid;
}

/// <summary>
/// @BR-f09-review-tuan-016 @BR-f09-review-tuan-017 @BR-f09-review-tuan-019: lưu nháp (không phải bản nộp). @ADR-f09-review-tuan-005: khoá review của tuần
/// trước khi kiểm trạng thái; hai lần lưu nháp đầu đồng thời → bắt lỗi unique, chạy lại một lần.
/// </summary>
public sealed class SaveMyReviewDraftHandler(StudentPlanReader reader, ReviewWeekLoader loader, IWeeklyReviewRepository reviews,
    IReviewDraftRepository drafts, IReviewSnapshotSerializer snapshots, IUnitOfWork unitOfWork, IClock clock)
{
    public async Task<Result<MyReviewDto>> HandleAsync(Guid phaseId, int week, SaveMyReviewDraftCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        var context = await reader.LoadAsync(ct); // NFR-f09-review-tuan-001: học viên theo token
        if (!context.IsSuccess)
            return context.Error!;
        var view = await reader.LoadPhaseAsync(context.Value, phaseId, ct);
        if (!view.IsSuccess)
            return view.Error!;
        var (student, today, phase) = (context.Value.Student, context.Value.Today, view.Value.Phase);
        if (await loader.LoadAsync(student.Id, phase, week, today, ct) is not { } data)
            return ReviewErrors.NotFound;

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await unitOfWork.ExecuteInTransactionAsync<MyReviewDto>(async token =>
                {
                    var review = await reviews.GetForUpdateAsync(student.Id, phase.Id, week, token);
                    ReviewDraft? draft;
                    try
                    {
                        // @BR-f09-review-tuan-016 (cùng mốc ngày cuối tuần như nộp) @BR-f09-review-tuan-020
                        ReviewPolicy.CheckWrite(student.CoachingStatus, data.Week, today);
                        review?.EnsureDraftAllowed(); // @BR-f09-review-tuan-017
                        var content = MyReviewInput.Content(command.Stress, command.Note, command.PhotoUrl, command.Videos, data.Exercises);
                        draft = await drafts.GetForUpdateAsync(student.Id, phase.Id, week, token);
                        if (draft is null)
                        {
                            draft = ReviewDraft.Create(student.Id, phase.Id, week, content, clock.UtcNow);
                            drafts.Add(draft);
                        }
                        else
                        {
                            draft.Save(content, clock.UtcNow);
                        }
                    }
                    catch (DomainException e)
                    {
                        return ReviewErrors.From(e);
                    }
                    await unitOfWork.SaveChangesAsync(token);
                    return GetMyReviewHandler.Build(student, phase, data, review, draft, today, loader, snapshots);
                }, ct);
            }
            catch (UniqueConstraintException) when (attempt == 0)
            {
                // @ADR-f09-review-tuan-005: request khác vừa tạo nháp — ExecuteInTransactionAsync đã ChangeTracker.Clear(); lần hai cập nhật nháp đã có
            }
        }
    }
}
