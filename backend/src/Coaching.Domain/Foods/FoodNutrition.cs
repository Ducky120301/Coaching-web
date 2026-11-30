namespace Coaching.Domain.Foods;

/// <summary>
/// @ADR-f04-thu-vien-thuc-pham-004: số liệu dinh dưỡng đủ 4 số (kcal, Carb, Fat, Protein) trên 100g (gram) hoặc trên 1 đơn vị.
/// Thực phẩm không tính macro: Food.Nutrition = null. Kiểm giá trị ở Create (Task 3).
/// </summary>
public sealed record FoodNutrition(decimal Kcal, decimal Carb, decimal Fat, decimal Protein);
