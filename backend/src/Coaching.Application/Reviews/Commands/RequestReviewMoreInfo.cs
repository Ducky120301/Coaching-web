using System.Text.Json;
using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;
using Microsoft.Extensions.Logging;

namespace Coaching.Application.Reviews.Commands;

public sealed record RequestReviewMoreInfoCommand(int? Number, IReadOnlyList<string>? Items);

/// <summary>@BR-f09-review-tuan-044 … @BR-f09-review-tuan-047 @ADR-f09-review-tuan-013: yêu cầu bổ sung + audit.</summary>
public sealed class RequestReviewMoreInfoHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork, IAuditLog audit, ICurrentUser currentUser,
    IClock clock, ILogger<RequestReviewMoreInfoHandler> logger)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, RequestReviewMoreInfoCommand command, CancellationToken ct = default)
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
                review.RequestMoreInfo(number, command.Items ?? [], currentUser.UserId!.Value, clock.UtcNow);
                dto = loader.Build(context.Value, number);
            }
            catch (DomainException e)
            {
                return ReviewErrors.From(e);
            }
            // @ADR-f09-review-tuan-013 NFR-f09-review-tuan-005
            audit.Record("review.more_info", "WeeklyReview", review.Id.ToString(), JsonSerializer.Serialize(new { phaseId, week, number }));
            await unitOfWork.SaveChangesAsync(token);
            return dto;
        }, ct);
        if (result.IsSuccess)
            logger.LogInformation("Coach yêu cầu bổ sung review {PhaseId}/{Week} bản {Number}", phaseId, week, command.Number);
        return result;
    }
}
