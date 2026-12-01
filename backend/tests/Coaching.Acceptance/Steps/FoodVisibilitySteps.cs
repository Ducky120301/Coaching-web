using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodVisibilitySteps(AcceptanceContext ctx, FoodApi foods)
{
    private readonly Dictionary<string, FoodDetailDto> _deleted = new();

    // @BR-f04-thu-vien-thuc-pham-008
    [When(@"^coach ẩn thực phẩm ""([^""]*)""$")]
    public Task Hide(string name) => foods.TryHideAsync(name);

    // @BR-f04-thu-vien-thuc-pham-008
    [When(@"^coach bỏ ẩn thực phẩm ""([^""]*)""$")]
    public Task Unhide(string name) => foods.TryUnhideAsync(name);

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005: P1 chưa có thực đơn — NoFoodUsage
    [When(@"^coach xoá thực phẩm ""([^""]*)""$")]
    public async Task Delete(string name)
    {
        _deleted[name] = await foods.GetAsync(name);
        await foods.TryDeleteAsync(name);
    }

    // @BR-f04-thu-vien-thuc-pham-009: thực phẩm đã xoá (Id lúc xoá) không còn
    [Then(@"^thư viện không còn thực phẩm ""([^""]*)""$")]
    public async Task LibraryNoLongerHas(string name)
    {
        Assert.Equal(HttpStatusCode.NoContent, ctx.LastResponse!.StatusCode);
        using var response = await foods.TryGetAsync(_deleted[name].Id);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("food.not_found", await StudentApi.ErrorCodeAsync(response));
    }

    // @BR-f04-thu-vien-thuc-pham-009: thêm lại đúng tên đó (cùng nhóm, đơn vị) → tạo được
    [Then(@"^tên ""([^""]*)"" không còn bị trùng với thực phẩm nào trong thư viện$")]
    public async Task NameIsFreeAgain(string name)
    {
        var deleted = _deleted[name];
        var response = await foods.TryCreateAsync(new SaveFoodCommand(name, deleted.Group, deleted.Unit, null, null, null, null, null));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotEqual(deleted.Id, foods.IdOf(name));
    }
}
