namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-002: nháp review theo (học viên, phase, tuần) — tối đa một mỗi tuần.</summary>
public interface IReviewDraftRepository
{
    /// <summary>Nháp của tuần, được theo dõi; không có → null.</summary>
    Task<ReviewDraft?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default);

    /// <summary>Mọi nháp của học viên, không theo dõi.</summary>
    Task<IReadOnlyList<ReviewDraft>> ListByStudentAsync(Guid studentId, CancellationToken ct = default);

    void Add(ReviewDraft draft);

    void Remove(ReviewDraft draft);
}
