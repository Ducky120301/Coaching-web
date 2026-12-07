using System.Diagnostics;
using Coaching.Application.Abstractions;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Coaching.Infrastructure.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-004 NFR-f08-dashboard-tien-do-001: snapshot mọi học viên của coach bằng số truy vấn cố định (Task 2: học viên, lịch sử tạm
/// dừng, phase; Task 3 thêm dữ liệu theo dõi). NFR-f08-dashboard-tien-do-002: mọi truy vấn lọc CoachId. Log thời gian để so NFR-001 trên staging.
/// </summary>
internal sealed class DashboardSnapshotReader(AppDbContext db, IClock clock, ILogger<DashboardSnapshotReader> logger) : IDashboardSnapshotReader
{
    public async Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();

        // 1. học viên của coach
        var students = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .Select(s => new { s.Id, s.FullName, s.Email, s.SearchKey, s.CoachingStatus, s.AccountStatus, s.CredentialsSentAt })
            .ToListAsync(ct);

        // 2. @BR-f08-dashboard-tien-do-017: các lần chuyển sang Tạm dừng
        var pauses = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .SelectMany(s => s.StatusHistory.Where(h => h.ToStatus == CoachingStatus.Paused).Select(h => new { StudentId = s.Id, h.At }))
            .ToListAsync(ct);

        // 3. phase — chỉ dòng Phases
        var phases = await db.Phases.AsNoTracking()
            .Where(p => p.CoachId == coachId)
            .Select(p => new PhaseRow(p.Id, p.StudentId, p.Name, p.Status, p.StartDate, p.Weeks, p.EndedOn, p.CheckInMetrics))
            .ToListAsync(ct);

        var pausedSince = pauses.GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => DateOnly.FromDateTime(clock.ToVietnamTime(g.Max(p => p.At)).DateTime));
        var phasesOf = phases.ToLookup(p => p.StudentId);

        var result = students.Select(s => new StudentSnapshot
            {
                Id = s.Id,
                FullName = s.FullName,
                Email = s.Email.Value,
                SearchKey = s.SearchKey,
                CoachingStatus = s.CoachingStatus,
                AccountStatus = s.AccountStatus,
                CredentialsSentAt = s.CredentialsSentAt,
                PausedSince = pausedSince.TryGetValue(s.Id, out var since) ? since : null,
                Phases = phasesOf[s.Id].Select(p => p.ToSnapshot()).ToList(),
            })
            .ToList();

        logger.LogInformation("Dashboard coach {CoachId} ngày {Today}: {Students} học viên trong {Elapsed} ms", coachId, today, result.Count,
            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return result;
    }

    private sealed record PhaseRow(Guid Id, Guid StudentId, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn,
        CheckInMetric CheckInMetrics)
    {
        public PhaseSnapshot ToSnapshot() => new(Id, Name, Status, StartDate, Weeks, EndedOn);
    }
}
