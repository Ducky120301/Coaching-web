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

    public void Add(Food f) => db.Foods.Add(f);

    public void Remove(Food f) => db.Foods.Remove(f);
}
