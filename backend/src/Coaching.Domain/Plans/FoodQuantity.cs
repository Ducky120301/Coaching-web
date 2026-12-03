using Coaching.Domain.Common;
using Coaching.Domain.Foods;

namespace Coaching.Domain.Plans;

/// <summary>@ADR-f05b-thuc-don-chi-tieu-004: lượng của món theo đơn vị của bản chụp (cột decimal(9,1)).</summary>
public sealed record FoodQuantity(decimal Value)
{
    public const decimal MinCount = 0.5m;

    /// <summary>
    /// Khả năng lưu của cột decimal(9,1) — giới hạn kỹ thuật, KHÔNG phải mức trần nghiệp vụ (OQ-12: lượng không có mức tối đa).
    /// Vượt mức này là dữ liệu không hợp lệ, báo cùng câu chữ của đơn vị.
    /// </summary>
    public const decimal StorageMax = 99_999_999.9m;

    public static FoodQuantity Create(FoodUnit unit, decimal? value)
    {
        if (unit == FoodUnit.Gram)
        {
            // @BR-f05b-thuc-don-chi-tieu-011: số nguyên lớn hơn 0, không có mức tối đa (OQ-12)
            if (value is not { } grams || grams < 1 || grams > StorageMax || grams != decimal.Truncate(grams))
                throw new DomainException("menu.quantity_invalid", "Lượng tính theo gram là số nguyên lớn hơn 0.");
            return new FoodQuantity(grams);
        }

        // @BR-f05b-thuc-don-chi-tieu-012: quả/scoop/muỗng/thìa — bội số của 0,5 lớn hơn 0, không có mức tối đa (OQ-12)
        if (value is not { } count || count < MinCount || count > StorageMax || count * 2 != decimal.Truncate(count * 2))
            throw new DomainException("menu.quantity_invalid", $"Lượng tính theo {LabelOf(unit)} là bội số của 0,5 lớn hơn 0.");
        return new FoodQuantity(count);
    }

    private static string LabelOf(FoodUnit unit) => unit switch
    {
        FoodUnit.Piece => "quả",
        FoodUnit.Scoop => "scoop",
        FoodUnit.Spoon => "muỗng",
        FoodUnit.Teaspoon => "thìa",
        _ => "gram",
    };
}
