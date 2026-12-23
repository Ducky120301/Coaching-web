using Coaching.Domain.Foods;
using Microsoft.EntityFrameworkCore;

namespace Coaching.Infrastructure.Persistence.Repositories;

internal sealed class FoodRepository(AppDbContext db) : IFoodRepository
{
    public Task<Food?> GetAsync(Guid id, Guid coachId, CancellationToken ct = default) =>
        db.Foods.SingleOrDefaultAsync(f => f.Id == id && f.CoachId == coachId, ct);

    public async Task<Food?> GetForUpdateAsync(Guid id, Guid coachId, byte[] expectedVersion, CancellationToken ct = default)
    {
        var food = await GetAsync(id, coachId, ct);
        if (food is not null)
            db.Entry(food).Property(f => f.Version).OriginalValue = expectedVersion; // @BR-f04-thu-vien-thuc-pham-014
        return food;
    }

    // @BR-f04-thu-vien-thuc-pham-002: theo chỉ mục duy nhất (CoachId, NameKey) — gồm cả thực phẩm đang ẩn, mọi đơn vị
    public Task<Food?> FindByKeyAsync(Guid coachId, string nameKey, CancellationToken ct = default) =>
        db.Foods.AsNoTracking().SingleOrDefaultAsync(f => f.CoachId == coachId && f.NameKey == nameKey, ct);

    // @ADR-f05b-thuc-don-chi-tieu-003 NFR-f05b-thuc-don-chi-tieu-002: một truy vấn theo khoá chính, lọc CoachId
    public async Task<IReadOnlyList<Food>> ListByIdsAsync(Guid coachId, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        ids.Count == 0
            ? []
            : await db.Foods.AsNoTracking().Where(f => f.CoachId == coachId && ids.Contains(f.Id)).ToListAsync(ct);

    // @ADR-f15-import-giao-an-claude-005 NFR-f15-import-giao-an-claude-003: một truy vấn cho cả lần import
    public async Task<IReadOnlyList<Food>> ListAllAsync(Guid coachId, CancellationToken ct = default) =>
        await db.Foods.AsNoTracking().Where(f => f.CoachId == coachId).ToListAsync(ct);

    // @BR-f04-thu-vien-thuc-pham-008 @BR-f04-thu-vien-thuc-pham-010 @BR-f04-thu-vien-thuc-pham-011 @ADR-f04-thu-vien-thuc-pham-002:
    // 1 truy vấn theo index (CoachId, IsHidden) + LIKE '%q%' trên SearchKey (EF escape ký tự đặc biệt của LIKE) — NFR-f04-thu-vien-thuc-pham-001
    public async Task<IReadOnlyList<Food>> ListAsync(Guid coachId, FoodFilter filter, CancellationToken ct = default)
    {
        var query = db.Foods.AsNoTracking().Where(f => f.CoachId == coachId && f.IsHidden == filter.Hidden);
        if (filter.NormalizedQuery.Length > 0)
            query = query.Where(f => f.SearchKey.Contains(filter.NormalizedQuery));
        if (filter.Group is { } group)
            query = query.Where(f => f.Group == group);

        return await query.OrderBy(f => f.Name).ThenBy(f => f.Id).ToListAsync(ct);
    }

    public void Add(Food f) => db.Foods.Add(f);

    public void Remove(Food f) => db.Foods.Remove(f);
}
