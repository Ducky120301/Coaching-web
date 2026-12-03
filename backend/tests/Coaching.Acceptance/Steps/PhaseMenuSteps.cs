using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class PhaseMenuSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, MenuApi menus)
{
    private const string QuotedList = @"(""[^""]+""(?:, ""[^""]+"")*)";

    private void AssertSaved() => Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);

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
}
