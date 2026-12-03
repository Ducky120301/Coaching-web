using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Giờ ăn của bữa: có giờ bắt đầu, giờ kết thúc tuỳ chọn; có cả hai thì bắt đầu không sau kết thúc. Bữa không có giờ ăn = null.
/// </summary>
public sealed record MealTime(TimeOnly Start, TimeOnly? End)
{
    public static MealTime? Create(TimeOnly? start, TimeOnly? end)
    {
        // @BR-f05b-thuc-don-chi-tieu-003: không bắt buộc; có cả hai, không có, hoặc chỉ có giờ bắt đầu (OQ-08)
        if (start is null && end is null)
            return null;
        if (start is not { } from)
            throw new DomainException("meal.time_incomplete", "Bữa có giờ kết thúc thì phải có giờ bắt đầu.");

        // @BR-f05b-thuc-don-chi-tieu-004: có cả hai thì trùng nhau được, bắt đầu sau kết thúc thì không
        if (end is { } to && from > to)
            throw new DomainException("meal.time_reversed", "Giờ bắt đầu của bữa đang sau giờ kết thúc.");

        return new MealTime(from, end);
    }
}
