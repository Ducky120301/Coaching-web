using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// Nhân bản phase — thực đơn, thực đơn gốc, thực phẩm bổ sung, chỉ tiêu, check-in, độc lập khi sửa/xoá nguồn, thực phẩm đang dùng
/// (BR-f05c-nhan-ban-phase-020…025, 028, 030). Nguồn tra theo tên phase (<see cref="PhaseApi.IdOf"/>); bản nhân bản tra theo học viên
/// đích (<see cref="PhaseCloneApi.Clones"/>) — nguồn và bản cùng tên phase.
/// </summary>
[Binding]
public sealed class PhaseCloneMenuSteps(PhaseApi phases, MenuApi menus, FoodApi foods, PhaseCloneApi clones)
{
    private const string Q = @"""([^""]*)""";
    private const string Amount = @"([\d,]+) (" + MenuText.UnitPattern + ")";

    /// <summary>Nhãn nhóm thực phẩm bổ sung trong living doc ↔ mã API (như PhaseSupplementSteps — F05b).</summary>
    private static readonly IReadOnlyDictionary<string, string> SupplementGroups = new Dictionary<string, string>
    {
        ["Pre-workout"] = "PreWorkout", ["Post-workout"] = "PostWorkout", ["Vitamin"] = "Vitamin", ["Vi chất"] = "Micronutrient",
    };

    /// <summary>Bản nhân bản đọc ngay trước khi xoá phase nguồn (BR-028) — theo học viên đích.</summary>
    private readonly Dictionary<string, PhaseDetailDto> _beforeSourceDeleted = new();

    private static string TargetOf(PhaseCloneApi clones) =>
        Assert.Single(clones.Clones.Keys); // các scenario dùng câu không nêu học viên đích chỉ nhân bản cho một học viên

    private async Task<MealItemCommand> ItemAsync(string food, string quantity, string unit) =>
        await menus.ItemAsync(food, FoodApi.Number(quantity), unit);

    private static string Shape(MenuDto? menu) => menu is null ? "null" : JsonSerializer.Serialize(menu.Meals.OrderBy(m => m.Position)
        .Select(m => new
        {
            m.Position, m.Name, m.StartTime, m.EndTime, m.Totals,
            Items = m.Items.OrderBy(i => i.Position).Select(i => new { i.Position, i.FoodId, i.Name, i.Group, i.Unit, i.Quantity, i.Per, i.Amounts }),
        }));

    // ---------- Given ----------

    // @BR-f05c-nhan-ban-phase-020: bữa thứ nhất có tên + giờ + 2 món; các bữa còn lại "Bữa 2" … "Bữa N"
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với thực đơn (\d+) bữa, trong đó " + Q + @" ăn từ (\d\d:\d\d) đến (\d\d:\d\d) gồm " + Q + " " + Amount + " rồi " + Q + " " + Amount + "$")]
    public async Task DraftWithMenu(string student, string phase, int count, string meal, string start, string end,
        string food1, string quantity1, string unit1, string food2, string quantity2, string unit2)
    {
        var first = MenuApi.NewMeal(meal, start, end, await ItemAsync(food1, quantity1, unit1), await ItemAsync(food2, quantity2, unit2));
        await menus.CreateDraftAsync(student, phase, [first, .. Enumerable.Range(2, count - 1).Select(i => MenuApi.NewMeal($"Bữa {i}"))]);
    }

