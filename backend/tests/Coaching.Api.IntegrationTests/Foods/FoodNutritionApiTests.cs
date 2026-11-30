using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Foods;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodNutritionApiTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static decimal?[] Values(FoodDetailDto d) => [d.Kcal, d.Carb, d.Fat, d.Protein];

    // @BR-f04-thu-vien-thuc-pham-006 @BR-f04-thu-vien-thuc-pham-005 @ADR-f04-thu-vien-thuc-pham-004: số không âm giữ đúng
    // như nhập (21,13 không sai số) và là số trên cơ sở của đơn vị (gram: 100g; quả: 1 quả)
    [Fact]
    public async Task BR006_Nutrition_round_trips_exactly()
    {
        var admin = await factory.AdminClientAsync();

        var walnut = await FoodRequests.CreateAsync(admin, Name("Óc chó"), "Fat", "Gram",
            c => c with { Kcal = 654m, Carb = 0m, Fat = 65.2m, Protein = 21.13m });
        var egg = await FoodRequests.CreateAsync(admin, Name("Trứng gà (quả lớn ~50g)"), "Protein", "Piece",
            c => c with { Kcal = 72m, Carb = 0.4m, Fat = 4.8m, Protein = 6.3m });

        Assert.Equal(new decimal?[] { 654m, 0m, 65.2m, 21.13m }, Values(walnut));
        Assert.Equal(new decimal?[] { 654m, 0m, 65.2m, 21.13m }, Values(await FoodRequests.GetAsync(admin, walnut.Id)));
        Assert.Equal(("Piece", 72m), (egg.Unit, egg.Kcal!.Value));
    }

    // @BR-f04-thu-vien-thuc-pham-007: không có số liệu nào → không tính macro (null); cả 4 bằng 0 → có số liệu bằng 0
    [Fact]
    public async Task BR007_No_values_and_all_zero_are_different()
    {
        var admin = await factory.AdminClientAsync();

        var salt = await FoodRequests.CreateAsync(admin, Name("Muối hồng"), "Other", "Gram");
        var water = await FoodRequests.CreateAsync(admin, Name("Nước lọc"), "Other", "Gram",
            c => c with { Kcal = 0m, Carb = 0m, Fat = 0m, Protein = 0m });

        Assert.Equal(new decimal?[] { null, null, null, null }, Values(await FoodRequests.GetAsync(admin, salt.Id)));
        Assert.Equal(new decimal?[] { 0m, 0m, 0m, 0m }, Values(await FoodRequests.GetAsync(admin, water.Id)));
    }

    // @BR-f04-thu-vien-thuc-pham-007 @BR-f04-thu-vien-thuc-pham-006: lỗi số liệu → 400 kèm mã, không tạo
    [Fact]
    public async Task BR006_BR007_Invalid_nutrition_is_rejected()
    {
        var admin = await factory.AdminClientAsync();
        var command = FoodRequests.Command(Name("Ức gà (cân sống)")) with { Kcal = 120m, Carb = 0m, Fat = 2.6m, Protein = 22.5m };

        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Protein = null }),
            HttpStatusCode.BadRequest, "food.nutrition_incomplete");
        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Fat = -1m }),
            HttpStatusCode.BadRequest, "food.nutrition_negative");
        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Protein = 23.456m }),
            HttpStatusCode.BadRequest, "food.nutrition_precision");
        await FoodRequests.AssertProblemAsync(await admin.PostAsJsonAsync(FoodRequests.Url, command with { Kcal = 10_000_000m }),
            HttpStatusCode.BadRequest, "food.nutrition_too_large");

        // đúng lệnh hợp lệ vẫn tạo được → các lần trên không để lại bản ghi trùng tên
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(FoodRequests.Url, command)).StatusCode);
    }

    // @BR-f04-thu-vien-thuc-pham-006: số liệu không phải số ("abc") → 400 request.invalid (model binding)
    [Fact]
    public async Task BR006_Non_numeric_value_is_rejected()
    {
        var admin = await factory.AdminClientAsync();

        var response = await admin.PostAsJsonAsync(FoodRequests.Url,
            new { name = Name("Whey"), group = "Protein", unit = "Scoop", kcal = 92, carb = 0, fat = 0, protein = "abc" });

        await FoodRequests.AssertProblemAsync(response, HttpStatusCode.BadRequest, "request.invalid");
    }

    // @BR-f04-thu-vien-thuc-pham-012: kcal lưu đúng số coach nhập dù lệch 4C + 9F + 4P
    [Fact]
    public async Task BR012_Kcal_is_not_recomputed()
    {
        var admin = await factory.AdminClientAsync();

        var oil = await FoodRequests.CreateAsync(admin, Name("Dầu dừa (1 muỗng canh)"), "Fat", "Spoon",
            c => c with { Kcal = 121m, Carb = 0m, Fat = 13.5m, Protein = 0m });

        Assert.Equal(121m, (await FoodRequests.GetAsync(admin, oil.Id)).Kcal);
    }

    // @BR-f04-thu-vien-thuc-pham-002 @BR-f04-thu-vien-thuc-pham-007: PUT thay số liệu (giữ tên của chính nó); gửi cả 4 null →
    // thành không tính macro
    [Fact]
    public async Task BR007_Update_replaces_or_clears_nutrition()
    {
        var admin = await factory.AdminClientAsync();
        var chicken = await FoodRequests.CreateAsync(admin, Name("Ức gà (cân sống)"), "Protein", "Gram",
            c => c with { Kcal = 120m, Carb = 0m, Fat = 2.6m, Protein = 22.5m });

        var changed = await FoodRequests.UpdateAsync(admin, chicken, c => c with { Protein = 23m });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var saved = (await changed.Content.ReadFromJsonAsync<FoodDetailDto>())!;
        Assert.Equal(new decimal?[] { 120m, 0m, 2.6m, 23m }, Values(saved));

        var cleared = await FoodRequests.UpdateAsync(admin, saved, c => c with { Kcal = null, Carb = null, Fat = null, Protein = null });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Equal(new decimal?[] { null, null, null, null }, Values(await FoodRequests.GetAsync(admin, chicken.Id)));

        await FoodRequests.AssertProblemAsync(
            await FoodRequests.UpdateAsync(admin, await FoodRequests.GetAsync(admin, chicken.Id), c => c with { Kcal = 1m }),
            HttpStatusCode.BadRequest, "food.nutrition_incomplete");
    }
}
