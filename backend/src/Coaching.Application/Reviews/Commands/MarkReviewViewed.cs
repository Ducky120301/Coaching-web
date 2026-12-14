using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Common;

namespace Coaching.Application.Reviews.Commands;

public sealed record MarkReviewViewedCommand(int? Number);

/// <summary>@ADR-f09-review-tuan-006 @BR-f09-review-tuan-039: lệnh riêng khi coach mở một bản — chỉ bản mới nhất của review Đã nộp chuyển sang Đã xem.</summary>
public sealed class MarkReviewViewedHandler(AdminReviewLoader loader, IUnitOfWork unitOfWork)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, MarkReviewViewedCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (command.Number is not { } number) // validator
            return ReviewErrors.Stale;
        return await unitOfWork.ExecuteInTransactionAsync<AdminReviewDto>(async token =>
        {
            var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: true, token);
            if (!context.IsSuccess)
                return context.Error!;
            if (context.Value.Review is not { } review)
                return ReviewErrors.NotSubmitted;
            AdminReviewDto dto;
            try
            {
                review.MarkViewed(number);
                dto = loader.Build(context.Value, number); // bản không có → 404 review.not_found
            }
            catch (DomainException e)
            {
                return ReviewErrors.From(e);
            }
            await unitOfWork.SaveChangesAsync(token);
            return dto;
        }, ct);
    }
}
