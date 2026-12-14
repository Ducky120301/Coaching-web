using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f12-nhat-ky-checkin-006: check-in theo (học viên, ngày) — UX_CheckIns_StudentId_Date.</summary>
internal sealed class CheckInRepository(AppDbContext db) : ICheckInRepository
{
    public Task<CheckIn?> GetForUpdateAsync(Guid studentId, DateOnly date, CancellationToken ct = default) =>
        db.CheckIns.SingleOrDefaultAsync(c => c.StudentId == studentId && c.Date == date, ct);

    public async Task<IReadOnlyList<CheckIn>> ListAsync(Guid studentId, DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.CheckIns.AsNoTracking()
            .Where(c => c.StudentId == studentId && c.Date >= from && c.Date <= to)
            .OrderBy(c => c.Date)
            .ToListAsync(ct);

    public void Add(CheckIn checkIn) => db.CheckIns.Add(checkIn);
}
