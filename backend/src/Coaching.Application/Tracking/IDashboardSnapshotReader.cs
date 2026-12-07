using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004 NFR-f08-dashboard-tien-do-001: snapshot MỌI học viên của coach bằng một số truy vấn cố định (không truy vấn riêng từng
/// học viên). NFR-f08-dashboard-tien-do-002: chỉ học viên có CoachId = <paramref name="coachId"/>.
/// </summary>
public interface IDashboardSnapshotReader
{
    Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default);
}
