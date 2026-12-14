using Coaching.Application.Common;
using Coaching.Domain.Common;

namespace Coaching.Application.Reviews.Queries;

/// <summary>@ADR-f09-review-tuan-006: chỉ đọc — KHÔNG đổi trạng thái (đánh dấu Đã xem là lệnh riêng). Chưa nộp → 404 review.not_submitted.</summary>
public sealed class GetStudentReviewHandler(AdminReviewLoader loader)
{
    public async Task<Result<AdminReviewDto>> HandleAsync(Guid studentId, Guid phaseId, int week, int? number, CancellationToken ct = default)
    {
        var context = await loader.LoadAsync(studentId, phaseId, week, forUpdate: false, ct);
        if (!context.IsSuccess)
            return context.Error!;
        if (context.Value.Review is null)
            return ReviewErrors.NotSubmitted;
        try
        {
            return loader.Build(context.Value, number);
        }
        catch (DomainException e)
        {
            return ReviewErrors.From(e); // bản không có → 404
        }
    }
}
