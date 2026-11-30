namespace Coaching.Domain.Foods;

/// <summary>
/// @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: 5 đơn vị tính cố định — gram, quả, scoop, muỗng, thìa.
/// Gram: số liệu trên 100g; đơn vị khác: trên 1 đơn vị (BR-f04-thu-vien-thuc-pham-005).
/// </summary>
public enum FoodUnit
{
    Gram,
    Piece,
    Scoop,
    Spoon,
    Teaspoon,
}
