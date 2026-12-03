using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>
/// @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: bản chụp thực phẩm lúc thêm vào bữa (tên, nhóm macro chính, đơn vị,
/// kcal/Carb/Fat/Protein trên 100g / 1 đơn vị; <see cref="Nutrition"/> null = không tính macro). Sửa/ẩn trong thư viện không đổi bản chụp.
/// </summary>
public sealed record FoodSnapshot(string Name, FoodGroup Group, FoodUnit Unit, FoodNutrition? Nutrition);
