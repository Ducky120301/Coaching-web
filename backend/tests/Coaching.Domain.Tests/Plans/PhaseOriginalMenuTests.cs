using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Domain.Plans;

namespace Coaching.Domain.Tests.Plans;

public sealed class PhaseOriginalMenuTests
{
    private static readonly Guid UcGa = Guid.NewGuid();
    private static readonly Guid CaTrang = Guid.NewGuid();
    private static readonly Guid ComTrang = Guid.NewGuid();
    private static readonly Guid HanhNhan = Guid.NewGuid();

    // Thư viện giả của từng test (xUnit tạo instance mới mỗi test): sửa/ẩn thực phẩm = đổi/xoá khỏi từ điển
    private readonly Dictionary<Guid, FoodSnapshot> _library = new()
    {
        [UcGa] = new("Ức gà", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(120m, 0m, 2.6m, 22.5m)),
        [CaTrang] = new("Cá trắng", FoodGroup.Protein, FoodUnit.Gram, new FoodNutrition(90m, 0m, 1m, 19.6m)),
        [ComTrang] = new("Cơm trắng", FoodGroup.Carb, FoodUnit.Gram, new FoodNutrition(130m, 28.7m, 0.3m, 2.7m)),
        [HanhNhan] = new("Hạnh nhân", FoodGroup.Fat, FoodUnit.Gram, new FoodNutrition(579m, 21.6m, 49.9m, 21.2m)),
    };

