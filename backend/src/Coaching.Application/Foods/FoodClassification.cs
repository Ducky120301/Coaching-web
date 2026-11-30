using Coaching.Application.Common;
using Coaching.Domain.Foods;

namespace Coaching.Application.Foods;

internal static class FoodClassification
{
    /// <summary>
    /// @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004 @ADR-f04-thu-vien-thuc-pham-003: thiếu nhóm/đơn vị → 400 riêng;
    /// mã không thuộc danh sách cố định (kể cả số) → 400 request.invalid. Mã so theo TÊN enum, không phân biệt hoa/thường.
    /// </summary>
    public static Result<(FoodGroup Group, FoodUnit Unit)> Resolve(string? group, string? unit)
    {
        if (string.IsNullOrWhiteSpace(group))
            return FoodErrors.GroupRequired;
        if (!TryParseGroup(group, out var foodGroup))
            return FoodErrors.GroupInvalid;
        if (string.IsNullOrWhiteSpace(unit))
            return FoodErrors.UnitRequired;
        if (!TryParse<FoodUnit>(unit, out var foodUnit))
            return FoodErrors.UnitInvalid;

        return Result<(FoodGroup Group, FoodUnit Unit)>.Success((foodGroup, foodUnit));
    }

    public static bool TryParseGroup(string? text, out FoodGroup group) => TryParse(text, out group);

    private static bool TryParse<T>(string? text, out T value) where T : struct, Enum
    {
        var name = Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, text?.Trim(), StringComparison.OrdinalIgnoreCase));
        value = name is null ? default : Enum.Parse<T>(name);
        return name is not null;
    }
}
