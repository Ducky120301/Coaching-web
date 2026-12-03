using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Bữa của thực đơn (bảng PhaseMeals); chỉ <see cref="Phase"/> tạo/sửa bữa.
/// @ADR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-001: các bữa của phase là thực đơn duy nhất, dùng chung mọi ngày
/// (không gắn ngày tập/nghỉ).
/// </summary>
public sealed class Meal : Entity<Guid>
{
    public const int NameMaxLength = 100;

    /// <summary>@BR-f05b-thuc-don-chi-tieu-005: vị trí 1..n trong thực đơn.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    // @ADR-f05b-thuc-don-chi-tieu-001: hai cột time(0) NULL; ngoài entity chỉ thấy Time
    private TimeOnly? StartTime { get; set; }

    private TimeOnly? EndTime { get; set; }

    /// <summary>@BR-f05b-thuc-don-chi-tieu-003: null = bữa không có giờ ăn.</summary>
    public MealTime? Time => StartTime is { } start ? new MealTime(start, EndTime) : null;

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-008: bữa gốc đã ghép (không FK); null = chưa ghép.</summary>
    public Guid? OriginalMealId { get; private set; }

    private Meal() { }

    private Meal(Guid id) : base(id) { }

    internal static Meal New() => new(Guid.CreateVersion7());

    /// <summary>Kiểm một bữa gửi lên; lỗi → DomainException và chưa bữa nào bị đổi.</summary>
    internal static Details Check(MealDraft? draft)
    {
        ArgumentNullException.ThrowIfNull(draft);

        // @BR-f05b-thuc-don-chi-tieu-002
        var name = draft.Name?.Trim();
        if (string.IsNullOrEmpty(name))
            throw new DomainException("meal.name_required", "Nhập tên bữa.");
        if (name.Length > NameMaxLength)
            throw new DomainException("meal.name_too_long", $"Tên bữa tối đa {NameMaxLength} ký tự.");

        // @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
        return new Details(name, MealTime.Create(draft.StartTime, draft.EndTime));
    }

    internal void Apply(Details details, int position, Guid? originalMealId)
    {
        Position = position;
        Name = details.Name;
        StartTime = details.Time?.Start;
        EndTime = details.Time?.End;
        OriginalMealId = originalMealId;
    }

    /// <summary>Bữa đã kiểm hợp lệ, chờ ghi.</summary>
    internal sealed record Details(string Name, MealTime? Time);
}
