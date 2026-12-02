using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class PhaseRepository(AppDbContext db) : IPhaseRepository
{
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId; buổi nạp cùng phase trong 1 truy vấn (NFR-f05a-phase-buoi-tap-001)
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Phases.Include(p => p.Sessions)
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);

    // @BR-f05a-phase-buoi-tap-001: mọi phase của học viên, theo index (StudentId, StartDate); danh sách không cần buổi
    public async Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CoachId == coachId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(ct);

    public void Add(Phase p) => db.Phases.Add(p);
}
