using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Coaching.Domain.Tracking;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Reviews.Commands;

public sealed record ExerciseCommentInput(Guid ExerciseId, string Comment);

public sealed record RespondReviewCommand(int? Number, string? WeekComment, IReadOnlyList<ExerciseCommentInput>? Exercises, string? InternalNote);

/// <summary>@BR-f09-review-tuan-040 … @BR-f09-review-tuan-043 @ADR-f09-review-tuan-013: phản hồi + audit trong cùng unit of work. Bài hợp lệ tính từ lịch hiện tại.</summary>
public sealed class RespondReviewHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork, IAuditLog audit, ICurrentUser currentUser, IClock clock,
    ILogger<RespondReviewHandler> logger)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, RespondReviewCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Number is not { } number) // validator
            return ReviewErrors.Stale;
        var result = await unitOfWork.ExecuteInTransactionAsync<AdminReviewDto>(async token =>
        {
            var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: true, token);
            if (!context.IsSuccess)
                return context.Error!;
            if (context.Value.Review is not { } review)
                return ReviewErrors.NotSubmitted;
            AdminReviewDto dto;
            try
            {
                // @BR-f09-review-tuan-043: không chặn khi coaching đã kết thúc
                review.Respond(number, new ReviewFeedback(command.WeekComment,
                        (command.Exercises ?? []).Select(e => (e.ExerciseId, e.Comment)).ToList(), command.InternalNote),
                    context.Value.Data.Exercises, currentUser.UserId!.Value, clock.UtcNow);
                dto = loader.Build(context.Value, number);
            }
            catch (DomainException e)
            {
                return ReviewErrors.From(e);
            }
            // @ADR-f09-review-tuan-013 NFR-f09-review-tuan-005
            audit.Record("review.responded", "WeeklyReview", review.Id.ToString(), JsonSerializer.Serialize(new { phaseId, week, number }));
            await unitOfWork.SaveChangesAsync(token);
            return dto;
        }, ct);
        if (result.IsSuccess)
            logger.LogInformation("Coach phản hồi review {PhaseId}/{Week} bản {Number}", phaseId, week, command.Number);
        return result;
    }
}
