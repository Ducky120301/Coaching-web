using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Foods.Commands;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

[Binding]
public sealed class FoodNutritionSteps(AcceptanceContext ctx, FoodApi foods)
{
    private const string N = @"(-?[\d,]+)";

    private readonly Dictionary<string, decimal[]> _entered = new();
    private string? _openedVersion;

    private static Func<SaveFoodCommand, SaveFoodCommand> With(string kcal, string carb, string fat, string protein) =>
        c => c with
        {
            Kcal = FoodApi.Number(kcal),
            Carb = FoodApi.Number(carb),
            Fat = FoodApi.Number(fat),
            Protein = FoodApi.Number(protein),
        };

    // @BR-f04-thu-vien-thuc-pham-005 @BR-f04-thu-vien-thuc-pham-006 @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-012
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" với " + N + " kcal, Carb " + N + ", Fat " + N + ", Protein " + N + "$")]
    public Task AddWithNutrition(string name, string group, string unit, string kcal, string carb, string fat, string protein)
    {
        _entered[name] = [FoodApi.Number(kcal), FoodApi.Number(carb), FoodApi.Number(fat), FoodApi.Number(protein)];
        return foods.TryCreateAsync(With(kcal, carb, fat, protein)(FoodApi.Command(name, group, unit)));
    }

    // @BR-f04-thu-vien-thuc-pham-007
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" không có số liệu dinh dưỡng$")]
    public Task AddWithoutNutrition(string name, string group, string unit) => foods.TryCreateAsync(name, group, unit);

    // @BR-f04-thu-vien-thuc-pham-007
    [When(@"^coach thêm thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" chỉ có " + N + " kcal, Carb " + N + ", Fat " + N + " và thiếu Protein$")]
    public Task AddWithoutProtein(string name, string group, string unit, string kcal, string carb, string fat) =>
        foods.TryCreateAsync(FoodApi.Command(name, group, unit) with
        {
            Kcal = FoodApi.Number(kcal),
            Carb = FoodApi.Number(carb),
            Fat = FoodApi.Number(fat),
        });

    // @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-014
    [Given(@"^thư viện có thực phẩm ""([^""]*)"" nhóm ""([^""]*)"" tính theo ""([^""]*)"" với " + N + " kcal, Carb " + N + ", Fat " + N + ", Protein " + N + "$")]
    public Task LibraryHasWithNutrition(string name, string group, string unit, string kcal, string carb, string fat, string protein) =>
        foods.CreateOkAsync(name, group, unit, With(kcal, carb, fat, protein));

    // @BR-f04-thu-vien-thuc-pham-002: sửa số liệu, giữ nguyên tên của chính thực phẩm đó
    [When(@"^coach sửa Protein của ""([^""]*)"" thành " + N + "$")]
    public Task UpdateProtein(string name, string protein) =>
        foods.TryUpdateAsync(name, c => c with { Protein = FoodApi.Number(protein) });

    // @BR-f04-thu-vien-thuc-pham-014: hai nơi cùng giữ version lúc mở
    [Given(@"^coach mở ""([^""]*)"" ở hai nơi$")]
    public async Task OpenTwice(string name) => _openedVersion = (await foods.GetAsync(name)).Version;

    // @BR-f04-thu-vien-thuc-pham-014
    [Given(@"^nơi thứ nhất đã lưu ""([^""]*)"" với " + N + " kcal$")]
    public async Task FirstPlaceSaved(string name, string kcal) =>
        Assert.Equal(HttpStatusCode.OK,
            (await foods.TryUpdateAsync(name, c => c with { Kcal = FoodApi.Number(kcal) }, _openedVersion)).StatusCode);

    // @BR-f04-thu-vien-thuc-pham-014: nơi thứ hai vẫn gửi version lúc mở (đã cũ)
    [When(@"^nơi thứ hai lưu ""([^""]*)"" với " + N + " kcal$")]
    public Task SecondPlaceSaves(string name, string kcal) =>
        foods.TryUpdateAsync(name, c => c with { Kcal = FoodApi.Number(kcal) }, _openedVersion);

    // @BR-f04-thu-vien-thuc-pham-005: số đã lưu đúng số nhập và hiểu theo cơ sở của đơn vị
    [Then(@"^""([^""]*)"" được ghi là số liệu trên (.+)$")]
    public async Task RecordedPer(string name, string basis)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(basis, FoodApi.BasisOf(food.Unit));
        Assert.Equal(_entered[name].Cast<decimal?>(), new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-006
    [Then(@"^""([^""]*)"" có " + N + " kcal, Carb " + N + ", Fat " + N + ", Protein " + N + "$")]
    public async Task HasNutrition(string name, string kcal, string carb, string fat, string protein)
    {
        var food = await foods.GetAsync(name);
        Assert.Equal(
            new decimal?[] { FoodApi.Number(kcal), FoodApi.Number(carb), FoodApi.Number(fat), FoodApi.Number(protein) },
            new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-012 @BR-f04-thu-vien-thuc-pham-014
    [Then(@"^""([^""]*)"" có " + N + " kcal$")]
    public async Task HasKcal(string name, string kcal) => Assert.Equal(FoodApi.Number(kcal), (await foods.GetAsync(name)).Kcal);

    // @BR-f04-thu-vien-thuc-pham-002
    [Then(@"^""([^""]*)"" có Protein " + N + "$")]
    public async Task HasProtein(string name, string protein)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(name, food.Name);
        Assert.Equal(FoodApi.Number(protein), food.Protein);
    }

    // @BR-f04-thu-vien-thuc-pham-006
    [Then(@"^thực phẩm không được thêm vì số liệu không được âm$")]
    public Task Negative() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.nutrition_negative");

    // @BR-f04-thu-vien-thuc-pham-006
    [Then(@"^thực phẩm không được thêm vì số liệu chỉ được tối đa 2 chữ số thập phân$")]
    public Task Precision() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.nutrition_precision");

    // @BR-f04-thu-vien-thuc-pham-007
    [Then(@"^thực phẩm không được thêm vì phải có đủ cả bốn số liệu hoặc không có số liệu nào$")]
    public Task Incomplete() => foods.AssertErrorAsync(HttpStatusCode.BadRequest, "food.nutrition_incomplete");

    // @BR-f04-thu-vien-thuc-pham-007
    [Then(@"^thư viện có ""([^""]*)"" là thực phẩm không tính macro$")]
    public async Task NoMacros(string name)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(new decimal?[] { null, null, null, null }, new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-007
    [Then(@"^thư viện có ""([^""]*)"" là thực phẩm có số liệu dinh dưỡng bằng 0$")]
    public async Task ZeroNutrition(string name)
    {
        Assert.Equal(HttpStatusCode.Created, ctx.LastResponse!.StatusCode);
        var food = await foods.GetAsync(name);
        Assert.Equal(new decimal?[] { 0m, 0m, 0m, 0m }, new[] { food.Kcal, food.Carb, food.Fat, food.Protein });
    }

    // @BR-f04-thu-vien-thuc-pham-014
    [Then(@"^thay đổi của nơi thứ hai bị từ chối vì thực phẩm vừa được sửa ở nơi khác$")]
    public Task SecondPlaceRejected() => foods.AssertErrorAsync(HttpStatusCode.Conflict, "food.version_conflict");
}