    // @BR-f05c-nhan-ban-phase-021: thực phẩm tạo với Protein của câu, phần số liệu còn lại theo MenuApi.Defaults
    [Given("^học viên " + Q + " có phase nháp " + Q + " với món " + Q + " " + Amount + @" tính theo Protein ([\d,]+)$")]
    public async Task DraftWithProtein(string student, string phase, string food, string quantity, string unit, string protein)
    {
        var group = MenuApi.Defaults.TryGetValue(food, out var d) ? d.Group : "Khác";
        var id = await menus.EnsureFoodAsync(food, group, unit, protein: FoodApi.Number(protein));
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal("Bữa trưa", null, null, MenuApi.NewItem(id, FoodApi.Number(quantity))));
    }

    // @BR-f05c-nhan-ban-phase-021
    [Given(@"^sau đó coach đã sửa Protein của " + Q + @" trong thư viện thành ([\d,]+)$")]
    public async Task EditProtein(string food, string protein) =>
        Assert.Equal(HttpStatusCode.OK, (await foods.TryUpdateAsync(food, c => c with { Protein = FoodApi.Number(protein) })).StatusCode);

    // @BR-f05c-nhan-ban-phase-021
    [Given("^thực phẩm " + Q + " đang ẩn trong thư viện$")]
    public Task FoodHidden(string food) => foods.HideAsync(food);

    // @BR-f05c-nhan-ban-phase-022 @BR-f05c-nhan-ban-phase-023: Bữa sáng 07:00–08:00 (Trứng gà 2 quả, Hạnh nhân 20 gram),
    // Bữa trưa (Ức gà 200 gram, Cơm trắng 250 gram), rồi chốt làm thực đơn gốc
    [Given("^học viên " + Q + " có phase nháp " + Q + " đã chốt thực đơn gốc$")]
    public async Task DraftPinned(string student, string phase)
    {
        await menus.CreateDraftAsync(student, phase,
            MenuApi.NewMeal("Bữa sáng", "07:00", "08:00", await ItemAsync("Trứng gà", "2", "quả"), await ItemAsync("Hạnh nhân", "20", "gram")),
            MenuApi.NewMeal("Bữa trưa", null, null, await ItemAsync("Ức gà", "200", "gram"), await ItemAsync("Cơm trắng", "250", "gram")));
        await menus.PinAsync(phase);
    }

    // @BR-f05c-nhan-ban-phase-023: đổi thực phẩm giữ Id + lineage của món (như web), bỏ món khỏi bữa giữ các món khác
    [Given("^sau khi chốt, coach đã đổi " + Q + " sang " + Q + " và bỏ " + Q + " khỏi " + Q + "$")]
    public async Task SwapAndDrop(string from, string to, string dropped, string meal)
    {
        var (fromId, droppedId) = (foods.IdOf(from), foods.IdOf(dropped));
        var toId = await menus.EnsureFoodAsync(to, "gram");
        await menus.SaveMenuAsync(phases.Phase, meals => meals.Select(m => m with
        {
            Items = m.Items!
                .Where(i => !(m.Name == meal && i!.FoodId == droppedId))
                .Select(i => i!.FoodId == fromId ? i! with { FoodId = toId } : i)
                .ToList(),
        }).ToList());
    }

    // @BR-f05c-nhan-ban-phase-024
    [Given("^học viên " + Q + " có phase nháp " + Q + " với thực phẩm bổ sung " + Q + " liều " + Q + " nhóm " + Q + " dùng " + Q + ", rồi " + Q + " nhóm " + Q + "$")]
    public async Task DraftWithSupplements(string student, string phase, string name1, string dose1, string group1, string timing1,
        string name2, string group2)
    {
        await menus.CreateDraftAsync(student, phase);
        await menus.SaveSupplementsAsync(phase,
        [
            new SupplementCommand(name1, dose1, SupplementGroups[group1], timing1),
            new SupplementCommand(name2, null, SupplementGroups[group2], null),
        ]);
    }

    // @BR-f05c-nhan-ban-phase-025
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với chỉ tiêu bước ([\d.]+–[\d.]+), ngủ từ (\d+) giờ, cân nặng " + Q + " và chỉ số check-in " + Q + ", " + Q + "$")]
    public async Task DraftWithTargets(string student, string phase, string steps, string sleep, string weight, string metric1, string metric2)
    {
        await menus.CreateDraftAsync(student, phase);
        var response = await phases.TrySaveAsync(phase, c => c with
        {
            Targets = new TargetsCommand(TargetText.Parse("bước", steps), TargetText.Parse("ngủ", $"từ {sleep}"), null, null, weight),
            CheckInMetrics = [TargetText.Metrics[metric1], TargetText.Metrics[metric2]],
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05c-nhan-ban-phase-025
    [Given("^học viên " + Q + " có phase nháp " + Q + " không chọn chỉ số check-in nào$")]
    public async Task DraftWithoutMetrics(string student, string phase)
    {
        await menus.CreateDraftAsync(student, phase);
        var response = await phases.TrySaveAsync(phase, c => c with { CheckInMetrics = [] });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05c-nhan-ban-phase-028: món trong "Bữa trưa"
    [Given("^học viên " + Q + " có phase nháp " + Q + " với món " + Q + " " + Amount + "$")]
    public async Task DraftWithItem(string student, string phase, string food, string quantity, string unit) =>
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal("Bữa trưa", null, null, await ItemAsync(food, quantity, unit)));

    // @BR-f05c-nhan-ban-phase-030: xoá nguồn (Assert 204), rồi lưu bản nhân bản không còn món đó (thực đơn gốc của bản giữ nguyên)
    [Given("^coach đã xoá phase " + Q + " của học viên " + Q + " và bỏ món " + Q + " khỏi thực đơn của bản nhân bản$")]
    public async Task DeleteSourceAndDropFromClone(string phase, string owner, string food)
    {
        await clones.DeleteSourceAsync(phase);
        var target = TargetOf(clones);
        var clone = await clones.CloneOfAsync(target);
        var foodId = foods.IdOf(food);
        var meals = MenuApi.ToCommands(clone.Menu)
            .Select(m => (MealCommand?)(m with { Items = m.Items!.Where(i => i!.FoodId != foodId).ToList() }))
            .ToList();
        var response = await clones.TrySaveCloneAsync(target, c => c with { Meals = meals });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var saved = await clones.CloneOfAsync(target);
        Assert.Contains(saved.OriginalMenu!.Meals.SelectMany(m => m.Items), i => i.FoodId == foodId);
    }

    // ---------- When ----------

    // @BR-f05c-nhan-ban-phase-028: đổi thực phẩm của món trong phase nguồn (phase duy nhất của học viên nguồn), giữ Id + lineage
    [When("^coach đổi món " + Q + " trong phase của học viên " + Q + " sang " + Q + "$")]
    public async Task SwapInSource(string from, string owner, string to)
    {
        var source = Assert.Single(await phases.ListAsync(owner)).Name;
        var (fromId, toId) = (foods.IdOf(from), await menus.EnsureFoodAsync(to, "gram"));
        await menus.SaveMenuAsync(source, meals => meals
            .Select(m => m with { Items = m.Items!.Select(i => i!.FoodId == fromId ? i! with { FoodId = toId } : i).ToList() })
            .ToList());
    }

    // @BR-f05c-nhan-ban-phase-028: đọc mọi bản nhân bản ngay trước khi xoá nguồn (Then so lại với bản này)
    [When("^coach xoá phase " + Q + " của học viên " + Q + "$")]
    public async Task DeleteSource(string phase, string owner)
    {
        foreach (var target in clones.Clones.Keys)
            _beforeSourceDeleted[target] = await clones.CloneOfAsync(target);
        await clones.DeleteSourceAsync(phase);
    }

    // ---------- Then ----------

    // @BR-f05c-nhan-ban-phase-020: cùng số bữa, cùng thứ tự tên bữa như nguồn; bữa nêu tên có đúng giờ ăn và 2 món theo thứ tự
    [Then("^thực đơn phase nháp của học viên " + Q + @" có (\d+) bữa theo cùng thứ tự, trong đó " + Q + @" ăn từ (\d\d:\d\d) đến (\d\d:\d\d) gồm " + Q + " " + Amount + " rồi " + Q + " " + Amount + "$")]
    public async Task CloneMenuIs(string target, int count, string meal, string start, string end,
        string food1, string quantity1, string unit1, string food2, string quantity2, string unit2)
    {
        var clone = await clones.CloneOfAsync(target);
        var source = await phases.GetAsync(phases.Phase);
        Assert.Equal(count, clone.Menu.Meals.Count);
        Assert.Equal(source.Menu.Meals.OrderBy(m => m.Position).Select(m => m.Name), clone.Menu.Meals.OrderBy(m => m.Position).Select(m => m.Name));
        var named = clone.Menu.Meals.Single(m => m.Name == meal);
        Assert.Equal((start, end), (named.StartTime, named.EndTime));
        Assert.Equal(
            new[] { (foods.IdOf(food1), FoodApi.Number(quantity1), FoodApi.Units[unit1]), (foods.IdOf(food2), FoodApi.Number(quantity2), FoodApi.Units[unit2]) },
            named.Items.OrderBy(i => i.Position).Select(i => (i.FoodId, i.Quantity, i.Unit)));
        Assert.Equal(Shape(source.Menu), Shape(clone.Menu));
    }

    // @BR-f05c-nhan-ban-phase-020
    [Then("^thực đơn phase nháp của học viên " + Q + " chưa có bữa nào$")]
    public async Task CloneMenuEmpty(string target) => Assert.Empty((await clones.CloneOfAsync(target)).Menu.Meals);

    // @BR-f05c-nhan-ban-phase-021: bản chụp cũ (Per.Protein), không phải số liệu thư viện hiện tại
    [Then("^món " + Q + " trong phase nháp của học viên " + Q + @" tính theo Protein ([\d,]+)$")]
    public async Task CloneItemProtein(string food, string target, string protein)
    {
        var item = (await clones.CloneOfAsync(target)).Menu.Meals.SelectMany(m => m.Items).Single(i => i.FoodId == foods.IdOf(food));
        Assert.Equal(FoodApi.Number(protein), item.Per!.Protein);
        Assert.NotEqual(item.Per.Protein, (await foods.GetAsync(food)).Protein); // thư viện đã sửa sang số khác
    }

    // @BR-f05c-nhan-ban-phase-021
    [Then("^tổng kcal, Carb, Fat, Protein của ngày bằng đúng của phase nguồn$")]
    public async Task CloneTotalsEqualSource() =>
        Assert.Equal((await phases.GetAsync(phases.Phase)).Menu.Totals, (await clones.CloneOfAsync(TargetOf(clones))).Menu.Totals);

    // @BR-f05c-nhan-ban-phase-021: thực phẩm đang ẩn vẫn có trong bản nhân bản (không bị từ chối như món mới)
    [Then("^bữa " + Q + " của phase nháp của học viên " + Q + " có món " + Q + " " + Amount + "$")]
    public async Task CloneMealHasItem(string meal, string target, string food, string quantity, string unit)
    {
        var items = (await clones.CloneMealAsync(target, meal)).Items;
        Assert.Contains(items, i => i.FoodId == foods.IdOf(food) && i.Quantity == FoodApi.Number(quantity) && i.Unit == FoodApi.Units[unit]);
    }

    // @BR-f05c-nhan-ban-phase-022: so thực đơn gốc sau khi bỏ Id (bữa, giờ ăn, món, lượng, thứ tự, bản chụp)
    [Then("^thực đơn gốc của phase nháp của học viên " + Q + " giống hệt thực đơn gốc của phase " + Q + " của học viên " + Q + "$")]
    public async Task CloneOriginalEqualsSource(string target, string phase, string owner)
    {
        var source = await phases.GetAsync(phase);
        Assert.Contains(await phases.ListAsync(owner), p => p.Id == source.Id); // nguồn đúng là phase của học viên này
        var clone = await clones.CloneOfAsync(target);
        Assert.NotNull(source.OriginalMenu);
        Assert.Equal(Shape(source.OriginalMenu), Shape(clone.OriginalMenu));
        Assert.Equal(source.OriginalMenu.Totals, clone.OriginalMenu!.Totals);
    }

    // @BR-f05c-nhan-ban-phase-022
    [Then("^phase nháp của học viên " + Q + " chưa có thực đơn gốc$")]
    public async Task CloneHasNoOriginal(string target) => Assert.Null((await clones.CloneOfAsync(target)).OriginalMenu);

    // @BR-f05c-nhan-ban-phase-023: đúng một món và một bữa khác gốc, và cờ theo vị trí bằng nguồn
    [Then("^trong phase nháp của học viên " + Q + " chỉ món " + Q + " và bữa " + Q + " được đánh dấu khác gốc$")]
    public async Task CloneDiffFlags(string target, string food, string meal)
    {
        var clone = await clones.CloneOfAsync(target);
        var source = await phases.GetAsync(phases.Phase);
        Assert.Equal(new[] { foods.IdOf(food) },
            clone.Menu.Meals.SelectMany(m => m.Items).Where(i => i.DiffersFromOriginal).Select(i => i.FoodId));
        Assert.Equal(new[] { meal }, clone.Menu.Meals.Where(m => m.DiffersFromOriginal).Select(m => m.Name));

        static IEnumerable<string> Flags(PhaseDetailDto p) => p.Menu.Meals.OrderBy(m => m.Position).Select(m =>
            $"{m.Position}:{m.DiffersFromOriginal}:" + string.Join(",", m.Items.OrderBy(i => i.Position).Select(i => i.DiffersFromOriginal)));
        Assert.Equal(Flags(source), Flags(clone));
    }

    // @BR-f05c-nhan-ban-phase-024
    [Then("^phase nháp của học viên " + Q + " có thực phẩm bổ sung " + Q + " liều " + Q + " nhóm " + Q + " dùng " + Q + ", rồi " + Q + " nhóm " + Q + "$")]
    public async Task CloneSupplements(string target, string name1, string dose1, string group1, string timing1, string name2, string group2)
    {
        var supplements = (await clones.CloneOfAsync(target)).Supplements;
        Assert.Equal(
            new[] { (1, name1, (string?)dose1, SupplementGroups[group1], (string?)timing1), (2, name2, null, SupplementGroups[group2], null) },
            supplements.OrderBy(s => s.Position).Select(s => (s.Position, s.Name, s.Dose, s.Group, s.Timing)));
    }

    // @BR-f05c-nhan-ban-phase-025
    [Then("^phase nháp của học viên " + Q + @" có chỉ tiêu bước ([\d.]+–[\d.]+), ngủ từ (\d+) giờ, cân nặng " + Q + " và chỉ số check-in " + Q + ", " + Q + "$")]
    public async Task CloneTargets(string target, string steps, string sleep, string weight, string metric1, string metric2)
    {
        var clone = await clones.CloneOfAsync(target);
        Assert.Equal(TargetText.Expected("bước", steps), clone.Targets.Steps);
        Assert.Equal(TargetText.Expected("ngủ", $"từ {sleep}"), clone.Targets.Sleep);
        Assert.Null(clone.Targets.Water);
        Assert.Null(clone.Targets.Salt);
        Assert.Equal(weight, clone.Targets.Weight);
        Assert.Equal(new[] { TargetText.Metrics[metric1], TargetText.Metrics[metric2] }.Order(), clone.CheckInMetrics.Select(m => m.Code).Order());
    }

    // @BR-f05c-nhan-ban-phase-025: không nhận 4 chỉ số mặc định của phase mới
    [Then("^phase nháp của học viên " + Q + " không có chỉ số check-in nào$")]
    public async Task CloneNoMetrics(string target) => Assert.Empty((await clones.CloneOfAsync(target)).CheckInMetrics);

    // @BR-f05c-nhan-ban-phase-028
    [Then("^bản của học viên " + Q + " vẫn có món " + Q + " " + Amount + "$")]
    public async Task CloneStillHasItem(string target, string food, string quantity, string unit)
    {
        var items = (await clones.CloneOfAsync(target)).Menu.Meals.SelectMany(m => m.Items).ToList();
        Assert.Contains(items, i => i.FoodId == foods.IdOf(food) && i.Quantity == FoodApi.Number(quantity) && i.Unit == FoodApi.Units[unit]);
        Assert.DoesNotContain(items, i => i.Name != food); // món đã đổi ở nguồn không lan sang bản
    }

    // @BR-f05c-nhan-ban-phase-028: bản vẫn đọc được (200) và trọn nội dung như ngay trước khi xoá nguồn
    [Then("^học viên " + Q + " vẫn có phase nháp " + Q + " với đủ nội dung đã nhân bản$")]
    public async Task CloneIntactAfterSourceDeleted(string target, string phase)
    {
        var after = await clones.CloneOfAsync(target);
        Assert.Equal((phase, "Draft"), (after.Name, after.Status));
        Assert.Equal(JsonSerializer.Serialize(_beforeSourceDeleted[target]), JsonSerializer.Serialize(after));
        Assert.Equal(HttpStatusCode.NotFound, await phases.GetStatusAsync(phase)); // nguồn đã bị xoá thật
    }
}
