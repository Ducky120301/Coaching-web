using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// Món của thực đơn gốc (bảng PhaseOriginalMealItems). @ADR-f05b-thuc-don-chi-tieu-001: bản sao bất biến lúc chốt, không hành vi.
/// @BR-f05b-thuc-don-chi-tieu-027: giữ bản chụp số liệu lúc chốt để "về gốc" dùng lại. Cột lưu bằng thuộc tính private (như Food của F04),
/// ngoài aggregate chỉ thấy <see cref="Snapshot"/>, <see cref="Quantity"/>, <see cref="Amounts"/>.
/// </summary>
public sealed class OriginalMealItem : Entity<Guid>
{
    public int Position { get; private set; }

    public Guid FoodId { get; private set; }

    private string Name { get; set; } = default!;

    private FoodGroup FoodGroup { get; set; }

    private FoodUnit Unit { get; set; }

    private decimal? Kcal { get; set; }

    private decimal? Carb { get; set; }

    private decimal? Fat { get; set; }

    private decimal? Protein { get; set; }

    private decimal QuantityValue { get; set; }

    public FoodSnapshot Snapshot => new(Name, FoodGroup, Unit,
        Kcal is { } kcal ? new FoodNutrition(kcal, Carb!.Value, Fat!.Value, Protein!.Value) : null);

    public FoodQuantity Quantity => FoodQuantity.Create(Unit, QuantityValue);

    public MacroAmounts Amounts => MacroAmounts.Of(Snapshot, QuantityValue);

    private OriginalMealItem() { }

    private OriginalMealItem(Guid id) : base(id) { }

    // @BR-f05b-thuc-don-chi-tieu-023: chép đúng thực phẩm, bản chụp, lượng, vị trí của món lúc chốt
    internal static OriginalMealItem CopyOf(MealItem item) => new(Guid.CreateVersion7())
    {
        Position = item.Position,
        FoodId = item.FoodId,
        Name = item.Snapshot.Name,
        FoodGroup = item.Snapshot.Group,
        Unit = item.Snapshot.Unit,
        Kcal = item.Snapshot.Nutrition?.Kcal,
        Carb = item.Snapshot.Nutrition?.Carb,
        Fat = item.Snapshot.Nutrition?.Fat,
        Protein = item.Snapshot.Nutrition?.Protein,
        QuantityValue = item.Quantity.Value,
    };

    // @BR-f05c-nhan-ban-phase-022 @ADR-f05c-nhan-ban-phase-001: chép món gốc của phase nguồn sang thực đơn gốc của bản nhân bản —
    // Id mới; giữ vị trí, thực phẩm, bản chụp (kể cả không tính macro) và lượng; không đọc thư viện
    internal static OriginalMealItem CopyOf(OriginalMealItem source) => new(Guid.CreateVersion7())
    {
        Position = source.Position,
        FoodId = source.FoodId,
        Name = source.Name,
        FoodGroup = source.FoodGroup,
        Unit = source.Unit,
        Kcal = source.Kcal,
        Carb = source.Carb,
        Fat = source.Fat,
        Protein = source.Protein,
        QuantityValue = source.QuantityValue,
    };

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: món gốc theo bản chụp — dùng lại <paramref name="existing"/> hoặc tạo mới với <paramref name="id"/>.</summary>
    internal static OriginalMealItem Restore(OriginalMealItem? existing, Guid id, OriginalMealItemContent content, int position)
    {
        var row = existing ?? new OriginalMealItem(id);
        row.Position = position;
        row.FoodId = content.FoodId;
        row.Name = content.Snapshot.Name;
        row.FoodGroup = content.Snapshot.Group;
        row.Unit = content.Snapshot.Unit;
        row.Kcal = content.Snapshot.Nutrition?.Kcal;
        row.Carb = content.Snapshot.Nutrition?.Carb;
        row.Fat = content.Snapshot.Nutrition?.Fat;
        row.Protein = content.Snapshot.Nutrition?.Protein;
        row.QuantityValue = content.Quantity;
        return row;
    }
}
