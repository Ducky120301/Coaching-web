using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Thực đơn của phase nháp (F05b) dựng trên <see cref="PhaseApi"/> (tìm phase theo tên, PUT — lưu ghi ctx.LastResponse) và
/// <see cref="FoodApi"/> (thư viện thực phẩm của scenario). Đọc KHÔNG ghi đè ctx.LastResponse.
/// </summary>
public sealed class MenuApi(StudentApi students, PhaseApi phases, FoodApi foods)
{
    /// <summary>
    /// Thực phẩm mặc định khi scenario nhắc tên mà không tạo trước: (nhóm, đơn vị, kcal, Carb, Fat, Protein trên 100g / 1 đơn vị);
    /// số liệu null = không tính macro. Ức gà/Cá trắng theo ví dụ của spec (Protein 23 / 20).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, (string Group, string Unit, decimal? Kcal, decimal? Carb, decimal? Fat, decimal? Protein)>
        Defaults = new Dictionary<string, (string, string, decimal?, decimal?, decimal?, decimal?)>
        {
            ["Ức gà"] = ("Đạm", "gram", 165m, 0m, 3.6m, 23m),
            ["Cá trắng"] = ("Đạm", "gram", 90m, 0m, 1.5m, 20m),
            ["Tôm"] = ("Đạm", "gram", 85m, 0m, 0.5m, 20.1m),
            ["Trứng gà"] = ("Đạm", "quả", 72m, 0.4m, 4.8m, 6.3m),
            ["Whey"] = ("Đạm", "scoop", 92m, 0m, 0m, 23m),
            ["Cơm trắng"] = ("Tinh bột", "gram", 130m, 28.2m, 0.3m, 2.7m),
            ["Yến mạch"] = ("Tinh bột", "gram", 389m, 66.3m, 6.9m, 16.9m),
            ["Khoai lang"] = ("Tinh bột", "gram", 86m, 20.1m, 0.1m, 1.6m),
            ["Hạnh nhân"] = ("Chất béo", "gram", 579m, 21.6m, 49.9m, 21.2m),
            ["Bơ đậu phộng"] = ("Chất béo", "muỗng", 94m, 3.2m, 8m, 4m),
            ["Dứa"] = ("Trái cây", "gram", 50m, 13.1m, 0.1m, 0.5m),
            ["Táo"] = ("Trái cây", "gram", 52m, 13.8m, 0.2m, 0.3m),
            ["Muối hồng"] = ("Khác", "gram", null, null, null, null),
        };

    /// <summary>Bữa mới (không Id); giờ "HH:mm" hoặc null.</summary>
    public static MealCommand NewMeal(string name, string? start = null, string? end = null, params MealItemCommand[] items) =>
        new(null, null, name, start, end, items);

    public static MealItemCommand NewItem(Guid foodId, decimal quantity) => new(null, null, foodId, quantity);

    /// <summary>"Bữa 1" … "Bữa N".</summary>
    public static IReadOnlyList<MealCommand> Meals(int count) =>
        Enumerable.Range(1, count).Select(i => NewMeal($"Bữa {i}")).ToList();

