using Coaching.Domain.Tracking;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Tracking;

/// <summary>@ADR-f09-review-tuan-005: GetForUpdateAsync khoá khoảng khoá (UPDLOCK, HOLDLOCK) trên unique (StudentId, PhaseId, WeekNumber) — kể cả khi chưa có dòng.</summary>
internal sealed class WeeklyReviewRepository(AppDbContext db) : IWeeklyReviewRepository
{
    public async Task<WeeklyReview?> GetForUpdateAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default)
    {
        var ids = await db.Database.SqlQuery<Guid>(
                $"SELECT [Id] AS [Value] FROM [WeeklyReviews] WITH (UPDLOCK, HOLDLOCK) WHERE [StudentId] = {studentId} AND [PhaseId] = {phaseId} AND [WeekNumber] = {week}")
            .ToListAsync(ct);
        if (ids.Count == 0)
            return null;
        return await db.WeeklyReviews.Include(r => r.Submissions).Include(r => r.Responses).AsSplitQuery()
            .SingleAsync(r => r.Id == ids[0], ct);
    }

    public Task<WeeklyReview?> GetAsync(Guid studentId, Guid phaseId, int week, CancellationToken ct = default) =>
        db.WeeklyReviews.AsNoTracking().Include(r => r.Submissions).Include(r => r.Responses).AsSplitQuery()
            .SingleOrDefaultAsync(r => r.StudentId == studentId && r.PhaseId == phaseId && r.WeekNumber == week, ct);

    // Kéo cả Snapshot: mỗi học viên chỉ vài chục bản (< 1 MB). Hoạt động F08 dùng projection riêng (Task 14).
    public async Task<IReadOnlyList<WeeklyReview>> ListByStudentAsync(Guid studentId, CancellationToken ct = default) =>
        await db.WeeklyReviews.AsNoTracking().Include(r => r.Submissions).Include(r => r.Responses).AsSplitQuery()
            .Where(r => r.StudentId == studentId).ToListAsync(ct);

    public void Add(WeeklyReview review) => db.WeeklyReviews.Add(review);
}
