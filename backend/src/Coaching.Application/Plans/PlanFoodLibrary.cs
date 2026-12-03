using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-003: thư viện thực phẩm của coach cho một lần lưu thực đơn — bản chụp chỉ cho thực phẩm đang không ẩn
/// (@BR-f05b-thuc-don-chi-tieu-008). Thực phẩm ẩn / không có / của coach khác (NFR-f05b-thuc-don-chi-tieu-002) → không có bản chụp.
/// </summary>
public sealed class PlanFoodLibrary
{
    private readonly Dictionary<Guid, FoodSnapshot> _visible;

    private PlanFoodLibrary(Dictionary<Guid, FoodSnapshot> visible) => _visible = visible;

    public static IEnumerable<Guid> FoodIdsOf(IEnumerable<MealDraft> meals) =>
        meals.SelectMany(m => m.Items ?? []).Select(i => i.FoodId);

    // NFR-f05b-thuc-don-chi-tieu-001: một truy vấn thực phẩm cho cả thực đơn
    public static async Task<PlanFoodLibrary> LoadAsync(IFoodRepository foods, Guid coachId, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var wanted = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (wanted.Count == 0)
            return new PlanFoodLibrary(new Dictionary<Guid, FoodSnapshot>());

        // @BR-f05b-thuc-don-chi-tieu-010: chụp tên, nhóm, đơn vị, số liệu (null = không tính macro) lúc thêm
        var visible = (await foods.ListByIdsAsync(coachId, wanted, ct))
            .Where(f => !f.IsHidden)
            .ToDictionary(f => f.Id, f => new FoodSnapshot(f.Name, f.Group, f.Unit, f.Nutrition));
        return new PlanFoodLibrary(visible);
    }

    public FoodSnapshot? SnapshotFor(Guid foodId) => _visible.GetValueOrDefault(foodId);
}
