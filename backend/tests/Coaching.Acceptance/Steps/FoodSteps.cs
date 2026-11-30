using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodSteps(AcceptanceContext ctx, FoodApi foods)
{
    // @BR-f04-thu-vien-thuc-pham-002 (dùng lại ở BR-008, 009, 010, 014)
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task LibraryHas(string name, string group, string unit) => foods.CreateOkAsync(name, group, unit);

    // @BR-f04-thu-vien-thuc-pham-002 (dùng lại ở BR-008)
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" đang ẩn$")]
    public async Task LibraryHasHidden(string name, string group, string unit)
    {
        await foods.CreateOkAsync(name, group, unit);
        await foods.HideAsync(name);
    }

    // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task Add(string name, string group, string unit) => foods.TryCreateAsync(name, group, unit);

    // @BR-f04-thu-vien-thuc-pham-001
    [When(@"^coach thêm thực phẩm với tên chỉ có khoảng trắng nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task AddBlankName(string group, string unit) => foods.TryCreateAsync("   ", group, unit);

    // @BR-f04-thu-vien-thuc-pham-001
    [When(@"^coach thêm thực phẩm có tên dài (\d+) ký tự nhóm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public Task AddLongName(int length, string group, string unit) => foods.TryCreateAsync(new string('a', length), group, unit);

    // @BR-f04-thu-vien-thuc-pham-003
    [When(@"^coach thêm thực phẩm ""([^""]*)"" chưa chọn nhóm tính theo ""([^""]*)""$")]
    public Task AddWithoutGroup(string name, string unit) => foods.TryCreateAsync(name, null, unit);

    // @BR-f04-thu-vien-thuc-pham-004
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" chưa chọn đơn vị$")]
    public Task AddWithoutUnit(string name, string group) => foods.TryCreateAsync(name, group, null);

    // @BR-f04-thu-vien-thuc-pham-002
    [When(@"^coach đổi tên ""([^""]*)"" thành ""([^""]*)""$")]
    public Task Rename(string name, string newName) => foods.TryUpdateAsync(name, c => c with { Name = newName });

    // @BR-f04-thu-vien-thuc-pham-001
    [Then(@"^thư viện có thực phẩm ""([^""]*)""$")]
    public async Task LibraryContains(string name)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        Assert.Equal(name, (await foods.GetAsync(name)).Name);
    }

    // @BR-f04-thu-vien-thuc-pham-003
    [Then(@"^thư viện có thực phẩm ""([^""]*)"" thuộc nhóm ""([^""]*)""$")]
    public async Task HasGroup(string name, string group) =>
        Assert.Equal(FoodApi.Groups[group], (await foods.GetAsync(name)).Group);

    // @BR-f04-thu-vien-thuc-pham-004
    [Then(@"^thư viện có thực phẩm ""([^""]*)"" tính theo ""([^""]*)""$")]
    public async Task HasUnit(string name, string unit) =>
        Assert.Equal(FoodApi.Units[unit], (await foods.GetAsync(name)).Unit);

    // @BR-f04-thu-vien-thuc-pham-002
    [Then(@"^(?:thực phẩm không được thêm|thay đổi không được lưu) vì đã có thực phẩm cùng tên$")]
    public Task Duplicate() => foods.AssertErrorAsync(HttpStatusCode.Conflict, "food.duplicate");

    // @BR-f04-thu-vien-thuc-pham-002: lỗi trùng chỉ tới thực phẩm đang ẩn
    [Then(@"^coach được gợi ý bỏ ẩn thực phẩm ""([^""]*)""$")]
    public async Task SuggestedToUnhide(string name)
    {
        using var json = JsonDocument.Parse(await ctx.LastResponse!.Content.ReadAsStringAsync());
        Assert.Equal(foods.IdOf(name), json.RootElement.GetProperty("hiddenFoodId").GetGuid());
        Assert.True((await foods.GetAsync(name)).IsHidden);
    }

    // @BR-f04-thu-vien-thuc-pham-001 @BR-f04-thu-vien-thuc-pham-003 @BR-f04-thu-vien-thuc-pham-004
    [Then(@"^thực phẩm không được thêm vì thiếu (tên|nhóm macro|đơn vị tính)$")]
    public Task Missing(string what) => foods.AssertErrorAsync(HttpStatusCode.BadRequest, what switch
    {
        "tên" => "food.name_required",
        "nhóm macro" => "food.group_required",
        _ => "food.unit_required",
    });

    // @BR-f04-thu-vien-thuc-pham-001
    [Then(@"^thực phẩm không được thêm vì tên quá 100 ký tự$")]
    public Task NameTooLong() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.name_too_long");

    // @BR-f04-thu-vien-thuc-pham-002: lần đổi tên bị từ chối → giữ tên cũ
    [Then(@"^thư viện vẫn có thực phẩm ""([^""]*)""$")]
    public async Task StillHas(string name) => Assert.Equal(name, (await foods.GetAsync(name)).Name);
}
