using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class MacroAmountsTests
{
    private static readonly Guid Chicken = Guid.NewGuid();
    private static readonly Guid Rice = Guid.NewGuid();
    private static readonly Guid Egg = Guid.NewGuid();
    private static readonly Guid Whey = Guid.NewGuid();
    private static readonly Guid Salt = Guid.NewGuid();
    private static readonly Guid Oil = Guid.NewGuid();

    private static readonly Dictionary<Guid, FoodSnapshot> Library = new()
    {
        [Chicken] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(165m, 0m, 3.6m, 23m)),
        [Rice] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.2m, 0.3m, 2.7m)),
        [Egg] = new("Trứng gà", FoodGroup.Protein, FoodUnit.Piece, new FoodNutrition(72m, 0.4m, 4.8m, 6.3m)),
        [Whey] = new("Whey", FoodGroup.Protein, FoodUnit.Scoop, new FoodNutrition(92m, 0m, 0m, 23m)),
        [Salt] = new("Muối hồng", FoodGroup.Other, FoodUnit.Gram, null),
        [Oil] = new("Dầu", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(0.36m, 0m, 0.04m, 0m)),
    };

    private static Phase PhaseWith(params MealDraft[] meals)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));
        phase.ReplaceMenu(meals, id => Library.GetValueOrDefault(id));
        return phase;
    }

    private static MealDraft Meal(string name, params (Guid Food, decimal Quantity)[] items) =>
        new(null, null, name, null, null, items.Select(i => new MealItemDraft(null, null, i.Food, i.Quantity)).ToList());

    // @BR-f05b-thuc-don-chi-tieu-013: gram → số liệu 100g × lượng / 100 (Ức gà 200 g, Protein 23 → 46; Cơm 250 g, 130 kcal → 325)
    [Fact]
    public void BR013_Gram_item_amounts_are_per_100g_times_quantity_over_100()
    {
        Assert.Equal(new MacroAmounts(330m, 0m, 7.2m, 46m), MacroAmounts.Of(Library[Chicken], 200m));
        Assert.Equal(325m, MacroAmounts.Of(Library[Rice], 250m).Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-014: đơn vị đếm → số liệu 1 đơn vị × lượng (Trứng 2 quả, Protein 6,3 → 12,6; Whey 1,5 scoop, 92 kcal → 138)
    [Fact]
    public void BR014_Count_item_amounts_are_per_unit_times_quantity()
    {
        Assert.Equal(12.6m, MacroAmounts.Of(Library[Egg], 2m).Protein);
        Assert.Equal(138m, MacroAmounts.Of(Library[Whey], 1.5m).Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-015: không tính macro → góp 0 mọi số
    [Fact]
    public void BR015_No_macro_food_adds_zero()
    {
        Assert.Equal(MacroAmounts.Zero, MacroAmounts.Of(Library[Salt], 2m));

        var phase = PhaseWith(Meal("Bữa trưa", (Rice, 500m), (Salt, 2m)));

        Assert.Equal(650m, phase.Meals[0].Totals.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-016: tổng bữa = tổng các món, tính lại khi bỏ món
    [Fact]
    public void BR016_Meal_totals_are_the_sum_of_its_items_and_follow_changes()
    {
        var phase = PhaseWith(Meal("Bữa sáng", (Chicken, 200m), (Egg, 2m)));
        Assert.Equal(new MacroAmounts(474m, 0.8m, 16.8m, 58.6m), phase.Meals[0].Totals);

        var meal = phase.Meals[0];
        phase.ReplaceMenu(
            [new MealDraft(meal.Id, null, meal.Name, null, null, [new MealItemDraft(meal.Items[0].Id, null, Chicken, 200m)])],
            id => Library.GetValueOrDefault(id));

        Assert.Equal(new MacroAmounts(330m, 0m, 7.2m, 46m), phase.Meals[0].Totals);
    }

    // @BR-f05b-thuc-don-chi-tieu-017: tổng ngày = mọi món của mọi bữa; thực đơn trống → 0
    [Fact]
    public void BR017_Day_totals_add_every_meal_and_an_empty_menu_is_zero()
    {
        var phase = PhaseWith(Meal("Bữa sáng", (Egg, 2m)), Meal("Bữa trưa", (Rice, 250m), (Chicken, 200m)), Meal("Bữa tối"));

        Assert.Equal(new MacroAmounts(144m + 325m + 330m, 0.8m + 70.5m, 9.6m + 0.75m + 7.2m, 12.6m + 6.75m + 46m), phase.MenuTotals);
        Assert.Equal(MacroAmounts.Zero, PhaseWith().MenuTotals);
    }

    // @BR-f05b-thuc-don-chi-tieu-018 @ADR-f05b-thuc-don-chi-tieu-004: cộng số chưa làm tròn — 3 món × 0,04 Fat = 0,12 (không phải 0)
    [Fact]
    public void BR018_Totals_add_unrounded_amounts()
    {
        var phase = PhaseWith(Meal("Bữa phụ", (Oil, 100m), (Oil, 100m), (Oil, 100m)));

        Assert.All(phase.Meals[0].Items, i => Assert.Equal(0.04m, i.Amounts.Fat));
        Assert.Equal(0.12m, phase.Meals[0].Totals.Fat);
        Assert.Equal(0.12m, phase.MenuTotals.Fat);
    }
}
