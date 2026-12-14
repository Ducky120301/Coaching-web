using Coaching.Application.Tracking;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-001: đọc theo dõi của một học viên — index (PhaseId, Date), (StudentId, Date), (StudentId, Status).</summary>
internal sealed class TrackingRepository(AppDbContext db) : ITrackingRepository
{
    public async Task<IReadOnlyList<SessionLog>> ListLogsAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        await db.SessionLogs.AsNoTracking()
            .Include(l => l.Exercises) // @ADR-f09-review-tuan-004: SessionLog.Progress (đã ghi / tổng bài) cho số liệu theo ngày của review
            .Include(l => l.Sets)
            .AsSplitQuery()
            .Where(l => phaseIds.Contains(l.PhaseId))
            .OrderBy(l => l.Date).ThenBy(l => l.Id)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CheckIn>> ListCheckInsAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.CheckIns.AsNoTracking()
            .Where(c => c.StudentId == studentId && c.Date >= from && c.Date <= to)
            .OrderBy(c => c.Date)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionMove>> ListMovesAsync(IReadOnlyCollection<Guid> phaseIds, CancellationToken ct = default) =>
        await db.SessionMoves.AsNoTracking()
            .Where(m => phaseIds.Contains(m.PhaseId))
            .OrderBy(m => m.FromDate)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WeeklyReview>> ListReviewsAsync(Guid studentId, CancellationToken ct = default) =>
        await db.WeeklyReviews.AsNoTracking()
            .Where(r => r.StudentId == studentId)
            .OrderBy(r => r.SubmittedAt).ThenBy(r => r.Id)
            .ToListAsync(ct);
}
