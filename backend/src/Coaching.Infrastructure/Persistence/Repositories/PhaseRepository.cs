using Coaching.Domain.Plans;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class PhaseRepository(AppDbContext db) : IPhaseRepository
{
    // NFR-f05a-phase-buoi-tap-002: lọc CoachId; buổi nạp cùng phase trong 1 truy vấn (NFR-f05a-phase-buoi-tap-001)
    public Task<Phase?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Phases.Include(p => p.Sessions).ThenInclude(s => s.Exercises)
            .SingleOrDefaultAsync(p => p.Id == id && p.CoachId == coachId, ct);

    public async Task<Phase?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)
    {
        var phase = await GetAsync(id, coachId, ct);
        if (phase is not null)
        {
            var entry = db.Entry(phase);
            entry.Property(p => p.Version).OriginalValue = expectedVersion; // @BR-f05a-phase-buoi-tap-029
            // @BR-f05a-phase-buoi-tap-029 @ADR-f05a-phase-buoi-tap-003: luôn ghi dòng Phases (kể cả khi chỉ buổi/bài đổi hoặc
            // không đổi gì) → UPDATE … WHERE Version = version lúc mở luôn chạy, rowversion luôn tăng
            entry.Property(p => p.Name).IsModified = true;
        }
        return phase;
    }

    // @BR-f05a-phase-buoi-tap-001: mọi phase của học viên, theo index (StudentId, StartDate); danh sách không cần buổi
    public async Task<IReadOnlyList<Phase>> ListByStudentAsync(Guid studentId, Guid coachId, CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.StudentId == studentId && p.CoachId == coachId)
            .OrderBy(p => p.StartDate).ThenBy(p => p.Name).ThenBy(p => p.Id)
            .ToListAsync(ct);

    // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009 @ADR-f05a-phase-buoi-tap-007: theo index (ProgramId, StartDate)
    public async Task<IReadOnlyList<Phase>> ListPublishedInProgramAsync(Guid programId, Guid exceptPhaseId,
        CancellationToken ct = default) =>
        await db.Phases.AsNoTracking()
            .Where(p => p.ProgramId == programId && p.Id != exceptPhaseId
                && (p.Status == PhaseStatus.Scheduled || p.Status == PhaseStatus.Running))
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .ToListAsync(ct);

    // @BR-f05a-phase-buoi-tap-033 @ADR-f05a-phase-buoi-tap-006: EXISTS theo index (ExerciseId) của SessionExercises
    public Task<bool> UsesExerciseAsync(Guid exerciseId, CancellationToken ct = default) =>
        db.Set<SessionExercise>().AnyAsync(e => e.ExerciseId == exerciseId, ct);

    public void Add(Phase p) => db.Phases.Add(p);

    // buổi tập xoá theo (cascade trong model + FK DB)
    public void Remove(Phase p) => db.Phases.Remove(p);
}
