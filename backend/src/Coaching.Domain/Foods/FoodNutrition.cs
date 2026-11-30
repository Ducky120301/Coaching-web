using Coaching.Domain.Common;

namespace Coaching.Domain.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-004: số liệu dinh dưỡng đủ 4 số (kcal, Carb, Fat, Protein) trên 100g (gram) hoặc trên 1 đơn vị
/// (@BR-f04-thu-vien-thuc-pham-005). Thực phẩm không tính macro: Food.Nutrition = null.
/// </summary>
public sealed record FoodNutrition(decimal Kcal, decimal Carb, decimal Fat, decimal Protein)
{
    /// <summary>Sức chứa của cột decimal(9,2) — chặn kỹ thuật, không phải giới hạn nghiệp vụ (spec: không giới hạn tối đa).</summary>
    public const decimal MaxValue = 9_999_999.99m;

    public static FoodNutrition? Create(decimal? kcal, decimal? carb, decimal? fat, decimal? protein)
    {
        decimal?[] values = [kcal, carb, fat, protein];

        // @BR-f04-thu-vien-thuc-pham-007: trống cả 4 = không tính macro; thiếu một phần → không lưu
        if (values.All(v => v is null))
            return null;
        if (values.Any(v => v is null))
            throw new DomainException("food.nutrition_incomplete",
                "Nhập đủ cả 4 số kcal, Carb, Fat, Protein hoặc để trống cả 4.");

        // @BR-f04-thu-vien-thuc-pham-006: không âm, tối đa 2 chữ số thập phân
        if (values.Any(v => v < 0))
            throw new DomainException("food.nutrition_negative", "Số liệu dinh dưỡng không được âm.");
        if (values.Any(v => v is { } value && value != Math.Round(value, 2)))
            throw new DomainException("food.nutrition_precision", "Số liệu dinh dưỡng tối đa 2 chữ số thập phân.");
        if (values.Any(v => v > MaxValue))
            throw new DomainException("food.nutrition_too_large", "Số liệu dinh dưỡng quá lớn.");

        // @BR-f04-thu-vien-thuc-pham-012: kcal giữ đúng số nhập, không tính lại từ macro
        return new FoodNutrition(kcal!.Value, carb!.Value, fat!.Value, protein!.Value);
    }
}
