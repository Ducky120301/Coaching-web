using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Foods;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodListSteps(AcceptanceContext ctx, FoodApi foods, LibrarySearch search)
{
    private IReadOnlyList<FoodListItemDto> _results = [];

    private string[] Names => _results.Select(r => r.Name).ToArray();

    // @BR-f04-thu-vien-thuc-pham-011: bảng | ten | nhom | don_vi |
    [Given(@"^thư viện có các thực phẩm:$")]
    public async Task HasMany(Table table)
    {
        foreach (var row in table.Rows)
            await foods.CreateOkAsync(row["ten"], row["nhom"], row["don_vi"]);
    }

    // @BR-f04-thu-vien-thuc-pham-010
    [When(@"^coach tìm thực phẩm với từ khoá ""([^""]*)""$")]
    public async Task Search(string keyword)
    {
        _results = await foods.ListAsync(q: keyword);
        search.LastNames = Names;
    }

    // @BR-f04-thu-vien-thuc-pham-011
    [When(@"^coach lọc nhóm ""([^""]*)"" với từ khoá ""([^""]*)""$")]
    public async Task FilterGroupAndKeyword(string group, string keyword) => _results = await foods.ListAsync(keyword, group);

    // @BR-f04-thu-vien-thuc-pham-011: đúng hai thực phẩm thoả đồng thời nhóm và từ khoá, không có thực phẩm nhóm khác
    [Then(@"^kết quả chỉ có ""([^""]*)"" và ""([^""]*)""$")]
    public void ResultsOnlyTwo(string first, string second) =>
        Assert.Equal(new[] { first, second }.Order(StringComparer.Ordinal), Names.Order(StringComparer.Ordinal));

    // @BR-f04-thu-vien-thuc-pham-008: danh sách mặc định (không gồm thực phẩm đã ẩn); lệnh ẩn/bỏ ẩn trước đó phải thành công
    [Then(@"^danh sách thực phẩm mặc định (có|không có) ""([^""]*)""$")]
    public async Task DefaultList(string presence, string name)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var names = (await foods.ListAsync()).Select(r => r.Name).ToArray();
        if (presence == "có")
            Assert.Contains(name, names);
        else
            Assert.DoesNotContain(name, names);
    }

    // @BR-f04-thu-vien-thuc-pham-008
    [Then(@"^danh sách thực phẩm đã ẩn có ""([^""]*)""$")]
    public async Task HiddenListHas(string name) =>
        Assert.Contains(await foods.ListAsync(hidden: true), r => r.Name == name && r.IsHidden);
}
