using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>Thực đơn gốc: chốt, đánh dấu khác gốc (BR-f05b-thuc-don-chi-tieu-023…026). Mọi thực phẩm tính theo gram.</summary>
[Binding]
public sealed class PhaseOriginalMenuSteps(StudentApi students, PhaseApi phases, MenuApi menus)
{
    private const string DefaultMeal = "Bữa trưa";
    private const decimal AddedGrams = 100m;

    // Nhóm của thực phẩm trong ví dụ spec (số liệu mặc định lấy từ bảng của MenuApi.EnsureFoodAsync)
    private static readonly IReadOnlyDictionary<string, string> Groups = new Dictionary<string, string>
    {
        ["Ức gà"] = "Đạm",
        ["Cá trắng"] = "Đạm",
        ["Cơm trắng"] = "Tinh bột",
        ["Hạnh nhân"] = "Chất béo",
        ["Chuối (bỏ vỏ)"] = "Trái cây",
        ["Dứa"] = "Trái cây",
    };

    private Task<Guid> FoodAsync(string name) => menus.EnsureFoodAsync(name, Groups.GetValueOrDefault(name, "Khác"), "gram");

    private async Task DraftAsync(string student, string phase)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase));
    }

    private static MealItemCommand NewItem(Guid foodId, decimal grams) => new(null, null, foodId, grams);

    private static MealCommand NewMeal(string name, params MealItemCommand[] items) => new(null, null, name, null, null, items);

    private static IEnumerable<MealItemCommand> ItemsOf(MealCommand meal) => (meal.Items ?? []).OfType<MealItemCommand>();

    /// <summary>Đổi (hoặc bỏ khi <paramref name="change"/> trả null) món đầu tiên là <paramref name="foodId"/>, giữ Id + lineage.</summary>
    private static IReadOnlyList<MealCommand> ChangeFirst(IReadOnlyList<MealCommand> meals, Guid foodId,
        Func<MealItemCommand, MealItemCommand?> change, string? mealName = null)
    {
        var done = false;
        var result = new List<MealCommand>(meals.Count);
        foreach (var meal in meals)
        {
            var items = new List<MealItemCommand?>();
            foreach (var item in ItemsOf(meal))
            {
                if (!done && item.FoodId == foodId && (mealName is null || meal.Name == mealName))
                {
                    done = true;
                    if (change(item) is { } next)
                        items.Add(next);
                    continue;
                }
                items.Add(item);
            }
            result.Add(meal with { Items = items });
        }
        Assert.True(done, "Thực đơn không có món cần đổi.");
        return result;
    }

    /// <summary>Thêm món vào cuối bữa <paramref name="mealName"/>; chưa có bữa đó thì thêm bữa mới ở cuối thực đơn.</summary>
    private static IReadOnlyList<MealCommand> AddTo(IReadOnlyList<MealCommand> meals, string mealName, MealItemCommand item) =>
        meals.Any(m => m.Name == mealName)
            ? meals.Select(m => m.Name == mealName ? m with { Items = [.. ItemsOf(m), item] } : m).ToList()
            : [.. meals, NewMeal(mealName, item)];

    private async Task<IReadOnlyList<MealCommand>> SwapAsync(IReadOnlyList<MealCommand> meals, string from, string to, decimal? grams)
    {
        var (fromId, toId) = (await FoodAsync(from), await FoodAsync(to));
        return ChangeFirst(meals, fromId, i => i with { FoodId = toId, Quantity = grams ?? i.Quantity });
    }

    private async Task<PhaseDetailDto> SaveAsync(Func<IReadOnlyList<MealCommand>, Task<IReadOnlyList<MealCommand>>> change)
    {
        var current = MenuApi.ToCommands((await phases.GetAsync(phases.Phase)).Menu);
        var next = await change(current);
        return await menus.SaveMenuAsync(phases.Phase, _ => next);
    }

    private Task<PhaseDetailDto> CurrentAsync(string? phase = null) => phases.GetAsync(phase ?? phases.Phase);

    private static IEnumerable<MealItemDto> Items(MenuDto menu) => menu.Meals.SelectMany(m => m.Items);

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-024 @BR-f05b-thuc-don-chi-tieu-025 (dùng lại ở BR-f05b-thuc-don-chi-tieu-049)
    // (Reqnroll không nhận nhóm bắt tuỳ chọn không khớp — tách mỗi biến thể một binding)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" đã chốt thực đơn gốc có món ""([^""]*)"" (\S+) gram trong bữa ""([^""]*)""$")]
    public async Task PinnedWith(string student, string phase, string food, string grams, string meal)
    {
        await DraftAsync(student, phase);
        var item = NewItem(await FoodAsync(food), FoodApi.Number(grams));
        await menus.SaveMenuAsync(phase, _ => [NewMeal(meal, item)], pin: true);
    }

    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" đã chốt thực đơn gốc có món ""([^""]*)"" (\S+) gram$")]
    public Task PinnedWithDefaultMeal(string student, string phase, string food, string grams) =>
        PinnedWith(student, phase, food, grams, DefaultMeal);

    // @BR-f05b-thuc-don-chi-tieu-026 (dùng lại ở BR-f05b-thuc-don-chi-tieu-049 với ", với món …"): mặc định Bữa sáng (Hạnh nhân 20),
    // Bữa trưa (Ức gà 200, Cơm trắng 250), không chốt
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" chưa chốt thực đơn gốc$")]
    public async Task NotPinned(string student, string phase)
    {
        await DraftAsync(student, phase);
        IReadOnlyList<MealCommand> menu =
        [
            NewMeal("Bữa sáng", NewItem(await FoodAsync("Hạnh nhân"), 20)),
            NewMeal(DefaultMeal, NewItem(await FoodAsync("Ức gà"), 200), NewItem(await FoodAsync("Cơm trắng"), 250)),
        ];
        await menus.SaveMenuAsync(phase, _ => menu);
    }

    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" chưa chốt thực đơn gốc, với món ""([^""]*)"" (\S+) gram trong bữa ""([^""]*)""$")]
    public async Task NotPinnedWith(string student, string phase, string food, string grams, string meal)
    {
        await DraftAsync(student, phase);
        var item = NewItem(await FoodAsync(food), FoodApi.Number(grams));
        await menus.SaveMenuAsync(phase, _ => [NewMeal(meal, item)]);
    }

    // @BR-f05b-thuc-don-chi-tieu-023
    [When(@"^coach chốt (?:thực đơn hiện tại làm thực đơn gốc|lại thực đơn gốc) của phase đó$")]
    public Task Pin() => menus.PinAsync(phases.Phase);

    // @BR-f05b-thuc-don-chi-tieu-023 @BR-f05b-thuc-don-chi-tieu-024: đổi món giữ Id + lineage; không nêu lượng → giữ lượng cũ
    [Given(@"^coach đã đổi món ""([^""]*)"" sang ""([^""]*)""$")]
    public Task SwappedBefore(string from, string to) => SaveAsync(meals => SwapAsync(meals, from, to, null));

    [Given(@"^coach đã đổi món ""([^""]*)"" sang ""([^""]*)"" (\S+) gram$")]
    public Task SwappedBeforeTo(string from, string to, string grams) =>
        SaveAsync(meals => SwapAsync(meals, from, to, FoodApi.Number(grams)));

    // @BR-f05b-thuc-don-chi-tieu-024
    [When(@"^coach đổi món ""([^""]*)"" về lại ""([^""]*)"" (\S+) gram$")]
    public Task SwapBack(string from, string to, string grams) =>
        SaveAsync(meals => SwapAsync(meals, from, to, FoodApi.Number(grams)));

    // @BR-f05b-thuc-don-chi-tieu-024
    [When(@"^coach lưu phase với ""([^""]*)"" đã đổi sang ""([^""]*)"" và ""([^""]*)"" mới thêm vào bữa ""([^""]*)""$")]
    public Task SwapAndAdd(string from, string to, string added, string meal) =>
        SaveAsync(async meals => AddTo(await SwapAsync(meals, from, to, null), meal, NewItem(await FoodAsync(added), AddedGrams)));

    // @BR-f05b-thuc-don-chi-tieu-024
    [When(@"^coach đổi lượng ""([^""]*)"" thành (\S+) gram$")]
    public Task ChangeQuantity(string food, string grams) =>
        SaveAsync(async meals => ChangeFirst(meals, await FoodAsync(food), i => i with { Quantity = FoodApi.Number(grams) }));

    // @BR-f05b-thuc-don-chi-tieu-025 (dùng lại ở BR-f05b-thuc-don-chi-tieu-049 "khỏi thực đơn của phase đó")
    [Given(@"^coach đã bỏ món ""([^""]*)"" khỏi bữa ""([^""]*)""$")]
    [When(@"^coach bỏ món ""([^""]*)"" khỏi bữa ""([^""]*)""$")]
    public Task Drop(string food, string meal) =>
        SaveAsync(async meals => ChangeFirst(meals, await FoodAsync(food), _ => null, meal));

    [Given(@"^coach đã bỏ món ""([^""]*)"" khỏi thực đơn của phase đó$")]
    [When(@"^coach bỏ món ""([^""]*)"" khỏi thực đơn của phase đó$")]
    public Task DropFromMenu(string food) =>
        SaveAsync(async meals => ChangeFirst(meals, await FoodAsync(food), _ => null));

    // @BR-f05b-thuc-don-chi-tieu-025: thêm lại không lineage — khớp món gốc theo (thực phẩm, lượng)
    [When(@"^coach thêm lại (\S+) gram ""([^""]*)"" vào bữa ""([^""]*)""$")]
    public Task AddBack(string grams, string food, string meal) =>
        SaveAsync(async meals => AddTo(meals, meal, NewItem(await FoodAsync(food), FoodApi.Number(grams))));

    // @BR-f05b-thuc-don-chi-tieu-026: đổi thực phẩm, đổi lượng và thêm món
    [When(@"^coach lưu phase với nhiều món đã đổi và món mới thêm$")]
    public Task ChangeMany() => SaveAsync(async meals =>
    {
        var swapped = await SwapAsync(meals, "Ức gà", "Cá trắng", null);
        var changed = ChangeFirst(swapped, await FoodAsync("Cơm trắng"), i => i with { Quantity = 200 });
        return AddTo(changed, "Bữa sáng", NewItem(await FoodAsync("Chuối (bỏ vỏ)"), AddedGrams));
    });

    // @BR-f05b-thuc-don-chi-tieu-023: bản gốc = đúng các bữa (tên, giờ ăn) với món (tên, đơn vị, lượng) theo thứ tự lúc chốt
    [Then(@"^thực đơn gốc của phase ""([^""]*)"" là đúng (\d+) bữa đó với các món và lượng lúc chốt$")]
    public async Task OriginalIsMenu(string phase, int count)
    {
        var detail = await CurrentAsync(phase);
        var original = Assert.IsType<MenuDto>(detail.OriginalMenu);
        Assert.Equal(count, original.Meals.Count);
        Assert.Equal(
            detail.Menu.Meals.Select(m => (m.Name, m.StartTime, m.EndTime, string.Join("|", m.Items.Select(i => $"{i.Name} {i.Quantity} {i.Unit}")))),
            original.Meals.Select(m => (m.Name, m.StartTime, m.EndTime, string.Join("|", m.Items.Select(i => $"{i.Name} {i.Quantity} {i.Unit}")))));
    }

    // @BR-f05b-thuc-don-chi-tieu-023
    [Then(@"^thực đơn gốc của phase ""([^""]*)"" có món ""([^""]*)"" (\S+) gram và không còn món ""([^""]*)""$")]
    public async Task OriginalHas(string phase, string food, string grams, string gone)
    {
        var original = Assert.IsType<MenuDto>((await CurrentAsync(phase)).OriginalMenu);
        Assert.Contains(Items(original), i => i.Name == food && i.Quantity == FoodApi.Number(grams) && i.Unit == "Gram");
        Assert.DoesNotContain(Items(original), i => i.Name == gone);
    }

    // @BR-f05b-thuc-don-chi-tieu-024
    [Then(@"^món (""[^""]+""(?: và món ""[^""]+"")*) được đánh dấu khác gốc$")]
    public async Task ItemsMarked(string list)
    {
        var items = Items((await CurrentAsync()).Menu).ToList();
        foreach (var name in StepText.Quoted(list))
            Assert.True(items.Single(i => i.Name == name).DiffersFromOriginal, $"Món \"{name}\" chưa được đánh dấu khác gốc.");
    }

    // @BR-f05b-thuc-don-chi-tieu-024
    [Then(@"^món ""([^""]*)"" trong bữa ""([^""]*)"" không được đánh dấu khác gốc$")]
    public async Task ItemNotMarked(string food, string meal)
    {
        var item = (await CurrentAsync()).Menu.Meals.Single(m => m.Name == meal).Items.Single(i => i.Name == food);
        Assert.False(item.DiffersFromOriginal);
    }

    // @BR-f05b-thuc-don-chi-tieu-025
    [Then(@"^bữa ""([^""]*)"" được đánh dấu khác gốc$")]
    public async Task MealMarked(string meal) =>
        Assert.True((await CurrentAsync()).Menu.Meals.Single(m => m.Name == meal).DiffersFromOriginal);

    // @BR-f05b-thuc-don-chi-tieu-025
    [Then(@"^bữa ""([^""]*)"" không được đánh dấu khác gốc$")]
    public async Task MealNotMarked(string meal)
    {
        var dto = (await CurrentAsync()).Menu.Meals.Single(m => m.Name == meal);
        Assert.False(dto.DiffersFromOriginal);
        Assert.DoesNotContain(dto.Items, i => i.DiffersFromOriginal);
    }

    // @BR-f05b-thuc-don-chi-tieu-026
    [Then(@"^không món và bữa nào của thực đơn được đánh dấu khác gốc$")]
    public async Task NothingMarked()
    {
        var detail = await CurrentAsync();
        Assert.Null(detail.OriginalMenu);
        Assert.NotEmpty(Items(detail.Menu));
        Assert.DoesNotContain(detail.Menu.Meals, m => m.DiffersFromOriginal);
        Assert.DoesNotContain(Items(detail.Menu), i => i.DiffersFromOriginal);
    }
}
