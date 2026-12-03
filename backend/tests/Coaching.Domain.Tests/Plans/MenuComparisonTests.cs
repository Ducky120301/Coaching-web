using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class MenuComparisonTests
{
    private static readonly Guid UcGa = Guid.NewGuid();
    private static readonly Guid CaTrang = Guid.NewGuid();
    private static readonly Guid ComTrang = Guid.NewGuid();
    private static readonly Guid HanhNhan = Guid.NewGuid();
    private static readonly Guid Chuoi = Guid.NewGuid();

    private static readonly Dictionary<Guid, FoodSnapshot> Library = new()
    {
        [UcGa] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120m, 0m, 2.6m, 22.5m)),
        [CaTrang] = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1m, 19.6m)),
        [ComTrang] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.7m, 0.3m, 2.7m)),
        [HanhNhan] = new("Hạnh nhân", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(579m, 21.6m, 49.9m, 21.2m)),
        [Chuoi] = new("Chuối (bỏ vỏ)", FoodGroup.Fruit, FoodUnit.Gram, new FoodNutrition(89m, 22.8m, 0.3m, 1.1m)),
    };

    private static MealItemDraft Item(Guid food, decimal quantity) => new(null, null, food, quantity);

    private static void Save(Phase phase, IEnumerable<MealDraft> meals) =>
        phase.ReplaceMenu(meals.ToList(), Library.GetValueOrDefault);

    private static List<MealDraft> Current(Phase phase) => phase.Meals
        .Select(m => new MealDraft(m.Id, m.OriginalMealId, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(i.Id, i.OriginalItemId, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>Đổi các dòng món của bữa <paramref name="meal"/> bằng <paramref name="change"/> rồi lưu.</summary>
    private static void Edit(Phase phase, string meal, Func<List<MealItemDraft>, IEnumerable<MealItemDraft>> change) =>
        Save(phase, Current(phase).Select(m => m.Name == meal ? m with { Items = change(m.Items.ToList()).ToList() } : m));

    /// <summary>Bữa sáng: Hạnh nhân 20 · Bữa trưa: Ức gà 200, Cơm trắng 250.</summary>
    private static Phase Menu(bool pin)
    {
        var phase = Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));
        Save(phase, [
            new MealDraft(null, null, "Bữa sáng", null, null, [Item(HanhNhan, 20)]),
            new MealDraft(null, null, "Bữa trưa", null, null, [Item(UcGa, 200), Item(ComTrang, 250)]),
        ]);
        if (pin)
            phase.PinOriginalMenu();
        return phase;
    }

    private static MenuDiff Diff(Phase phase) => MenuComparison.Compare(phase.Meals, phase.OriginalMeals);

    private static Guid ItemId(Phase phase, string meal, Guid food) =>
        phase.Meals.Single(m => m.Name == meal).Items.First(i => i.FoodId == food).Id;

    private static Guid MealId(Phase phase, string meal) => phase.Meals.Single(m => m.Name == meal).Id;

    // @BR-f05b-thuc-don-chi-tieu-026: chưa chốt gốc → không đánh dấu gì, dù thực đơn đổi nhiều
    [Fact]
    public void BR026_Without_original_nothing_is_marked()
    {
        var phase = Menu(pin: false);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = CaTrang }, items[1] with { Quantity = 200 }, Item(Chuoi, 100)]);

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentItemIds);
        Assert.Empty(diff.DifferentMealIds);
        Assert.False(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-024: ngay sau khi chốt không đánh dấu gì
    [Fact]
    public void BR023_Right_after_pin_nothing_is_marked_and_menu_is_identical()
    {
        var diff = Diff(Menu(pin: true));

        Assert.Empty(diff.DifferentItemIds);
        Assert.Empty(diff.DifferentMealIds);
        Assert.True(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-024 @ADR-f05b-thuc-don-chi-tieu-007 (1)(3): đổi thực phẩm và món thêm được đánh dấu; bữa không đánh dấu
    [Fact]
    public void BR024_Swapped_and_added_items_are_marked()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = CaTrang }, items[1]]);
        Edit(phase, "Bữa sáng", items => [.. items, Item(Chuoi, 100)]);

        var diff = Diff(phase);

        Assert.Equal(
            new HashSet<Guid> { ItemId(phase, "Bữa trưa", CaTrang), ItemId(phase, "Bữa sáng", Chuoi) },
            diff.DifferentItemIds.ToHashSet());
        Assert.Empty(diff.DifferentMealIds);
        Assert.False(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-024: chỉ đổi lượng cũng đánh dấu
    [Fact]
    public void BR024_Changed_quantity_is_marked()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa trưa", items => [items[0], items[1] with { Quantity = 200 }]);

        Assert.Equal(new[] { ItemId(phase, "Bữa trưa", ComTrang) }, Diff(phase).DifferentItemIds);
    }

    // @BR-f05b-thuc-don-chi-tieu-024: đổi về lại như gốc → hết đánh dấu
    [Fact]
    public void BR024_Swapped_back_is_no_longer_marked()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = CaTrang }, items[1]]);
        Edit(phase, "Bữa trưa", items => [items[0] with { FoodId = UcGa, Quantity = 200 }, items[1]]);

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentItemIds);
        Assert.True(diff.Identical);
    }

    // @BR-f05b-thuc-don-chi-tieu-025 @ADR-f05b-thuc-don-chi-tieu-007 (4): bỏ món → bữa chứa nó được đánh dấu
    [Fact]
    public void BR025_Dropped_item_marks_its_meal()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa sáng", _ => []);

        var diff = Diff(phase);

        Assert.Equal(new[] { MealId(phase, "Bữa sáng") }, diff.DifferentMealIds);
        Assert.Empty(diff.DifferentItemIds);
    }

    // @BR-f05b-thuc-don-chi-tieu-025 @ADR-f05b-thuc-don-chi-tieu-007 (2): thêm lại như gốc (Hạnh nhân 20) → bữa hết đánh dấu
    [Fact]
    public void BR025_Adding_back_like_the_original_clears_the_meal_mark()
    {
        var phase = Menu(pin: true);
        Edit(phase, "Bữa sáng", _ => []);
        Edit(phase, "Bữa sáng", _ => [Item(HanhNhan, 20)]);

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentMealIds);
        Assert.Empty(diff.DifferentItemIds);
    }

    // @BR-f05b-thuc-don-chi-tieu-027: thêm lại "Ức gà 200" như gốc nhưng thư viện đã sửa Protein → không đánh dấu (OQ-14/OQ-22 so thực
    // phẩm + lượng) nhưng không giống hệt, để "Về thực đơn gốc" lấy lại bản chụp lúc chốt (cùng ví dụ menu-diff.spec.ts)
    [Fact]
    public void BR027_Item_added_back_with_a_newer_library_snapshot_is_not_identical()
    {
        var phase = Menu(pin: true);
        var newer = new Dictionary<Guid, FoodSnapshot>(Library)
        {
            [UcGa] = Library[UcGa] with { Nutrition = new FoodNutrition(120m, 0m, 2.6m, 25m) },
        };
        var meals = Current(phase)
            .Select(m => m.Name == "Bữa trưa" ? m with { Items = [Item(UcGa, 200), m.Items[1]] } : m)
            .ToList();
        phase.ReplaceMenu(meals, newer.GetValueOrDefault);

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentItemIds);
        Assert.Empty(diff.DifferentMealIds);
        Assert.False(diff.Identical);
    }

    // OQ-14: bữa thêm sau khi chốt → mọi món của bữa là món thêm; bản thân bữa không đánh dấu
    [Fact]
    public void BR024_Items_of_a_meal_added_after_pin_are_marked()
    {
        var phase = Menu(pin: true);
        Save(phase, [.. Current(phase), new MealDraft(null, null, "Bữa khuya", null, null, [Item(Chuoi, 100), Item(HanhNhan, 10)])]);

        var diff = Diff(phase);

        Assert.Equal(phase.Meals.Single(m => m.Name == "Bữa khuya").Items.Select(i => i.Id).ToHashSet(),
            diff.DifferentItemIds.ToHashSet());
        Assert.Empty(diff.DifferentMealIds);
    }

    // OQ-22 (a): xoá cả một bữa sau khi chốt → không có cờ nào nhưng thực đơn không còn giống gốc
    [Fact]
    public void BR027_Dropping_a_whole_meal_has_no_mark_but_is_not_identical()
    {
        var phase = Menu(pin: true);
        Save(phase, Current(phase).Where(m => m.Name != "Bữa sáng"));

        var diff = Diff(phase);

        Assert.Empty(diff.DifferentMealIds);
        Assert.Empty(diff.DifferentItemIds);
        Assert.False(diff.Identical);
    }

    // Lệch/Giả định của Task 4: Identical tính cả tên bữa và thứ tự món
    [Fact]
    public void BR027_Renamed_meal_or_reordered_items_are_not_identical()
    {
        var renamed = Menu(pin: true);
        Save(renamed, Current(renamed).Select(m => m.Name == "Bữa sáng" ? m with { Name = "Ăn sáng" } : m));
        var reordered = Menu(pin: true);
        Edit(reordered, "Bữa trưa", items => [items[1], items[0]]);

        Assert.False(Diff(renamed).Identical);
        Assert.False(Diff(reordered).Identical);
        Assert.Empty(Diff(reordered).DifferentItemIds);
    }
}
