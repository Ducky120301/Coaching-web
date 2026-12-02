using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class ProgramRepository(AppDbContext db) : IProgramRepository
{
    // @BR-f05a-phase-buoi-tap-001: theo chỉ mục duy nhất StudentId
    public Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        db.Programs.SingleOrDefaultAsync(p => p.StudentId == studentId && p.CoachId == coachId, ct);

    public void Add(Program p) => db.Programs.Add(p);
}
