using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class ProgramRepository(AppDbContext db) : IProgramRepository
{
    // @BR-f05a-phase-buoi-tap-001: theo chỉ mục duy nhất StudentId
    public Task<Program?> FindByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        db.Programs.SingleOrDefaultAsync(p => p.StudentId == studentId && p.CoachId == coachId, ct);

    // @ADR-f06a-phat-hanh-vong-doi-004: theo khoá chính, không lọc coach (chỉ cho Hệ thống — PhaseActivation.RunAsync)
    public Task<Program?> GetAsync(Guid programId, CancellationToken ct = default) =>
        db.Programs.AsNoTracking().SingleOrDefaultAsync(p => p.Id == programId, ct);

    public void Add(Program p) => db.Programs.Add(p);
}
