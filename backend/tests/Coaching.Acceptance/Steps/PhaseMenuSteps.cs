using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class PhaseMenuSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, MenuApi menus, FoodApi foods)
{
    private const string QuotedList = @"(""[^""]+""(?:, ""[^""]+"")*)";

    private const string Q = @"""([^""]*)""";
    private const string Amount = @"([\d,]+) (" + MenuText.UnitPattern + ")";

    private void AssertSaved() => Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);

    private async Task<string?> TitleAsync()
    {
        using var json = System.Text.Json.JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }

    // @BR-f05b-thuc-don-chi-tieu-001: phase 4 tuần có buổi vào thứ Hai (ngày tập), các thứ khác là ngày nghỉ
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" dài (\d+) tuần, có cả ngày tập và ngày nghỉ$")]
    public async Task DraftWithTrainingAndRestDays(string student, string phase, int weeks)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, PhaseApi.Command(phase) with { Weeks = weeks });
        var response = await phases.TrySaveAsync(phase,
            c => c with { Sessions = [new SessionDraft(null, "Push A", "PUSH", null, null, null, 0, [])] });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-001
    [When(@"^coach soạn thực đơn (\d+) bữa cho phase đó$")]
    public Task ComposeMeals(int count) => menus.TrySaveMenuAsync(phases.Phase, _ => MenuApi.Meals(count));

    // @BR-f05b-thuc-don-chi-tieu-001: một danh sách bữa trên chính phase — không có thực đơn theo ngày/tuần hay ngày tập/nghỉ
    [Then(@"^phase ""([^""]*)"" có một thực đơn (\d+) bữa dùng chung cho mọi ngày tập và ngày nghỉ của (\d+) tuần$")]
    public async Task OneSharedMenu(string phase, int meals, int weeks)
    {
        AssertSaved();
        var read = await phases.GetAsync(phase);
        Assert.Equal(weeks, read.Weeks);
        Assert.InRange(read.Sessions.Count(s => s.Weekday is not null), 1, 6); // vừa có ngày tập vừa có ngày nghỉ
        Assert.Equal(Enumerable.Range(1, meals).Select(i => $"Bữa {i}"), read.Menu.Meals.Select(m => m.Name));
    }

    // @BR-f05b-thuc-don-chi-tieu-002 @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-007
    [When(@"^coach thêm bữa ""([^""]*)""(?: không có giờ ăn| chưa có món)? vào thực đơn của phase đó$")]
    public Task AddMeal(string name) => menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name));

    // @BR-f05b-thuc-don-chi-tieu-002
    [When(@"^coach thêm một bữa với tên chỉ có khoảng trắng vào thực đơn của phase đó$")]
    public Task AddBlankMeal() => menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal("   "));

    // @BR-f05b-thuc-don-chi-tieu-002
    [When(@"^coach thêm bữa có tên dài (\d+) ký tự vào thực đơn của phase đó$")]
    public Task AddLongMeal(int length) => menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(new string('a', length)));

    // @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
    [When(@"^coach thêm bữa ""([^""]*)"" ăn từ (\d\d:\d\d) đến (\d\d:\d\d) vào thực đơn của phase đó$")]
    public Task AddTimedMeal(string name, string start, string end) =>
        menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name, start, end));

    // @BR-f05b-thuc-don-chi-tieu-003
    [When(@"^coach thêm bữa ""([^""]*)"" ăn từ (\d\d:\d\d) mà không có giờ kết thúc vào thực đơn của phase đó$")]
    public Task AddMealWithStartOnly(string name, string start) =>
        menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name, start));

    // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ kết thúc → không lưu (OQ-08)
    [When(@"^coach thêm bữa ""([^""]*)"" ăn đến (\d\d:\d\d) mà không có giờ bắt đầu vào thực đơn của phase đó$")]
    public Task AddMealWithEndOnly(string name, string end) =>
        menus.TryAppendMealAsync(phases.Phase, MenuApi.NewMeal(name, start: null, end: end));

    // @BR-f05b-thuc-don-chi-tieu-002
    [Then(@"^thực đơn của phase ""([^""]*)"" có bữa ""([^""]*)""$")]
    public async Task MenuHasMeal(string phase, string meal)
    {
        AssertSaved();
        Assert.Contains((await phases.GetAsync(phase)).Menu.Meals, m => m.Name == meal);
    }

    // @BR-f05b-thuc-don-chi-tieu-003
    [Then(@"^thực đơn của phase ""([^""]*)"" có bữa ""([^""]*)"" không có giờ ăn$")]
    public async Task MenuHasMealWithoutTime(string phase, string meal)
    {
        AssertSaved();
        var found = await menus.MealAsync(phase, meal);
        Assert.Equal(((string?)null, (string?)null), (found.StartTime, found.EndTime));
    }

    // @BR-f05b-thuc-don-chi-tieu-003 @BR-f05b-thuc-don-chi-tieu-004
    [Then(@"^bữa ""([^""]*)"" của phase ""([^""]*)"" có giờ ăn (\d\d:\d\d)–(\d\d:\d\d)$")]
    public async Task MealHasTime(string meal, string phase, string start, string end)
    {
        AssertSaved();
        var found = await menus.MealAsync(phase, meal);
        Assert.Equal((start, end), (found.StartTime, found.EndTime));
    }

    // @BR-f05b-thuc-don-chi-tieu-003: chỉ có giờ bắt đầu vẫn lưu (OQ-08)
    [Then(@"^bữa ""([^""]*)"" của phase ""([^""]*)"" có giờ bắt đầu (\d\d:\d\d) và không có giờ kết thúc$")]
    public async Task MealHasStartOnly(string meal, string phase, string start)
    {
        AssertSaved();
        var found = await menus.MealAsync(phase, meal);
        Assert.Equal((start, (string?)null), (found.StartTime, found.EndTime));
    }

    // @BR-f05b-thuc-don-chi-tieu-002
    [Then("phase không được lưu vì thiếu tên bữa")]
    public Task NameMissing() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.name_required");

    // @BR-f05b-thuc-don-chi-tieu-002
    [Then("phase không được lưu vì tên bữa quá 100 ký tự")]
    public Task NameTooLong() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.name_too_long");

    // @BR-f05b-thuc-don-chi-tieu-003
    [Then("phase không được lưu vì bữa có giờ kết thúc thì phải có giờ bắt đầu")]
    public Task TimeIncomplete() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.time_incomplete");

    // @BR-f05b-thuc-don-chi-tieu-004
    [Then("phase không được lưu vì giờ bắt đầu của bữa sau giờ kết thúc")]
    public Task TimeReversed() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "meal.time_reversed");

    // @BR-f05b-thuc-don-chi-tieu-005
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với thực đơn gồm " + QuotedList + "$")]
    public Task DraftWithMeals(string student, string phase, string list) =>
        menus.CreateDraftAsync(student, phase, StepText.Quoted(list).Select(n => MenuApi.NewMeal(n)).ToArray());

    // @BR-f05b-thuc-don-chi-tieu-005: gửi lại các bữa hiện có (giữ Id) theo thứ tự mới
    [When(@"^coach lưu phase với ""([^""]*)"" đứng trước ""([^""]*)""$")]
    public Task MoveMealBefore(string moved, string before) => menus.TrySaveMenuAsync(phases.Phase, meals =>
    {
        var list = meals.ToList();
        var meal = list.Single(m => m.Name == moved);
        list.Remove(meal);
        list.Insert(list.FindIndex(m => m.Name == before), meal);
        return list;
    });

    // @BR-f05b-thuc-don-chi-tieu-005
    [Then(@"^khi mở lại phase, thực đơn có thứ tự (.+)$")]
    public async Task MenuOrderIs(string list)
    {
        AssertSaved();
        Assert.Equal(StepText.Quoted(list), (await phases.GetAsync(phases.Phase)).Menu.Meals.Select(m => m.Name));
    }

    // @BR-f05b-thuc-don-chi-tieu-007 @BR-f05b-thuc-don-chi-tieu-017 (dùng lại)
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" chưa có thực đơn$")]
    public Task DraftWithoutMenu(string student, string phase) => menus.CreateDraftAsync(student, phase);

    // @BR-f05b-thuc-don-chi-tieu-007: lưu nháp gửi thực đơn hiện tại (rỗng)
    [When("coach lưu phase đó")]
    public Task SavePhase() => menus.TrySaveMenuAsync(phases.Phase, meals => meals);

    // @BR-f05b-thuc-don-chi-tieu-007
    [Then(@"^phase ""([^""]*)"" được lưu với thực đơn chưa có bữa nào$")]
    public async Task SavedWithEmptyMenu(string phase)
    {
        AssertSaved();
        Assert.Empty((await phases.GetAsync(phase)).Menu.Meals);
    }

    // @BR-f05b-thuc-don-chi-tieu-007
    [Then(@"^phase ""([^""]*)"" được lưu với bữa ""([^""]*)"" chưa có món$")]
    public async Task SavedWithEmptyMeal(string phase, string meal)
    {
        AssertSaved();
        Assert.Empty((await menus.MealAsync(phase, meal)).Items);
    }

    // shared (Task 2–8): phase nháp có một bữa chưa có món
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với bữa ""([^""]*)""$")]
    public Task DraftWithMeal(string student, string phase, string meal) =>
        menus.CreateDraftAsync(student, phase, MenuApi.NewMeal(meal));

    // shared: phase nháp có N bữa "Bữa 1" … "Bữa N" chưa có món
    [Given(@"^học viên ""([^""]*)"" có phase nháp ""([^""]*)"" với thực đơn (\d+) bữa$")]
    public Task DraftWithMealCount(string student, string phase, int count) =>
        menus.CreateDraftAsync(student, phase, [.. MenuApi.Meals(count)]);

    // shared (BR-008, 009, 010, Task 3–8): phase nháp có một bữa với một món
    [Given("^học viên " + Q + " có phase nháp " + Q + " với món " + Q + " " + Amount + " trong bữa " + Q + "$")]
    public async Task DraftWithItem(string student, string phase, string food, string quantity, string unit, string meal) =>
        await menus.CreateDraftAsync(student, phase,
            MenuApi.NewMeal(meal, null, null, await menus.ItemAsync(food, FoodApi.Number(quantity), unit)));

    // @BR-f05b-thuc-don-chi-tieu-006: món theo thứ tự liệt kê, lượng mặc định
    [Given("^học viên " + Q + " có phase nháp " + Q + " với bữa " + Q + " gồm " + QuotedList + "$")]
    public async Task DraftWithItems(string student, string phase, string meal, string list)
    {
        var items = new List<MealItemCommand>();
        foreach (var food in StepText.Quoted(list))
        {
            var (quantity, unit) = MenuApi.DefaultAmount(food);
            items.Add(await menus.ItemAsync(food, quantity, unit));
        }
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal(meal, null, null, [.. items]));
    }

    // shared @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-009 @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012:
    // thực phẩm của scenario (kể cả đang ẩn) hoặc thực phẩm mặc định theo tên
    [When("^coach thêm " + Amount + " " + Q + " vào bữa " + Q + "$")]
    public async Task AddItem(string quantity, string unit, string food, string meal) =>
        await menus.TryAddItemAsync(phases.Phase, meal, await menus.ItemAsync(food, FoodApi.Number(quantity), unit));

    // @BR-f05b-thuc-don-chi-tieu-008: đổi món = giữ dòng (Id), đổi thực phẩm, giữ lượng
    [When("^coach đổi món " + Q + " sang " + Q + "$")]
    public async Task SwapFood(string from, string to)
    {
        var target = foods.Ids.TryGetValue(to, out var id) ? id : await menus.EnsureFoodAsync(to, MenuApi.DefaultAmount(to).UnitLabel);
        var meal = await menus.MealWithItemAsync(phases.Phase, from);
        var swapped = false;
        await menus.TryEditMealAsync(phases.Phase, meal.Name, rows => rows.Select(r =>
        {
            if (swapped || r.Item.Name != from)
                return r.Command;
            swapped = true;
            return r.Command with { FoodId = target };
        }));
    }

    // @BR-f05b-thuc-don-chi-tieu-006
    [When("^coach lưu phase với " + Q + " là món đầu tiên của " + Q + "$")]
    public Task MoveItemFirst(string food, string meal) => menus.TryEditMealAsync(phases.Phase, meal, rows =>
        rows.Where(r => r.Item.Name == food).Take(1).Concat(rows.Where(r => r.Item.Name != food)).Select(r => r.Command));

    // @BR-f05b-thuc-don-chi-tieu-006
    [Then("^khi mở lại phase, bữa " + Q + " có thứ tự (.+)$")]
    public async Task MealOrderIs(string meal, string list)
    {
        AssertSaved();
        Assert.Equal(StepText.Quoted(list), (await menus.MealAsync(phases.Phase, meal)).Items.Select(i => i.Name));
    }

    // shared @BR-f05b-thuc-don-chi-tieu-008 @BR-f05b-thuc-don-chi-tieu-010 @BR-f05b-thuc-don-chi-tieu-011 @BR-f05b-thuc-don-chi-tieu-012
    [Then("^bữa " + Q + " (?:vẫn )?có món " + Q + " " + Amount + "$")]
    public async Task MealHasItem(string meal, string food, string quantity, string unit)
    {
        AssertSaved();
        Assert.Contains((await menus.MealAsync(phases.Phase, meal)).Items, i =>
            i.Name == food && i.Quantity == FoodApi.Number(quantity) && i.Unit == FoodApi.Units[unit]);
    }

    // @BR-f05b-thuc-don-chi-tieu-009
    [Then("^bữa " + Q + " có hai món " + Q + @": ([\d,]+) gram và ([\d,]+) gram$")]
    public async Task MealHasTwoItems(string meal, string food, string first, string second)
    {
        AssertSaved();
        var quantities = (await menus.MealAsync(phases.Phase, meal)).Items.Where(i => i.Name == food).Select(i => i.Quantity);
        Assert.Equal(new[] { FoodApi.Number(first), FoodApi.Number(second) }, quantities);
    }

    // @BR-f05b-thuc-don-chi-tieu-008: 400 plan.food_unavailable; thực đơn không đổi
    [Then("^món không được (?:thêm|đổi) vì thực phẩm đang ẩn trong thư viện$")]
    public Task FoodUnavailable() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "plan.food_unavailable");

    // @BR-f05b-thuc-don-chi-tieu-010: số liệu thiếu lấy từ bảng mặc định của MenuApi
    [Given("^thư viện có thực phẩm " + Q + " nhóm " + Q + " tính theo " + Q + @" với (Protein|Carb|Fat) ([\d,]+)$")]
    public Task LibraryHasWithNutrient(string food, string group, string unit, string nutrient, string value)
    {
        var v = FoodApi.Number(value);
        return menus.EnsureFoodAsync(food, group, unit,
            carb: nutrient == "Carb" ? v : null, fat: nutrient == "Fat" ? v : null, protein: nutrient == "Protein" ? v : null);
    }

    // @BR-f05b-thuc-don-chi-tieu-010
    [When("^coach sửa thực phẩm " + Q + " trong thư viện thành tên " + Q + @" với Protein ([\d,]+)$")]
    public async Task EditFoodInLibrary(string food, string newName, string protein)
    {
        var response = await foods.TryUpdateAsync(food, c => c with { Name = newName, Protein = FoodApi.Number(protein) });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-010
    [When("^coach ẩn thực phẩm " + Q + " trong thư viện$")]
    public Task HideFoodInLibrary(string food) => foods.HideAsync(food);

    // @BR-f05b-thuc-don-chi-tieu-010: bản chụp giữ tên + số liệu lúc thêm
    [Then("^món trong bữa " + Q + " vẫn là " + Q + @" tính theo Protein ([\d,]+)$")]
    public async Task ItemKeepsSnapshot(string meal, string food, string protein)
    {
        AssertSaved();
        var item = Assert.Single((await menus.MealAsync(phases.Phase, meal)).Items);
        Assert.Equal((food, FoodApi.Number(protein)), (item.Name, item.Per!.Protein));
    }

    // @BR-f05b-thuc-don-chi-tieu-011
    [Then("phase không được lưu vì lượng tính theo gram phải là số nguyên lớn hơn 0")]
    public async Task GramQuantityInvalid()
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "menu.quantity_invalid");
        Assert.Equal("Lượng tính theo gram là số nguyên lớn hơn 0.", await TitleAsync());
    }

    // @BR-f05b-thuc-don-chi-tieu-012
    [Then("phase không được lưu vì lượng theo đơn vị đếm phải là bội số của 0,5 lớn hơn 0")]
    public async Task CountQuantityInvalid()
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "menu.quantity_invalid");
        Assert.EndsWith("là bội số của 0,5 lớn hơn 0.", await TitleAsync());
    }

    private Coaching.Application.Plans.PhaseDetailDto? _viewed;

    /// <summary>Món giả "Món N kcal": nhóm Khác, 100 kcal / 0 Carb / 0 Fat / 0 Protein trong 100g, lượng N gram → đúng N kcal.</summary>
    private async Task<MealItemCommand> KcalItemAsync(int kcal) =>
        MenuApi.NewItem(await menus.EnsureFoodAsync($"Món {kcal} kcal", "Khác", "gram", 100m, 0m, 0m, 0m), kcal);

    // @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014: nhóm theo bảng mặc định; số liệu khác lấy từ bảng đó
    [Given("^thư viện có thực phẩm " + Q + " tính theo " + Q + @" với (.+?) (?:trong 100g|mỗi (?:" + MenuText.UnitPattern + "))$")]
    public Task LibraryHasNutrientPerBasis(string food, string unit, string nutrient)
    {
        var (field, value) = MenuText.Nutrient(nutrient);
        var group = MenuApi.Defaults.TryGetValue(food, out var d) ? d.Group : "Khác";
        return menus.EnsureFoodAsync(food, group, unit,
            kcal: field == "Kcal" ? value : null, carb: field == "Carb" ? value : null,
            fat: field == "Fat" ? value : null, protein: field == "Protein" ? value : null);
    }

    // @BR-f05b-thuc-don-chi-tieu-013 @BR-f05b-thuc-don-chi-tieu-014: "Protein 46g", "325 kcal", "Protein 12,6g", "138 kcal"
    [Then("^món " + Q + " có (.+)$")]
    public async Task ItemHasAmount(string food, string amount)
    {
        AssertSaved();
        var (field, value) = MenuText.Nutrient(amount);
        var item = (await phases.GetAsync(phases.Phase)).Menu.Meals.SelectMany(m => m.Items).First(i => i.Name == food);
        Assert.Equal(value, MenuText.Pick(item.Amounts, field));
    }

    // @BR-f05b-thuc-don-chi-tieu-015
    [Given("^thư viện có thực phẩm " + Q + " nhóm " + Q + " tính theo " + Q + " không tính macro$")]
    public async Task LibraryHasNoMacroFood(string food, string group, string unit)
    {
        var created = await foods.CreateOkAsync(food, group, unit);
        Assert.Null(created.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-015 @BR-f05b-thuc-don-chi-tieu-016: bữa có một món đúng N kcal
    [Given("^học viên " + Q + " có phase nháp " + Q + " với bữa " + Q + @" có (?:tổng|một món) (\d+) kcal$")]
    public async Task DraftWithMealKcal(string student, string phase, string meal, int kcal) =>
        await menus.CreateDraftAsync(student, phase, MenuApi.NewMeal(meal, null, null, await KcalItemAsync(kcal)));

    // @BR-f05b-thuc-don-chi-tieu-016
    [Given("^học viên " + Q + " có phase nháp " + Q + " với bữa " + Q + @" gồm một món (\d+) kcal và một món (\d+) kcal$")]
    public async Task DraftWithTwoKcalItems(string student, string phase, string meal, int first, int second) =>
        await menus.CreateDraftAsync(student, phase,
            MenuApi.NewMeal(meal, null, null, await KcalItemAsync(first), await KcalItemAsync(second)));

    // @BR-f05b-thuc-don-chi-tieu-017: "Bữa 1" … "Bữa 3", mỗi bữa một món đúng số kcal
    [Given("^học viên " + Q + " có phase nháp " + Q + @" với ba bữa có tổng (\d+), (\d+) và (\d+) kcal$")]
    public async Task DraftWithThreeMeals(string student, string phase, int first, int second, int third)
    {
        var meals = new List<MealCommand>();
        foreach (var (kcal, i) in new[] { first, second, third }.Select((k, i) => (k, i)))
            meals.Add(MenuApi.NewMeal($"Bữa {i + 1}", null, null, await KcalItemAsync(kcal)));
        await menus.CreateDraftAsync(student, phase, [.. meals]);
    }

    // @BR-f05b-thuc-don-chi-tieu-016
    [When(@"^coach thêm một món (\d+) kcal vào bữa " + Q + "$")]
    public async Task AddKcalItem(int kcal, string meal) =>
        await menus.TryAddItemAsync(phases.Phase, meal, await KcalItemAsync(kcal));

    // @BR-f05b-thuc-don-chi-tieu-016
    [When(@"^coach bỏ món (\d+) kcal khỏi bữa " + Q + "$")]
    public Task RemoveKcalItem(int kcal, string meal) => menus.TryEditMealAsync(phases.Phase, meal,
        rows => rows.Where(r => r.Item.Name != $"Món {kcal} kcal").Select(r => r.Command));

    // @BR-f05b-thuc-don-chi-tieu-015 @BR-f05b-thuc-don-chi-tieu-016: tổng bữa đọc lại từ server (không sửa tay được)
    [Then("^bữa " + Q + @" (?:vẫn )?có tổng ([\d,]+) kcal$")]
    public async Task MealTotalIs(string meal, string kcal)
    {
        AssertSaved();
        Assert.Equal(FoodApi.Number(kcal), (await menus.MealAsync(phases.Phase, meal)).Totals.Kcal);
    }

    // @BR-f05b-thuc-don-chi-tieu-017
    [When("coach xem thực đơn của phase đó")]
    public async Task ViewMenu() => _viewed = await phases.GetAsync(phases.Phase);

    // @BR-f05b-thuc-don-chi-tieu-017
    [Then(@"^tổng ngày của thực đơn là ([\d,]+) kcal$")]
    public void DayTotalKcal(string kcal) => Assert.Equal(FoodApi.Number(kcal), _viewed!.Menu.Totals.Kcal);

    // @BR-f05b-thuc-don-chi-tieu-017
    [Then(@"^tổng ngày của thực đơn là ([\d,]+) kcal, Carb ([\d,]+), Fat ([\d,]+), Protein ([\d,]+)$")]
    public void DayTotalAll(string kcal, string carb, string fat, string protein) =>
        Assert.Equal(
            new Coaching.Application.Plans.MacroDto(FoodApi.Number(kcal), FoodApi.Number(carb), FoodApi.Number(fat), FoodApi.Number(protein)),
            _viewed!.Menu.Totals);
}
