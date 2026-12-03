using System.Globalization;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-002: thực đơn trong thân PUT ↔ Domain, và Domain → DTO. Giờ ăn trên dây là "HH:mm".
/// Tổng = 0 và không đánh dấu khác gốc cho tới Task 3 (số liệu) / Task 4 (khác gốc); món trả bản chụp (Task 2).
/// </summary>
public static class MenuMapping
{
    private const string TimeFormat = "HH:mm";

    /// <summary>Thân PUT → bản nháp Domain. null = thân hỏng (phần tử null, giờ không phải "HH:mm") → 400 phase.menu_invalid.</summary>
    public static IReadOnlyList<MealDraft>? ToDrafts(IReadOnlyList<MealCommand?> meals)
    {
        var drafts = new List<MealDraft>(meals.Count);
        foreach (var meal in meals)
        {
            if (meal is null || meal.Items?.Any(i => i is null) == true)
                return null;
            if (!TryParseTime(meal.StartTime, out var start) || !TryParseTime(meal.EndTime, out var end))
                return null;
            drafts.Add(new MealDraft(meal.Id, meal.OriginalMealId, meal.Name, start, end,
                (meal.Items ?? []).Select(i => new MealItemDraft(i!.Id, i.OriginalItemId, i.FoodId, i.Quantity)).ToList()));
        }
        return drafts;
    }

    // @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005: một thực đơn, bữa theo Position
    public static MenuDto ToMenu(Phase p) => new(p.Meals.Select(ToMeal).ToList(), MacroDto.Zero);

    private static MealDto ToMeal(Meal m) => new(
        m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), m.OriginalMealId, false, MacroDto.Zero,
        m.Items.Select(ToItem).ToList()); // @BR-f05b-thuc-don-chi-tieu-006: theo Position

    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: tên/nhóm/đơn vị/số liệu lấy từ bản chụp; Amounts = 0 tới Task 3
    private static MealItemDto ToItem(MealItem i)
    {
        var s = i.Snapshot;
        var per = s.Nutrition is { } n ? new MacroDto(n.Kcal, n.Carb, n.Fat, n.Protein) : null;
        return new MealItemDto(i.Id, i.Position, i.FoodId, i.OriginalItemId, s.Name, s.Group.ToString(), s.Unit.ToString(),
            i.Quantity.Value, per, MacroDto.Zero, false);
    }

    private static string? Format(TimeOnly? time) => time?.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static bool TryParseTime(string? text, out TimeOnly? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (!TimeOnly.TryParseExact(text.Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return false;
        time = parsed;
        return true;
    }
}
