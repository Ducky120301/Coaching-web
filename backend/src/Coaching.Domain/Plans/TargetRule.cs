using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>Bốn chỉ tiêu dạng số của phase.</summary>
public enum TargetType
{
    Steps,
    Sleep,
    Water,
    Salt,
}

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009: luật của từng loại chỉ tiêu — tên trong câu báo, số chữ số thập phân. Không có mức trần (OQ-16).
/// <see cref="Check"/> là nơi DUY NHẤT kiểm một <see cref="ActivityTarget"/> (khi tạo và khi Phase.SetTargets).
/// </summary>
public sealed record TargetRule(TargetType Type, string Label, int Decimals)
{
    /// <summary>
    /// Khả năng lưu của cột (bước int, ngủ/nước/muối decimal(9,1)) — giới hạn kỹ thuật, KHÔNG phải mức trần nghiệp vụ
    /// (@BR-f05b-thuc-don-chi-tieu-041: không có mức tối đa). Vượt mức này là dữ liệu không hợp lệ.
    /// </summary>
    public const decimal StorageMax = 99_999_999.9m;

    // @BR-f05b-thuc-don-chi-tieu-039 @BR-f05b-thuc-don-chi-tieu-040
    private static readonly TargetRule Steps = new(TargetType.Steps, "bước", 0);
    private static readonly TargetRule Sleep = new(TargetType.Sleep, "ngủ", 1);
    private static readonly TargetRule Water = new(TargetType.Water, "nước", 1);
    private static readonly TargetRule Salt = new(TargetType.Salt, "muối", 1);

    /// <summary>Tên trường trong <c>extensions.field</c> của ProblemDetails: steps | sleep | water | salt.</summary>
    public string Field => Type.ToString().ToLowerInvariant();

    public static TargetRule For(TargetType type) => type switch
    {
        TargetType.Steps => Steps,
        TargetType.Sleep => Sleep,
        TargetType.Water => Water,
        TargetType.Salt => Salt,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };

    public DomainException Error(string code, string message) => new(code, message, Field);

    public DomainException ValueRequired() => Error("target.value_required", $"Chỉ tiêu {Label}: nhập giá trị \"từ\".");

    public DomainException KindInvalid() => Error("target.kind_invalid", $"Chỉ tiêu {Label} không hợp lệ.");

    /// <summary>Kiểm trọn một chỉ tiêu: dạng ↔ "đến", rồi từng giá trị (âm → số nguyên/thập phân → khả năng lưu), rồi "từ" ≤ "đến".</summary>
    public void Check(ActivityTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);

        // @BR-f05b-thuc-don-chi-tieu-036: khoảng phải có "đến"; một số / chỉ có "từ" thì không có "đến"
        switch (target.Kind)
        {
            case TargetKind.Range when target.To is null:
                throw ValueRequired();
            case TargetKind.Exact or TargetKind.AtLeast when target.To is not null:
                throw KindInvalid();
            case not (TargetKind.Exact or TargetKind.Range or TargetKind.AtLeast):
                throw KindInvalid();
        }

        CheckValue(target.From);
        if (target.To is { } to)
            CheckValue(to);

        // @BR-f05b-thuc-don-chi-tieu-038
        if (target.To is { } upper && target.From > upper)
            throw Error("target.range_reversed", $"Chỉ tiêu {Label}: \"từ\" đang lớn hơn \"đến\".");
    }

    private void CheckValue(decimal value)
    {
        // @BR-f05b-thuc-don-chi-tieu-037
        if (value < 0)
            throw Error("target.negative", $"Chỉ tiêu {Label} không được âm.");

        if (decimal.Round(value, Decimals) != value)
        {
            // @BR-f05b-thuc-don-chi-tieu-039
            if (Decimals == 0)
                throw Error("target.not_integer", "Chỉ tiêu bước là số nguyên.");
            // @BR-f05b-thuc-don-chi-tieu-040
            throw Error("target.precision", $"Chỉ tiêu {Label} tối đa 1 chữ số thập phân.");
        }

        // @BR-f05b-thuc-don-chi-tieu-041: không có mức trần nghiệp vụ; chỉ chặn giá trị vượt khả năng lưu của cột (dữ liệu không hợp lệ)
        if (value > StorageMax)
            throw KindInvalid();
    }
}
