namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-001 @ADR-f09-review-tuan-005: review tuần theo (học viên, phase, tuần) — tối đa một mỗi tuần.</summary>
public interface IWeeklyReviewRepository
{
    /// <summary>Review của tuần, được theo dõi, khoá UPDLOCK HOLDLOCK (cả khi chưa có dòng), kèm bản + phản hồi; không có → null.</summary>
    Task<WeeklyReview?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default);

    /// <summary>Review của tuần, không theo dõi, kèm bản + phản hồi; không có → null.</summary>
    Task<WeeklyReview?> GetAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default);

    /// <summary>Mọi review của học viên, không theo dõi, kèm bản + phản hồi.</summary>
    Task<IReadOnlyList<WeeklyReview>> ListByStudentAsync(Guid studentId, CancellationToken ct = default);

    void Add(WeeklyReview review);
}