    /// <summary>Thực đơn đang có thành lệnh: giữ Id bữa/món, lineage, giờ, lượng (món cũ giữ bản chụp — BR-f05b-thuc-don-chi-tieu-010).</summary>
    public static IReadOnlyList<MealCommand> ToCommands(MenuDto menu) => menu.Meals
        .OrderBy(m => m.Position)
        .Select(m => new MealCommand(m.Id, m.OriginalMealId, m.Name, m.StartTime, m.EndTime,
            m.Items.OrderBy(i => i.Position).Select(i => (MealItemCommand?)new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)).ToList()))
        .ToList();

    /// <summary>PUT phase <paramref name="phaseName"/> với thực đơn = <paramref name="change"/>(thực đơn hiện tại). Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> TrySaveMenuAsync(string phaseName,
        Func<IReadOnlyList<MealCommand>, IReadOnlyList<MealCommand>> change, bool pin = false)
    {
        var opened = await phases.GetAsync(phaseName);
        var meals = change(ToCommands(opened.Menu));
        // @BR-f05b-thuc-don-chi-tieu-023: pin = chốt thực đơn của lần lưu này làm thực đơn gốc
        return await phases.TrySaveAsync(phaseName, c => c with { Meals = meals, PinOriginalMenu = pin ? true : null }, opened);
    }

    /// <summary>@BR-f05b-thuc-don-chi-tieu-023: lưu thực đơn hiện tại (giữ nguyên) kèm pinOriginalMenu = true.</summary>
    public Task<PhaseDetailDto> PinAsync(string phaseName) => SaveMenuAsync(phaseName, meals => meals, pin: true);

    public async Task<PhaseDetailDto> SaveMenuAsync(string phaseName,
        Func<IReadOnlyList<MealCommand>, IReadOnlyList<MealCommand>> change, bool pin = false)
    {
        var response = await TrySaveMenuAsync(phaseName, change, pin);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>Lưu thực đơn hiện tại + <paramref name="meal"/> ở cuối. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TryAppendMealAsync(string phaseName, MealCommand meal) =>
        TrySaveMenuAsync(phaseName, meals => [.. meals, meal]);

    /// <summary>Học viên (tạo nếu chưa có) + phase nháp mới, lưu kèm <paramref name="meals"/> nếu có.</summary>
    public async Task<PhaseDetailDto> CreateDraftAsync(string student, string phaseName, params MealCommand[] meals)
    {
        await students.EnsureAsync(student);
        var created = await phases.CreateOkAsync(student, PhaseApi.Command(phaseName));
        return meals.Length == 0 ? created : await SaveMenuAsync(phaseName, _ => meals);
    }

    public async Task<MealDto> MealAsync(string phaseName, string mealName) =>
        (await phases.GetAsync(phaseName)).Menu.Meals.Single(m => m.Name == mealName);

    /// <summary>
    /// Thực phẩm của scenario (tạo qua API nếu chưa có — FoodApi.Ids). Số liệu gửi một phần thì phần thiếu lấy từ
    /// <see cref="Defaults"/> (hoặc 0); không gửi số nào thì dùng số của <see cref="Defaults"/> (tên lạ → không tính macro).
    /// </summary>
    public async Task<Guid> EnsureFoodAsync(string name, string groupLabel, string unitLabel, decimal? kcal = null, decimal? carb = null,
        decimal? fat = null, decimal? protein = null, bool hidden = false)
    {
        if (foods.Ids.TryGetValue(name, out var id))
            return id;

        var preset = Defaults.TryGetValue(name, out var d) ? d : ("Khác", unitLabel, (decimal?)null, (decimal?)null, (decimal?)null, (decimal?)null);
        decimal?[] given = [kcal, carb, fat, protein];
        decimal?[] values = given.All(v => v is null)
            ? [preset.Item3, preset.Item4, preset.Item5, preset.Item6]
            : given.Zip(new decimal?[] { preset.Item3, preset.Item4, preset.Item5, preset.Item6 }, (g, p) => (decimal?)(g ?? p ?? 0m)).ToArray();

        var created = await foods.CreateOkAsync(name, groupLabel, unitLabel,
            c => c with { Kcal = values[0], Carb = values[1], Fat = values[2], Protein = values[3] });
        if (hidden)
            await foods.HideAsync(name);
        return created.Id;
    }

    /// <summary>Thực phẩm theo bảng <see cref="Defaults"/> (nhóm theo bảng, đơn vị theo step; tên lạ → nhóm Khác, không tính macro).</summary>
    public Task<Guid> EnsureFoodAsync(string name, string unitLabel) =>
        EnsureFoodAsync(name, Defaults.TryGetValue(name, out var d) ? d.Group : "Khác", unitLabel);

    /// <summary>Lượng mặc định khi living doc chỉ nêu tên món: đơn vị theo <see cref="Defaults"/>, 100 gram hoặc 1 đơn vị đếm.</summary>
    public static (decimal Quantity, string UnitLabel) DefaultAmount(string food) =>
        Defaults.TryGetValue(food, out var d) ? (d.Unit == "gram" ? 100m : 1m, d.Unit) : (100m, "gram");

    /// <summary>Món mới của thực phẩm <paramref name="food"/> (tạo trong thư viện nếu scenario chưa tạo).</summary>
    public async Task<MealItemCommand> ItemAsync(string food, decimal quantity, string unitLabel) =>
        NewItem(await EnsureFoodAsync(food, unitLabel), quantity);

    /// <summary>Lưu thực đơn hiện tại + <paramref name="item"/> ở cuối bữa <paramref name="mealName"/>. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TryAddItemAsync(string phaseName, string mealName, MealItemCommand item) =>
        TrySaveMenuAsync(phaseName, meals => meals
            .Select(m => m.Name == mealName ? m with { Items = (m.Items ?? []).Append(item).ToList() } : m)
            .ToList());

    /// <summary>
    /// Lưu thực đơn hiện tại, món của bữa <paramref name="mealName"/> = <paramref name="edit"/>(các cặp (món đọc được, lệnh giữ món))
    /// theo Position. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> TryEditMealAsync(string phaseName, string mealName,
        Func<IReadOnlyList<(MealItemDto Item, MealItemCommand Command)>, IEnumerable<MealItemCommand>> edit)
    {
        var opened = await phases.GetAsync(phaseName);
        var meals = ToCommands(opened.Menu).Select(m =>
        {
            if (m.Name != mealName)
                return m;
            var rows = opened.Menu.Meals.Single(x => x.Id == m.Id).Items.OrderBy(i => i.Position)
                .Zip(m.Items!, (dto, cmd) => (Item: dto, Command: cmd!)).ToList();
            return m with { Items = edit(rows).Select(c => (MealItemCommand?)c).ToList() };
        }).ToList();
        return await phases.TrySaveAsync(phaseName, c => c with { Meals = meals }, opened);
    }

    /// <summary>@BR-f05b-thuc-don-chi-tieu-028…034: PUT phase với danh sách thực phẩm bổ sung thay trọn. Ghi ctx.LastResponse.</summary>
    public Task<HttpResponseMessage> TrySaveSupplementsAsync(string phaseName, IReadOnlyList<SupplementCommand> supplements) =>
        phases.TrySaveAsync(phaseName, c => c with { Supplements = supplements.Cast<SupplementCommand?>().ToList() });

    public async Task<PhaseDetailDto> SaveSupplementsAsync(string phaseName, IReadOnlyList<SupplementCommand> supplements)
    {
        var response = await TrySaveSupplementsAsync(phaseName, supplements);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>Bữa đầu tiên có món tên <paramref name="food"/>.</summary>
    public async Task<MealDto> MealWithItemAsync(string phaseName, string food) =>
        (await phases.GetAsync(phaseName)).Menu.Meals.OrderBy(m => m.Position).First(m => m.Items.Any(i => i.Name == food));
}
