using Coaching.Application.Students;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods;

/// <summary>
/// Chi tiết thực phẩm. <see cref="Group"/>/<see cref="Unit"/>: mã enum (ADR-f04-thu-vien-thuc-pham-003); Kcal…Protein null =
/// không tính macro; <see cref="Version"/>: base64 của rowversion (BR-f04-thu-vien-thuc-pham-014).
/// </summary>
public sealed record FoodDetailDto(
    Guid Id,
    string Name,
    string Group,
    string Unit,
    decimal? Kcal,
    decimal? Carb,
    decimal? Fat,
    decimal? Protein,
    bool IsHidden,
    string Version)
{
    public static FoodDetailDto From(Food f) => new(
        f.Id, f.Name, f.Group.ToString(), f.Unit.ToString(),
        f.Nutrition?.Kcal, f.Nutrition?.Carb, f.Nutrition?.Fat, f.Nutrition?.Protein,
        f.IsHidden,
        StudentVersion.Format(f.Version)); // cùng định dạng version base64 với hồ sơ (ADR-f02-ho-so-hoc-vien-004)
}
