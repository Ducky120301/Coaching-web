using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class MealItemTests
{
    private static readonly Guid Chicken = Guid.NewGuid();
    private static readonly Guid Fish = Guid.NewGuid();
    private static readonly Guid Egg = Guid.NewGuid();
    private static readonly Guid HiddenShrimp = Guid.NewGuid();

    private static readonly FoodSnapshot ChickenShot = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(165m, 0m, 3.6m, 22.5m));
    private static readonly FoodSnapshot FishShot = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1.5m, 20m));
    private static readonly FoodSnapshot EggShot = new("Trứng gà", FoodGroup.Protein, FoodUnit.Piece, new FoodNutrition(72m, 0.4m, 4.8m, 6.3m));

    /// <summary>Thư viện giả: thực phẩm ẩn / không có / coach khác → null.</summary>
    private static Dictionary<Guid, FoodSnapshot> Library() => new() { [Chicken] = ChickenShot, [Fish] = FishShot, [Egg] = EggShot };

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static MealItemDraft Item(Guid foodId, decimal? quantity, Guid? id = null) => new(id, null, foodId, quantity);

    private static MealDraft Lunch(Guid? id, params MealItemDraft[] items) => new(id, null, "Bữa trưa", null, null, items);

    private static void Save(Phase phase, Dictionary<Guid, FoodSnapshot> library, params MealDraft[] meals) =>
        phase.ReplaceMenu(meals, id => library.GetValueOrDefault(id));

    private static List<MealItem> ItemsOf(Phase phase) => Assert.Single(phase.Meals).Items.ToList();

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003: món mới chụp tên, nhóm, đơn vị, số liệu từ thư viện
    [Fact]
    public void BR010_New_item_takes_a_snapshot_from_the_library()
    {
        var phase = NewPhase();

        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));

        var item = Assert.Single(ItemsOf(phase));
        Assert.Equal((Chicken, ChickenShot, 200m, 1), (item.FoodId, item.Snapshot, item.Quantity.Value, item.Position));
    }

    // @BR-f05b-thuc-don-chi-tieu-008 NFR-f05b-thuc-don-chi-tieu-002: thực phẩm ẩn / không có / coach khác (thư viện không trả bản chụp) → từ chối
    [Fact]
    public void BR008_Unavailable_food_cannot_be_added()
    {
        var phase = NewPhase();

        var error = Assert.Throws<DomainException>(() => Save(phase, Library(), Lunch(null, Item(HiddenShrimp, 200))));

        Assert.Equal(("plan.food_unavailable", "Thực phẩm không có trong thư viện hoặc đang ẩn."), (error.Code, error.Message));
        Assert.Empty(phase.Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-008: đổi món (giữ Id, đổi foodId) sang thực phẩm ẩn → từ chối, món giữ nguyên
    [Fact]
    public void BR008_Item_cannot_be_swapped_to_an_unavailable_food()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));
        var meal = Assert.Single(phase.Meals);
        var row = Assert.Single(meal.Items);

        Assert.Equal("plan.food_unavailable",
            ErrorOf(() => Save(phase, Library(), Lunch(meal.Id, Item(HiddenShrimp, 200, row.Id)))));

        Assert.Equal((Chicken, ChickenShot), (Assert.Single(ItemsOf(phase)).FoodId, Assert.Single(ItemsOf(phase)).Snapshot));
    }

    // @BR-f05b-thuc-don-chi-tieu-009: cùng thực phẩm nhiều lần trong một bữa, lượng riêng
    [Fact]
    public void BR009_Same_food_can_repeat_in_a_meal_with_its_own_quantity()
    {
        var phase = NewPhase();

        Save(phase, Library(), Lunch(null, Item(Chicken, 10), Item(Chicken, 20)));

        Assert.Equal(new[] { 10m, 20m }, ItemsOf(phase).Select(i => i.Quantity.Value));
    }

    // @BR-f05b-thuc-don-chi-tieu-010 @ADR-f05b-thuc-don-chi-tieu-003 (a): món giữ Id giữ bản chụp dù thư viện đã sửa hoặc ẩn
    [Fact]
    public void BR010_Kept_item_keeps_its_snapshot_after_the_library_changes_or_hides()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));
        var meal = Assert.Single(phase.Meals);
        var row = Assert.Single(meal.Items);

        var edited = Library();
        edited[Chicken] = ChickenShot with { Name = "Ức gà phi lê", Nutrition = new FoodNutrition(165m, 0m, 3.6m, 23m) };
        Save(phase, edited, Lunch(meal.Id, Item(Chicken, 250, row.Id)));
        Assert.Equal((row.Id, ChickenShot, 250m), (ItemsOf(phase)[0].Id, ItemsOf(phase)[0].Snapshot, ItemsOf(phase)[0].Quantity.Value));

        var hidden = Library();
        hidden.Remove(Chicken);
        Save(phase, hidden, Lunch(meal.Id, Item(Chicken, 250, row.Id)));
        Assert.Equal(ChickenShot, Assert.Single(ItemsOf(phase)).Snapshot);
    }

    // @ADR-f05b-thuc-don-chi-tieu-003: đổi foodId trên dòng có Id → giữ Id (lineage), chụp lại từ thư viện; lượng kiểm theo đơn vị mới
    [Fact]
    public void ADR003_Swapping_the_food_keeps_the_id_and_takes_a_new_snapshot()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));
        var meal = Assert.Single(phase.Meals);
        var row = Assert.Single(meal.Items);

        Save(phase, Library(), Lunch(meal.Id, Item(Fish, 230, row.Id)));
        Assert.Equal((row.Id, Fish, FishShot), (ItemsOf(phase)[0].Id, ItemsOf(phase)[0].FoodId, ItemsOf(phase)[0].Snapshot));

        // 1,5 hợp lệ với quả nhưng không hợp lệ với gram (không có mức tối đa — OQ-12 — nên chiều gram → quả không có lượng sai)
        Save(phase, Library(), Lunch(meal.Id, Item(Egg, 1.5m, row.Id)));
        Assert.Equal((row.Id, EggShot, 1.5m), (ItemsOf(phase)[0].Id, ItemsOf(phase)[0].Snapshot, ItemsOf(phase)[0].Quantity.Value));

        Assert.Equal("menu.quantity_invalid", ErrorOf(() => Save(phase, Library(), Lunch(meal.Id, Item(Chicken, 1.5m, row.Id)))));
    }

    // @BR-f05b-thuc-don-chi-tieu-006: thứ tự gửi lên là Position 1..n; Id lạ hoặc Id của bữa khác là món mới
    [Fact]
    public void BR006_Item_order_is_kept_and_foreign_ids_make_new_rows()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Egg, 2), Item(Chicken, 100), Item(Fish, 100)));
        var meal = Assert.Single(phase.Meals);
        var rows = meal.Items;

        Save(phase, Library(), Lunch(meal.Id, Item(Fish, 100, rows[2].Id), Item(Egg, 2, rows[0].Id), Item(Chicken, 100, Guid.NewGuid())));

        var items = ItemsOf(phase);
        Assert.Equal(new[] { Fish, Egg, Chicken }, items.Select(i => i.FoodId));
        Assert.Equal(new[] { 1, 2, 3 }, items.Select(i => i.Position));
        Assert.Equal((rows[2].Id, rows[0].Id), (items[0].Id, items[1].Id));
        Assert.DoesNotContain(rows[1].Id, items.Select(i => i.Id));
    }

    // @ADR-f05b-thuc-don-chi-tieu-002: lỗi ở món của bữa sau → không bữa/món nào bị đổi
    [Fact]
    public void ADR002_Error_in_a_later_item_leaves_the_menu_unchanged()
    {
        var phase = NewPhase();
        Save(phase, Library(), Lunch(null, Item(Chicken, 200)));

        Assert.Equal("menu.quantity_invalid", ErrorOf(() => Save(phase, Library(),
            new MealDraft(null, null, "Bữa sáng", null, null, [Item(Egg, 2)]), Lunch(null, Item(Chicken, 0)))));

        var meal = Assert.Single(phase.Meals);
        Assert.Equal(("Bữa trưa", 200m), (meal.Name, Assert.Single(meal.Items).Quantity.Value));
    }

    // @BR-f05b-thuc-don-chi-tieu-007: bữa chưa có món lưu được
    [Fact]
    public void BR007_Meal_without_items_is_allowed()
    {
        var phase = NewPhase();

        Save(phase, Library(), Lunch(null));

        Assert.Empty(ItemsOf(phase));
    }
}
