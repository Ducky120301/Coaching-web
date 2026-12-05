using Coaching.Domain.Common;

namespace Coaching.Domain.Plans;

/// <summary>
/// Bữa của thực đơn gốc (bảng PhaseOriginalMeals). @ADR-f05b-thuc-don-chi-tieu-001 @ADR-f05b-thuc-don-chi-tieu-006: bản chép bất biến
/// của một bữa lúc chốt; không lineage. Giờ ăn lưu 2 cột private, đọc qua <see cref="Time"/>.
/// </summary>
public sealed class OriginalMeal : Entity<Guid>
{
    private readonly List<OriginalMealItem> _items = [];

    public int Position { get; private set; }

    public string Name { get; private set; } = default!;

    private TimeOnly? StartTime { get; set; }

    private TimeOnly? EndTime { get; set; }

    public MealTime? Time => StartTime is { } start ? new MealTime(start, EndTime) : null;

    public IReadOnlyList<OriginalMealItem> Items => _items.OrderBy(i => i.Position).ToList();

    public MacroAmounts Totals => Items.Aggregate(MacroAmounts.Zero, (sum, item) => sum.Add(item.Amounts));

    private OriginalMeal() { }

    private OriginalMeal(Guid id) : base(id) { }

    /// <summary>@ADR-f06b-phien-ban-giao-an-001: bữa gốc dựng lại từ bản chụp.</summary>
    internal static OriginalMeal WithId(Guid id) => new(id);

    /// <summary>@ADR-f06b-phien-ban-giao-an-002: ghi bữa gốc theo bản chụp.</summary>
    internal void Restore(OriginalMealContent content, int position, IReadOnlyList<OriginalMealItem> items)
    {
        Position = position;
        Name = content.Name;
        StartTime = content.StartTime;
        EndTime = content.EndTime;
        _items.Clear();
        _items.AddRange(items);
    }

    // @BR-f05b-thuc-don-chi-tieu-023: chép tên, giờ ăn, vị trí và mọi món (theo thứ tự) của bữa lúc chốt
    internal static OriginalMeal CopyOf(Meal meal)
    {
        var copy = new OriginalMeal(Guid.CreateVersion7())
        {
            Position = meal.Position,
            Name = meal.Name,
            StartTime = meal.Time?.Start,
            EndTime = meal.Time?.End,
        };
        copy._items.AddRange(meal.Items.Select(OriginalMealItem.CopyOf));
        return copy;
    }

    /// <summary>
    /// @BR-f05c-nhan-ban-phase-022 @ADR-f05c-nhan-ban-phase-002: chép bữa gốc của phase nguồn (Id mới, vị trí, tên, giờ ăn, món theo thứ tự)
    /// và ghi bảng ánh xạ Id gốc của nguồn → Id gốc của bản (bữa và từng món) để bữa/món hiện tại của bản trỏ lại đúng dòng gốc của bản.
    /// </summary>
    internal static OriginalMeal CopyOf(OriginalMeal source, IDictionary<Guid, Guid> idMap)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(idMap);

        var copy = new OriginalMeal(Guid.CreateVersion7())
        {
            Position = source.Position,
            Name = source.Name,
            StartTime = source.StartTime,
            EndTime = source.EndTime,
        };
        idMap[source.Id] = copy.Id;
        foreach (var item in source.Items)
        {
            var itemCopy = OriginalMealItem.CopyOf(item);
            idMap[item.Id] = itemCopy.Id;
            copy._items.Add(itemCopy);
        }
        return copy;
    }
}
