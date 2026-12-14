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
            .Include(l => l.Sets)
            .Where(l => phaseIds.Contains(l.PhaseId))
            .OrderBy(l => l.Date).ThenBy(l => l.Id)
            .ToListAsync(ct);

    // @ADR-f09-review-tuan-004 NFR-f09-review-tuan-006: chỉ tuần n−1…n; kèm bài cho SessionLog.Progress (đã ghi / tổng bài) của số liệu theo ngày
    public async Task<IReadOnlyList<SessionLog>> ListLogsWithExercisesAsync(Guid phaseId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.SessionLogs.AsNoTracking()
            .Include(l => l.Exercises)
            .Include(l => l.Sets)
            .AsSplitQuery()
            .Where(l => l.PhaseId == phaseId && l.Date >= from && l.Date <= to)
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

    // @ADR-f09-review-tuan-011 @BR-f09-review-tuan-059: projection — không kéo JSON Snapshot / nhận xét
    public async Task<IReadOnlyList<ReviewEvent>> ListReviewEventsAsync(Guid studentId, CancellationToken ct = default)
    {
        var submissions = await db.WeeklyReviews.AsNoTracking().Where(r => r.StudentId == studentId)
            .SelectMany(r => r.Submissions.Select(s => new ReviewEvent(r.Id, r.WeekNumber, "reviewSubmitted", s.Number, s.SubmittedAt)))
            .ToListAsync(ct);
        var responses = await db.WeeklyReviews.AsNoTracking().Where(r => r.StudentId == studentId)
            .SelectMany(r => r.Responses.Select(x => new ReviewEvent(r.Id, r.WeekNumber,
                x.Kind == ReviewResponseKind.Responded ? "reviewResponded" : "reviewMoreInfo", x.SubmissionNumber, x.At)))
            .ToListAsync(ct);
        return [.. submissions, .. responses];
    }
}
