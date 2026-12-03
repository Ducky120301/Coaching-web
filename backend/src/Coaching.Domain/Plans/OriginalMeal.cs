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
}
