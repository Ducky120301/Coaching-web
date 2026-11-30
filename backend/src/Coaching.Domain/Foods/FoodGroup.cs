namespace Coaching.Domain.Foods;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-003 @ADR-f04-thu-vien-thuc-pham-003: 6 nhóm macro chính cố định — Đạm, Tinh bột, Chất béo,
/// Trái cây, Rau, Khác. Lưu dạng chuỗi; web admin đổi sang nhãn tiếng Việt.
/// </summary>
public enum FoodGroup
{
    Protein,
    Carb,
    Fat,
    Fruit,
    Vegetable,
    Other,
}