    private static Phase NewPhase() => Phase.CreateDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        new PhaseInfo("PPL + Upper", new DateOnly(2026, 11, 10), 4, 4, null, null));

    private static MealItemDraft Item(Guid food, decimal quantity, Guid? id = null, Guid? originalItemId = null) =>
        new(id, originalItemId, food, quantity);

    private static MealDraft Meal(string name, params MealItemDraft[] items) => new(null, null, name, null, null, items);

    private void Save(Phase phase, IEnumerable<MealDraft> meals) => phase.ReplaceMenu(meals.ToList(), _library.GetValueOrDefault);

    /// <summary>Thực đơn hiện tại thành bản nháp giữ Id + lineage (như web gửi lại khi "Lưu nháp").</summary>
    private static List<MealDraft> Current(Phase phase) => phase.Meals
        .Select(m => new MealDraft(m.Id, m.OriginalMealId, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(i.Id, i.OriginalItemId, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    /// <summary>"Về thực đơn gốc" như web: chép bản gốc, bỏ Id hiện tại, mang lineage của bản gốc.</summary>
    private static List<MealDraft> Restore(Phase phase) => phase.OriginalMeals
        .Select(m => new MealDraft(null, m.Id, m.Name, m.Time?.Start, m.Time?.End,
            m.Items.Select(i => new MealItemDraft(null, i.Id, i.FoodId, i.Quantity.Value)).ToList()))
        .ToList();

    private static string ErrorOf(Action action) => Assert.Throws<DomainException>(action).Code;

    private Phase PinnedPhase()
    {
        var phase = NewPhase();
        Save(phase, [
            new MealDraft(null, null, "Bữa sáng", new TimeOnly(7, 0), new TimeOnly(8, 0), [Item(HanhNhan, 20)]),
            Meal("Bữa trưa", Item(UcGa, 200), Item(ComTrang, 250)),
        ]);
        phase.PinOriginalMenu();
        return phase;
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: bản gốc = đúng bữa, giờ ăn, món, lượng, thứ tự, bản chụp lúc chốt
    [Fact]
    public void BR023_Pin_copies_meals_times_items_quantities_order_and_snapshots()
    {
        var phase = PinnedPhase();

        Assert.True(phase.HasOriginalMenu);
        var originals = phase.OriginalMeals;
        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, originals.Select(m => m.Name));
        Assert.Equal(new[] { 1, 2 }, originals.Select(m => m.Position));
        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), originals[0].Time);
        Assert.Null(originals[1].Time);
        Assert.Equal(new[] { (UcGa, 200m, 1), (ComTrang, 250m, 2) },
            originals[1].Items.Select(i => (i.FoodId, i.Quantity.Value, i.Position)));
        Assert.Equal(_library[UcGa], originals[1].Items[0].Snapshot);
        Assert.Equal(45m, originals[1].Items[0].Amounts.Protein); // 22,5 × 200 / 100
    }

    // @BR-f05b-thuc-don-chi-tieu-023 @ADR-f05b-thuc-don-chi-tieu-006: chốt gán lineage của bữa/món hiện tại vào bản chép
    [Fact]
    public void BR023_Pin_links_current_meals_and_items_to_the_copy()
    {
        var phase = PinnedPhase();

        foreach (var (meal, original) in phase.Meals.Zip(phase.OriginalMeals))
        {
            Assert.Equal(original.Id, meal.OriginalMealId);
            Assert.Equal(original.Items.Select(i => (Guid?)i.Id), meal.Items.Select(i => i.OriginalItemId));
        }
    }

    // @BR-f05b-thuc-don-chi-tieu-023: chốt lại thay bản cũ (Ức gà 200 → Cá trắng 230)
    [Fact]
    public void BR023_Pinning_again_replaces_the_previous_original()
    {
        var phase = PinnedPhase();
        var oldIds = phase.OriginalMeals.Select(m => m.Id).ToList();
        Save(phase, Current(phase).Select(m => m with
        {
            Items = m.Items.Select(i => i.FoodId == UcGa ? i with { FoodId = CaTrang, Quantity = 230 } : i).ToList(),
        }));

        phase.PinOriginalMenu();

        var lunch = phase.OriginalMeals[1];
        Assert.Equal(new[] { (CaTrang, 230m), (ComTrang, 250m) }, lunch.Items.Select(i => (i.FoodId, i.Quantity.Value)));
        Assert.DoesNotContain(phase.OriginalMeals.SelectMany(m => m.Items), i => i.FoodId == UcGa);
        Assert.Empty(phase.OriginalMeals.Select(m => m.Id).Intersect(oldIds));
    }

    // Lệch/Giả định của Task 4: chốt thực đơn rỗng = chưa có gốc
    [Fact]
    public void BR023_Pinning_an_empty_menu_leaves_no_original()
    {
        var phase = PinnedPhase();
        Save(phase, []);

        phase.PinOriginalMenu();

        Assert.False(phase.HasOriginalMenu);
        Assert.Empty(phase.OriginalMeals);
    }

    // @BR-f05b-thuc-don-chi-tieu-027 @ADR-f05b-thuc-don-chi-tieu-008: về gốc dùng bản chụp lúc chốt dù thư viện đã sửa số liệu
    // hoặc ẩn thực phẩm (nhánh b của ADR-f05b-thuc-don-chi-tieu-003)
    [Fact]
    public void BR027_Restore_keeps_the_pinned_snapshot_after_library_edit_or_hide()
    {
        var phase = PinnedPhase();
        var pinned = _library[UcGa];
        _library[UcGa] = pinned with { Nutrition = new FoodNutrition(124m, 0m, 2.6m, 23m) };
        _library.Remove(HanhNhan); // ẩn trong thư viện
        Save(phase, [Meal("Bữa khuya", Item(ComTrang, 100))]);

        Save(phase, Restore(phase));

        Assert.Equal(new[] { "Bữa sáng", "Bữa trưa" }, phase.Meals.Select(m => m.Name));
        Assert.Equal(new MealTime(new TimeOnly(7, 0), new TimeOnly(8, 0)), phase.Meals[0].Time);
        Assert.Equal(pinned, phase.Meals[1].Items[0].Snapshot);
        Assert.Equal("Hạnh nhân", phase.Meals[0].Items[0].Snapshot.Name);
        var diff = MenuComparison.Compare(phase.Meals, phase.OriginalMeals);
        Assert.True(diff.Identical);
    }

    // @ADR-f05b-thuc-don-chi-tieu-008: lineage lạ hoặc thuộc bữa gốc khác coi như null → nhánh (c) thư viện
    [Fact]
    public void ADR008_Unknown_or_foreign_lineage_is_dropped_and_falls_back_to_the_library()
    {
        var phase = PinnedPhase();
        var breakfast = phase.OriginalMeals[0];
        var lunchItem = phase.OriginalMeals[1].Items[0]; // Ức gà của Bữa trưa gốc
        _library.Remove(UcGa);

        // món gốc thuộc bữa gốc khác → không được chép bản chụp gốc → thư viện không có → từ chối, phase giữ nguyên
        var foreign = new MealDraft(null, breakfast.Id, "Bữa sáng", null, null, [Item(UcGa, 200, originalItemId: lunchItem.Id)]);
        Assert.Equal("plan.food_unavailable", ErrorOf(() => Save(phase, [foreign])));
        Assert.Equal(2, phase.Meals.Count);

        // Id lạ → null; bữa gốc lạ → null
        Save(phase, [new MealDraft(null, Guid.NewGuid(), "Bữa sáng", null, null, [Item(ComTrang, 100, originalItemId: Guid.NewGuid())])]);
        Assert.Null(phase.Meals[0].OriginalMealId);
        Assert.Null(phase.Meals[0].Items[0].OriginalItemId);
    }

    // @ADR-f05b-thuc-don-chi-tieu-008: một bữa gốc chỉ ghép với một bữa, một món gốc chỉ được một món nhận
    [Fact]
    public void ADR008_Each_original_is_claimed_once()
    {
        var phase = PinnedPhase();
        var lunch = Current(phase)[1];
        var first = lunch.Items[0];

        Save(phase, [lunch with { Items = [first, first with { Id = null }] }, lunch with { Id = null, Items = [] }]);

        Assert.Equal(lunch.OriginalMealId, phase.Meals[0].OriginalMealId);
        Assert.Null(phase.Meals[1].OriginalMealId);
        Assert.Equal(new Guid?[] { first.OriginalItemId, null }, phase.Meals[0].Items.Select(i => i.OriginalItemId));
    }

    // @ADR-f05b-thuc-don-chi-tieu-003 @ADR-f05b-thuc-don-chi-tieu-008: đổi món giữ Id + lineage, chụp lại từ thư viện
    [Fact]
    public void ADR008_Swap_keeps_id_and_lineage()
    {
        var phase = PinnedPhase();
        var before = phase.Meals[1].Items[0];

        Save(phase, Current(phase).Select(m => m with
        {
            Items = m.Items.Select(i => i.FoodId == UcGa ? i with { FoodId = CaTrang } : i).ToList(),
        }));

        var after = phase.Meals[1].Items[0];
        Assert.Equal((before.Id, before.OriginalItemId, "Cá trắng"), (after.Id, after.OriginalItemId, after.Snapshot.Name));
    }

    /// <summary>Đổi thực phẩm của món đang là <paramref name="from"/> (giữ Id + lineage) sang <paramref name="to"/>.</summary>
    private void SwapRow(Phase phase, Guid from, Guid to) => Save(phase, Current(phase).Select(m => m with
    {
        Items = m.Items.Select(i => i.FoodId == from ? i with { FoodId = to } : i).ToList(),
    }));

    // @ADR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-008: nhánh (a) đổi món về thực phẩm gốc chỉ chụp từ thư viện — đã ẩn thì từ chối
    [Fact]
    public void ADR003_Swapping_a_row_back_to_a_hidden_original_food_is_rejected()
    {
        var phase = PinnedPhase();
        SwapRow(phase, UcGa, CaTrang);
        _library.Remove(UcGa); // ẩn trong thư viện

        Assert.Equal("plan.food_unavailable", ErrorOf(() => SwapRow(phase, CaTrang, UcGa)));
        Assert.Equal("Cá trắng", phase.Meals[1].Items[0].Snapshot.Name);
    }

    // @ADR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-010: nhánh (a) đổi món về thực phẩm gốc lấy bản chụp hiện tại của thư viện
    [Fact]
    public void ADR003_Swapping_a_row_back_to_an_edited_original_food_takes_the_current_library_snapshot()
    {
        var phase = PinnedPhase();
        SwapRow(phase, UcGa, CaTrang);
        var edited = _library[UcGa] with { Nutrition = new FoodNutrition(124m, 0m, 2.6m, 23m) };
        _library[UcGa] = edited;

        SwapRow(phase, CaTrang, UcGa);

        var row = phase.Meals[1].Items[0];
        Assert.Equal(phase.OriginalMeals[1].Items[0].Id, row.OriginalItemId);
        Assert.Equal(edited, row.Snapshot);
    }
}
