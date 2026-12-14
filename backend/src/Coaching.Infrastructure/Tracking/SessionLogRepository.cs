using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f12-nhat-ky-checkin-003: đọc / khoá / ghi nhật ký của một học viên theo ngày.</summary>
internal sealed class SessionLogRepository(AppDbContext db) : ISessionLogRepository
{
    // @ADR-f12-nhat-ky-checkin-003: khoá dòng nhật ký (UPDLOCK, ROWLOCK) trong transaction của lệnh — chưa có dòng thì không khoá gì (lệnh tạo khoá chương trình)
    public Task<SessionLog?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        db.SessionLogs
            .FromSqlInterpolated($"SELECT * FROM [SessionLogs] WITH (UPDLOCK, ROWLOCK) WHERE [StudentId] = {studentId} AND [Date] = {date}")
            .Include(l => l.Exercises)
            .Include(l => l.Sets)
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    public Task<SessionLog?> GetAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        db.SessionLogs.AsNoTracking()
            .Where(l => l.StudentId == studentId && l.Date == date)
            .Include(l => l.Exercises)
            .Include(l => l.Sets)
            .AsSplitQuery()
            .SingleOrDefaultAsync(ct);

    // @BR-f12-nhat-ky-checkin-025: mọi set trước ngày của các bài (mọi phase) — một truy vấn, IX_SetLogs_ExerciseId
    public async Task<IReadOnlyList<PastSet>> ListPastSetsAsync(Guid studentId, DateOnly before, IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken ct = default) =>
        await db.SessionLogs.AsNoTracking()
            .Where(l => l.StudentId == studentId && l.Date < before)
            .SelectMany(l => l.Sets.Where(s => exerciseIds.Contains(s.ExerciseId)),
                (l, s) => new PastSet(s.ExerciseId, l.Date, s.Position, s.Kg, s.Reps))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SessionLog>> ListBetweenAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.SessionLogs.AsNoTracking()
            .Where(l => l.StudentId == studentId && l.Date >= from && l.Date <= to)
            .OrderBy(l => l.Date)
            .ToListAsync(ct);

    public void Add(SessionLog log) => db.SessionLogs.Add(log);
}
