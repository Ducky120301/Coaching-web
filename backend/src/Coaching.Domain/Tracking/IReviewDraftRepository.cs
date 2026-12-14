namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-002: nháp review theo (học viên, phase, tuần) — tối đa một mỗi tuần.</summary>
public interface IReviewDraftRepository
{
    /// <summary>
    /// Nháp của tuần, được theo dõi để sửa / xoá; không có → null. Chỉ gọi trong <c>IUnitOfWork.ExecuteInTransactionAsync</c> SAU khi đã khoá review của tuần
    /// (<c>IWeeklyReviewRepository.GetForUpdateAsync</c>, @ADR-f09-review-tuan-005) — query chỉ đọc dùng <see cref="GetAsync"/>.
    /// </summary>
    Task<ReviewDraft?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default);

    /// <summary>Nháp của tuần, không theo dõi (query chỉ đọc); không có → null.</summary>
    Task<ReviewDraft?> GetAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default);

    /// <summary>Mọi nháp của học viên, không theo dõi.</summary>
    Task<IReadOnlyList<ReviewDraft>> ListByStudentAsync(Guid studentId, CancellationToken ct = default);

    void Add(ReviewDraft draft);

    void Remove(ReviewDraft draft);
}
