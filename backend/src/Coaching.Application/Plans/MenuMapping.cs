using System.Globalization;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05b-thuc-don-chi-tieu-002: thực đơn trong thân PUT ↔ Domain, và Domain → DTO. Giờ ăn trên dây là "HH:mm".
/// @ADR-f05b-thuc-don-chi-tieu-004: số liệu/tổng trả decimal chưa làm tròn (web làm tròn khi trình bày);
/// @ADR-f05b-thuc-don-chi-tieu-007: cờ khác gốc tính từ <see cref="MenuComparison"/>; bản gốc không cờ, không lineage.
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

    // @BR-f05b-thuc-don-chi-tieu-001 @BR-f05b-thuc-don-chi-tieu-005 @BR-f05b-thuc-don-chi-tieu-017 @ADR-f05b-thuc-don-chi-tieu-004:
    // một thực đơn, bữa theo Position, tổng ngày chưa làm tròn
    public static MenuDto ToMenu(Phase p)
    {
        // @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 @BR-f05b-thuc-don-chi-tieu-026: cờ khác gốc do server tính lúc đọc
        var diff = MenuComparison.Compare(p.Meals, p.OriginalMeals);
        return new MenuDto(p.Meals.Select(m => ToMeal(m, diff)).ToList(), MacroDto.From(p.MenuTotals));
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-027: bản gốc đã chốt (bản chụp lúc chốt); null = chưa chốt
    public static MenuDto? ToOriginalMenu(Phase p)
    {
        if (!p.HasOriginalMenu)
            return null;
        var originals = p.OriginalMeals;
        var meals = originals.Select(m => new MealDto(
            m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), null, false, MacroDto.From(m.Totals),
            m.Items.Select(i => new MealItemDto(
                i.Id, i.Position, i.FoodId, null, i.Snapshot.Name, i.Snapshot.Group.ToString(), i.Snapshot.Unit.ToString(),
                i.Quantity.Value, Per(i.Snapshot.Nutrition), MacroDto.From(i.Amounts), false)).ToList())).ToList();
        return new MenuDto(meals, MacroDto.From(MacroAmounts.Sum(originals.Select(m => m.Totals))));
    }

    // @BR-f05b-thuc-don-chi-tieu-016: tổng bữa tính lại từ món
    private static MealDto ToMeal(Meal m, MenuDiff diff) => new(
        m.Id, m.Position, m.Name, Format(m.Time?.Start), Format(m.Time?.End), m.OriginalMealId,
        diff.DifferentMealIds.Contains(m.Id), MacroDto.From(m.Totals),
        m.Items.Select(i => ToItem(i, diff)).ToList()); // @BR-f05b-thuc-don-chi-tieu-006: theo Position

    // @BR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014 @BR-f05b-thuc-don-chi-tieu-015:
    // per = số liệu bản chụp (null = không tính macro), amounts = số liệu của món theo lượng
    private static MealItemDto ToItem(MealItem i, MenuDiff diff)
    {
        var s = i.Snapshot;
        return new MealItemDto(i.Id, i.Position, i.FoodId, i.OriginalItemId, s.Name, s.Group.ToString(), s.Unit.ToString(),
            i.Quantity.Value, Per(s.Nutrition), MacroDto.From(i.Amounts), diff.DifferentItemIds.Contains(i.Id));
    }

    // @BR-f05b-thuc-don-chi-tieu-015: thực phẩm không tính macro → per null
    private static MacroDto? Per(FoodNutrition? n) => n is null ? null : new MacroDto(n.Kcal, n.Carb, n.Fat, n.Protein);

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
