namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-036: chỉ tiêu bước/ngủ/nước/muối — một số (<see cref="To"/> null), khoảng
/// từ–đến, hoặc chỉ có "từ" (<see cref="To"/> null). Lưu thành cột {Loại}Kind/From/To trên Phases.
/// </summary>
public sealed record ActivityTarget(TargetKind Kind, decimal From, decimal? To)
{
    /// <summary>
    /// Dựng từ dữ liệu coach gửi. Kiểu, "từ", "đến" đều null = không đặt chỉ tiêu (@BR-f05b-thuc-don-chi-tieu-035).
    /// Kiểu là mã chính xác "Exact" | "Range" | "AtLeast" (phân biệt hoa/thường, không nhận số).
    /// </summary>
    public static ActivityTarget? Create(TargetType type, string? kind, decimal? from, decimal? to)
    {
        var rule = TargetRule.For(type);
        if (kind is null && from is null && to is null)
            return null; // @BR-f05b-thuc-don-chi-tieu-035

        // @BR-f05b-thuc-don-chi-tieu-036: thiếu "từ" (vd. chỉ có "đến 12.000") → nhập giá trị "từ"
        if (from is not { } start)
            throw rule.ValueRequired();

        var parsed = kind switch
        {
            "Exact" => TargetKind.Exact,
            "Range" => TargetKind.Range,
            "AtLeast" => TargetKind.AtLeast,
            _ => throw rule.KindInvalid(),
        };

        var target = new ActivityTarget(parsed, start, to);
        rule.Check(target);
        return target;
    }

    /// <summary>
    /// @ADR-f10-chuyen-phase-006: trung bình cả phase thoả chỉ tiêu — một số (Exact) và "từ" (AtLeast): từ <see cref="From"/> trở lên; khoảng (Range):
    /// trong [<see cref="From"/>, <see cref="To"/>].
    /// </summary>
    public bool IsMetBy(decimal value) => Kind switch
    {
        TargetKind.Range => value >= From && (To is not { } to || value <= to),
        _ => value >= From,
    };
}
