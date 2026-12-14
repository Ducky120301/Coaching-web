using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f09-review-tuan-002: nháp review — một mỗi (học viên, phase, tuần).</summary>
internal sealed class ReviewDraftRepository(AppDbContext db) : IReviewDraftRepository
{
    public Task<ReviewDraft?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default) =>
        db.ReviewDrafts.SingleOrDefaultAsync(d => d.StudentId == studentId && d.PhaseId == phaseId && d.WeekNumber == week, ct);

    public Task<ReviewDraft?> GetAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default) =>
        db.ReviewDrafts.AsNoTracking().SingleOrDefaultAsync(d => d.StudentId == studentId && d.PhaseId == phaseId && d.WeekNumber == week, ct);

    public async Task<IReadOnlyList<ReviewDraft>> ListByStudentAsync(Guid studentId, CancellationToken ct = default) =>
        await db.ReviewDrafts.AsNoTracking().Where(d => d.StudentId == studentId).ToListAsync(ct);

    public void Add(ReviewDraft draft) => db.ReviewDrafts.Add(draft);

    public void Remove(ReviewDraft draft) => db.ReviewDrafts.Remove(draft);
}
