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
/// @ADR-f08-dashboard-tien-do-004 NFR-f08-dashboard-tien-do-001: snapshot mọi học viên của coach bằng 11 truy vấn cố định (+2 truy vấn tách khi có phase
/// đang chạy mang phiên bản hiệu lực trong (hôm kia, hôm nay]) — không truy vấn riêng từng học viên. NFR-f08-dashboard-tien-do-002: mọi truy vấn lọc
/// CoachId. Log thời gian để so NFR-001 trên staging.
/// </summary>
internal sealed class DashboardSnapshotReader(AppDbContext db, IClock clock, ILogger<DashboardSnapshotReader> logger) : IDashboardSnapshotReader
{
    public async Task<IReadOnlyList<StudentSnapshot>> ReadAsync(Guid coachId, DateOnly today, CancellationToken ct = default)
    {
        var started = Stopwatch.GetTimestamp();
        var dayBefore = today.AddDays(-2);
        var yesterday = today.AddDays(-1);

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

        // 3b. @ADR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-032: khoảng tạm dừng của phase sống — MỘT truy vấn cho mọi học viên (NFR-f08-dashboard-tien-do-001)
        var phasePauses = (await (from pause in db.Set<PhasePause>().AsNoTracking()
                                  join p in db.Phases on pause.PhaseId equals p.Id
                                  where p.CoachId == coachId && (p.Status == PhaseStatus.Running || p.Status == PhaseStatus.Paused)
                                  select new { pause.PhaseId, pause.PausedOn, pause.ResumedOn })
                .ToListAsync(ct))
            .ToLookup(x => x.PhaseId, x => new PausePeriod(x.PausedOn, x.ResumedOn));

        // 4. lịch tuần mẫu của phase đang chạy (bảng nội dung = phiên bản áp dụng hôm nay — ADR-f06b-phien-ban-giao-an-002)
        var templates = (await db.Phases.AsNoTracking()
                .Where(p => p.CoachId == coachId && p.Status == PhaseStatus.Running)
                .SelectMany(p => p.Sessions.Where(s => s.Weekday != null).Select(s => new { PhaseId = p.Id, Weekday = s.Weekday!.Value, s.Name }))
                .ToListAsync(ct))
            .ToLookup(x => x.PhaseId, x => new WeeklySession(x.Weekday, x.Name));

        // 5. @ADR-f08-dashboard-tien-do-004: phase đang chạy có phiên bản hiệu lực trong (hôm kia, hôm nay] → nạp aggregate (nội dung từng ngày khác bảng)
        var versioned = (await db.Phases.AsNoTracking()
                .Where(p => p.CoachId == coachId && p.Status == PhaseStatus.Running
                    && p.Versions.Any(v => v.EffectiveDate > dayBefore && v.EffectiveDate <= today
                        && (v.Status == PhaseVersionStatus.Applied || v.Status == PhaseVersionStatus.Pending)))
                .Include(p => p.Sessions)
                .Include(p => p.Versions)
                .AsSplitQuery()
                .ToListAsync(ct))
            .ToDictionary(p => p.Id);

        // 6. @BR-f08-dashboard-tien-do-006: check-in hôm kia + hôm qua
        var checkIns = await (from c in db.CheckIns.AsNoTracking()
                              join s in db.Students on c.StudentId equals s.Id
                              where s.CoachId == coachId && c.Date >= dayBefore && c.Date <= yesterday
                              select new { c.StudentId, c.Date })
            .ToListAsync(ct);

        // 7. @BR-f08-dashboard-tien-do-007: nhật ký hôm kia + hôm qua của phase đang chạy (mọi trạng thái)
        var logs = await (from l in db.SessionLogs.AsNoTracking()
                          join p in db.Phases on l.PhaseId equals p.Id
                          where p.CoachId == coachId && p.Status == PhaseStatus.Running && l.Date >= dayBefore && l.Date <= yesterday
                          select new { l.PhaseId, l.Date })
            .ToListAsync(ct);

        // 8. @ADR-f08-dashboard-tien-do-002: dời buổi của phase đang chạy
        var moves = (await (from m in db.SessionMoves.AsNoTracking()
                            join p in db.Phases on m.PhaseId equals p.Id
                            where p.CoachId == coachId && p.Status == PhaseStatus.Running
                            select m)
                .ToListAsync(ct))
            .ToLookup(m => m.PhaseId);

        // 9. @BR-f08-dashboard-tien-do-008 @BR-f09-review-tuan-057: review Đã nộp theo phase + tuần (thời điểm nộp bản mới nhất — @BR-f09-review-tuan-058)
        var submitted = await (from r in db.WeeklyReviews.AsNoTracking()
                               join s in db.Students on r.StudentId equals s.Id
                               where s.CoachId == coachId && r.Status == WeeklyReviewStatus.Submitted
                               select new { r.StudentId, r.PhaseId, r.WeekNumber, r.SubmittedAt })
            .ToListAsync(ct);

        // 10. @BR-f08-dashboard-tien-do-016: hành động mới nhất của học viên ở mỗi bảng (một truy vấn, OUTER APPLY TOP 1)
        var latest = await db.Students.AsNoTracking()
            .Where(s => s.CoachId == coachId)
            .Select(s => new
            {
                s.Id,
                Review = db.WeeklyReviews.Where(r => r.StudentId == s.Id).OrderByDescending(r => r.SubmittedAt)
                    .Select(r => new LastRow(r.SubmittedAt, r.WeekNumber, null)).FirstOrDefault(),
                CheckIn = db.CheckIns.Where(c => c.StudentId == s.Id).OrderByDescending(c => c.UpdatedAt)
                    .Select(c => new LastRow(c.UpdatedAt, null, null)).FirstOrDefault(),
                Log = db.SessionLogs.Where(l => l.StudentId == s.Id).OrderByDescending(l => l.UpdatedAt)
                    .Select(l => new LastRow(l.UpdatedAt, null, l.SessionName)).FirstOrDefault(),
            })
            .ToListAsync(ct);

        var pausedSince = pauses.GroupBy(p => p.StudentId)
            .ToDictionary(g => g.Key, g => DateOnly.FromDateTime(clock.ToVietnamTime(g.Max(p => p.At)).DateTime));
        var phasesOf = phases.ToLookup(p => p.StudentId);
        var checkInDays = checkIns.ToLookup(c => c.StudentId, c => c.Date);
        var loggedDays = logs.ToLookup(l => l.PhaseId, l => l.Date);
        var pendingReviews = submitted.ToLookup(r => r.StudentId, r => new PendingReview(r.PhaseId, r.WeekNumber, r.SubmittedAt));
        var latestOf = latest.ToDictionary(l => l.Id);

        var result = students.Select(s =>
            {
                var own = phasesOf[s.Id].ToList();
                var running = own.FirstOrDefault(p => p.Status == PhaseStatus.Running);
                var last = latestOf[s.Id];
                return new StudentSnapshot
                {
                    Id = s.Id,
                    FullName = s.FullName,
                    Email = s.Email.Value,
                    SearchKey = s.SearchKey,
                    CoachingStatus = s.CoachingStatus,
                    AccountStatus = s.AccountStatus,
                    CredentialsSentAt = s.CredentialsSentAt,
                    PausedSince = pausedSince.TryGetValue(s.Id, out var since) ? since : null,
                    Phases = own.Select(p => p.ToSnapshot(phasePauses[p.Id].ToList())).ToList(),
                    RunningSchedule = running is null ? null : ScheduleOf(running, templates, versioned, moves, phasePauses[running.Id].ToList(), today),
                    CheckInDays = checkInDays[s.Id].ToHashSet(),
                    LoggedDays = running is null ? new HashSet<DateOnly>() : loggedDays[running.Id].ToHashSet(),
                    SubmittedReviews = pendingReviews[s.Id].ToList(),
                    LastAction = Latest(last.Review, last.CheckIn, last.Log),
                };
            })
            .ToList();

        logger.LogInformation("Dashboard coach {CoachId} ngày {Today}: {Students} học viên trong {Elapsed} ms", coachId, today, result.Count,
            Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        return result;
    }

    /// <summary>
    /// @ADR-f08-dashboard-tien-do-003 @ADR-f08-dashboard-tien-do-004: aggregate (phiên bản từng ngày) khi có phiên bản mới trong cửa sổ, ngược lại lịch cố định
    /// từ bảng. @ADR-f10-chuyen-phase-002: lịch cố định mang khoảng dừng của phase (ngày dừng không có buổi).
    /// </summary>
    private static PlannedSchedule ScheduleOf(PhaseRow running, ILookup<Guid, WeeklySession> templates, IReadOnlyDictionary<Guid, Phase> versioned,
        ILookup<Guid, SessionMove> moves, IReadOnlyList<PausePeriod> pauses, DateOnly today)
    {
        if (versioned.TryGetValue(running.Id, out var aggregate))
            return PlannedSchedule.Of(aggregate, moves[running.Id], today);
        var timeline = PhaseTimeline.Of(running.StartDate, running.Weeks, pauses, today);
        return PlannedSchedule.Fixed(running.Id, running.StartDate,
            PlannedSchedule.LastDayOf(running.Status, timeline, running.EndedOn, today),
            new PlanContent(templates[running.Id].ToList(), running.CheckInMetrics, ActivityTargets.Empty), moves[running.Id], timeline);
    }

    private static StudentAction? Latest(LastRow? review, LastRow? checkIn, LastRow? log)
    {
        var candidates = new List<StudentAction>(3);
        if (review is not null)
            candidates.Add(new StudentAction(StudentActionKind.ReviewSubmitted, review.At, Week: review.Week));
        if (checkIn is not null)
            candidates.Add(new StudentAction(StudentActionKind.CheckIn, checkIn.At));
        if (log is not null)
            candidates.Add(new StudentAction(StudentActionKind.SessionLogged, log.At, Session: log.Session));
        return candidates.MaxBy(a => a.At);
    }

    private sealed record LastRow(DateTimeOffset At, int? Week, string? Session);

    private sealed record PhaseRow(Guid Id, Guid StudentId, string Name, PhaseStatus Status, DateOnly StartDate, int Weeks, DateOnly? EndedOn,
        CheckInMetric CheckInMetrics)
    {
        public PhaseSnapshot ToSnapshot(IReadOnlyList<PausePeriod> pauses) => new(Id, Name, Status, StartDate, Weeks, EndedOn, pauses);
    }
}
