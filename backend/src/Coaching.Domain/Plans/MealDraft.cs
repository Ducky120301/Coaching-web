namespace Coaching.Domain.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-002: một bữa trong bản lưu nháp gửi trọn thực đơn. <see cref="Id"/> null = bữa mới;
/// <see cref="OriginalMealId"/> = bữa gốc đã ghép (ADR-f05b-thuc-don-chi-tieu-008).
/// </summary>
public sealed record MealDraft(
    Guid? Id,
    Guid? OriginalMealId,
    string? Name,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    IReadOnlyList<MealItemDraft> Items);

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-003: một món trong bữa của bản lưu nháp. <see cref="Id"/> null = món mới (server chụp bản từ thư viện);
/// <see cref="OriginalItemId"/> = món gốc (về thực đơn gốc). Lượng theo đơn vị của bản chụp.
/// </summary>
public sealed record MealItemDraft(Guid? Id, Guid? OriginalItemId, Guid FoodId, decimal? Quantity);
