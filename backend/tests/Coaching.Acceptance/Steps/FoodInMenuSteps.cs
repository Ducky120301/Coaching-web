using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F05b Task 7: lưu an toàn (phiên bản cũ, học viên tạm dừng) và thực phẩm đang có trong thực đơn / thực đơn gốc. Câu chung của F05a
/// ("coach mở phase … ở hai nơi", "… bị từ chối vì phase vừa được lưu ở nơi khác", "học viên đó đã kết thúc coaching",
/// "coach đã xoá phase …") và F04 ("thư viện không còn thực phẩm …") dùng lại, không bind lại.
/// </summary>
[Binding]
public sealed class FoodInMenuSteps(
    AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseSessionApi allPhases, MenuApi menu, FoodApi foods)
{
    private Guid? _newItemFood;

    // @BR-f05b-thuc-don-chi-tieu-047: nơi thứ nhất lưu từ bản lúc mở (version mới sau lần lưu này)
    [Given(@"^nơi thứ nhất đã lưu phase với chỉ tiêu bước ([\d.]+–[\d.]+)$")]
    public async Task FirstPlaceSavedSteps(string range) =>
        Assert.Equal(HttpStatusCode.OK, (await phases.TrySaveAsync(phases.Phase,
            c => c with { Targets = new TargetsCommand(TargetText.Parse("bước", range), null, null, null, null) },
            phases.Opened[0])).StatusCode);

    // @BR-f05b-thuc-don-chi-tieu-047: nơi thứ hai vẫn gửi version lúc mở (đã cũ) kèm một món mới
    [When(@"^nơi thứ hai lưu phase với một món mới thêm vào thực đơn$")]
    public async Task SecondPlaceAddsItem()
    {
        var foodId = await menu.EnsureFoodAsync("Trứng gà", "Đạm", "quả");
        _newItemFood = foodId;
        await phases.TrySaveAsync(phases.Phase, c => c with
        {
            Meals = [new MealCommand(null, null, "Bữa sáng", null, null, [new MealItemCommand(null, null, foodId, 2)])],
        }, phases.Opened[1]);
    }

    // @BR-f05b-thuc-don-chi-tieu-047: phase giữ chỉ tiêu của nơi thứ nhất, không có món của nơi thứ hai
    [Then(@"^phase ""([^""]*)"" có chỉ tiêu bước ([\d.]+–[\d.]+) và thực đơn không có món mới đó$")]
    public async Task StepsKeptWithoutNewItem(string phaseName, string range)
    {
        var phase = await phases.GetAsync(phaseName);
        Assert.Equal(TargetText.Expected("bước", range), phase.Targets.Steps);
        Assert.DoesNotContain(phase.Menu.Meals.SelectMany(m => m.Items), i => i.FoodId == _newItemFood);
    }

    // @BR-f05b-thuc-don-chi-tieu-048: học viên Tạm dừng vẫn được soạn (khác Đã kết thúc)
    [Given(@"^học viên đó đang tạm dừng coaching$")]
    public async Task ThatStudentPaused() =>
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(phases.Student, "Paused", "Đi công tác")).StatusCode);

    // @BR-f05b-thuc-don-chi-tieu-049: tiền đề — đúng một phase của scenario có thực phẩm (thực đơn hoặc gốc)
    [Given(@"^đó là phase duy nhất có ""([^""]*)""$")]
    public async Task OnlyPhaseWith(string food)
    {
        var id = foods.IdOf(food);
        Assert.Single(await allPhases.AllAsync(), p => InMenu(p.Menu, id) || InMenu(p.OriginalMenu, id));
    }

    // @BR-f05b-thuc-don-chi-tieu-049: tiền đề — đúng một thực đơn có thực phẩm và không thực đơn gốc nào có nó
    [Given(@"^đó là thực đơn duy nhất có ""([^""]*)""$")]
    public async Task OnlyMenuWith(string food)
    {
        var id = foods.IdOf(food);
        var all = await allPhases.AllAsync();
        Assert.Single(all, p => InMenu(p.Menu, id));
        Assert.DoesNotContain(all, p => InMenu(p.OriginalMenu, id));
    }

    // @BR-f05b-thuc-don-chi-tieu-049: lưu thực đơn đang có, bỏ mọi món của thực phẩm khỏi bữa đó
    [Given(@"^coach đã lưu phase với món ""([^""]*)"" bị bỏ khỏi bữa ""([^""]*)""$")]
    public async Task SavedWithoutItem(string food, string meal)
    {
        var id = foods.IdOf(food);
        await menu.SaveMenuAsync(phases.Phase, meals => meals
            .Select(m => m.Name == meal ? m with { Items = m.Items!.Where(i => i is not null && i.FoodId != id).ToList() } : m)
            .ToList());
        Assert.DoesNotContain((await menu.MealAsync(phases.Phase, meal)).Items, i => i.FoodId == id);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: chụp thực phẩm trước khi xoá (câu F04 "thư viện không còn thực phẩm …" đọc foods.Deleted)
    [When(@"^coach xoá thực phẩm ""([^""]*)"" khỏi thư viện$")]
    public async Task DeleteFromLibrary(string name)
    {
        foods.Deleted[name] = await foods.GetAsync(name);
        await foods.TryDeleteAsync(name);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: 409 food.in_use, thực phẩm vẫn còn trong thư viện
    [Then(@"^thực phẩm không bị xoá vì đang có trong thực đơn$")]
    public async Task NotDeleted()
    {
        await foods.AssertErrorAsync(HttpStatusCode.Conflict, "food.in_use");
        using var response = await foods.TryGetAsync(foods.Deleted.Values.Single().Id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: câu báo gợi ý ẩn thực phẩm (FoodErrors.InUse của F04)
    [Then(@"^coach được gợi ý ẩn thực phẩm đó$")]
    public async Task SuggestedToHide()
    {
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    private static bool InMenu(MenuDto? menu, Guid foodId) =>
        menu is not null && menu.Meals.Any(m => m.Items.Any(i => i.FoodId == foodId));
}
