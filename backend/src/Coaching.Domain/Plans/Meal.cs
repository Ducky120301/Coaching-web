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

    private readonly List<MealItem> _items = [];

    /// <summary>@BR-f05b-thuc-don-chi-tieu-006: các món, sắp theo Position khi đọc.</summary>
    public IReadOnlyList<MealItem> Items => _items.OrderBy(i => i.Position).ToList();

    /// <summary>@BR-f05b-thuc-don-chi-tieu-016: tổng bữa luôn tính lại từ các món (không có chỗ sửa tay).</summary>
    public MacroAmounts Totals => MacroAmounts.Sum(_items.Select(i => i.Amounts));

    private Meal() { }

    private Meal(Guid id) : base(id) { }

    internal static Meal New() => new(Guid.CreateVersion7());

    /// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa dựng lại từ bản chụp.</summary>
    internal static Meal WithId(Guid id) => new(id);

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: ghi bữa theo bản chụp; <paramref name="originalMealId"/> đã đổi sang Id bữa gốc thật của phase.</summary>
    internal void Restore(MealContent content, int position, Guid? originalMealId, IReadOnlyList<MealItem> items)
    {
        Position = position;
        Name = content.Name;
        StartTime = content.StartTime;
        EndTime = content.EndTime;
        OriginalMealId = originalMealId;
        _items.Clear();
        _items.AddRange(items);
    }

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

    /// <summary>@ADR-f05b-thuc-don-chi-tieu-006: chốt gốc trỏ bữa hiện tại vào bản chép của chính nó.</summary>
    internal void LinkOriginal(Guid originalMealId) => OriginalMealId = originalMealId;

    /// <summary>
    /// @BR-f05c-nhan-ban-phase-020 @ADR-f05c-nhan-ban-phase-001: chép bữa của phase nguồn — Id mới; giữ vị trí, tên, giờ ăn và mọi món theo
    /// thứ tự. @ADR-f05c-nhan-ban-phase-002 @BR-f05c-nhan-ban-phase-023: lineage bữa/món trỏ vào thực đơn gốc của BẢN qua
    /// <paramref name="remap"/> để đánh dấu khác gốc (tính lúc đọc) ra đúng như nguồn.
    /// </summary>
    internal static Meal CopyOf(Meal source, Func<Guid, Guid?> remap)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(remap);

        var copy = new Meal(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            StartTime = source.StartTime,
            EndTime = source.EndTime,
            OriginalMealId = source.OriginalMealId is { } original ? remap(original) : null,
        };
        copy._items.AddRange(source._items.Select(item => MealItem.CopyOf(item, remap)));
        return copy;
    }

    // @BR-f05b-thuc-don-chi-tieu-006: ghi theo đúng thứ tự gửi lên, Position = 1..n; món không còn bị bỏ khỏi bữa
    internal void ReplaceItems(IReadOnlyList<MealItem.Pending> rows)
    {
        var applied = rows.Select((row, index) => row.Apply(index + 1)).ToList();
        _items.Clear();
        _items.AddRange(applied);
    }

    /// <summary>Bữa đã kiểm hợp lệ, chờ ghi.</summary>
    internal sealed record Details(string Name, MealTime? Time);
}
