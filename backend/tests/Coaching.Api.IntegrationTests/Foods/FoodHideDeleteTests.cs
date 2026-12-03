using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;
using Coaching.Application.Plans;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodHideDeleteTests(ApiFactory factory)
{
    private static string Name(string label) => FoodRequests.UniqueName(label);

    private static string Url(Guid id, string? action = null) =>
        action is null ? $"{FoodRequests.Url}/{id}" : $"{FoodRequests.Url}/{id}/{action}";

    // @BR-f04-thu-vien-thuc-pham-008: ẩn → đã ẩn; bỏ ẩn → hết ẩn; gọi lại không lỗi
    [Fact]
    public async Task BR008_Hide_and_unhide_through_the_api()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Táo"), "Fruit");

        var hidden = await admin.PostAsync(Url(food.Id, "hide"), null);
        Assert.Equal(HttpStatusCode.OK, hidden.StatusCode);
        Assert.True((await hidden.Content.ReadFromJsonAsync<FoodDetailDto>())!.IsHidden);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(Url(food.Id, "hide"), null)).StatusCode);
        Assert.True((await FoodRequests.GetAsync(admin, food.Id)).IsHidden);

        var shown = await admin.PostAsync(Url(food.Id, "unhide"), null);
        Assert.Equal(HttpStatusCode.OK, shown.StatusCode);
        Assert.False((await shown.Content.ReadFromJsonAsync<FoodDetailDto>())!.IsHidden);
        Assert.False((await FoodRequests.GetAsync(admin, food.Id)).IsHidden);
    }

    // @BR-f04-thu-vien-thuc-pham-009: thực phẩm chưa dùng xoá được; tên dùng lại được
    [Fact]
    public async Task BR009_Unused_food_is_deleted_and_its_name_can_be_reused()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Khế"), "Fruit");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(food.Id))).StatusCode);

        await FoodRequests.AssertProblemAsync(await admin.GetAsync(Url(food.Id)), HttpStatusCode.NotFound, "food.not_found");
        var again = await FoodRequests.CreateAsync(admin, food.Name, "Fruit");
        Assert.NotEqual(food.Id, again.Id);
    }

    // @BR-f04-thu-vien-thuc-pham-009 @ADR-f04-thu-vien-thuc-pham-005: thực phẩm đang dùng (bản giả trả true) → 409, vẫn còn, ẩn vẫn được
    [Fact]
    public async Task BR009_Food_in_use_cannot_be_deleted_only_hidden()
    {
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            services.RemoveAll<IFoodUsage>();
            services.AddScoped<IFoodUsage, AlwaysUsed>();
        }));
        var admin = await ExerciseRequests.AdminClientAsync(factory, host);
        var food = await FoodRequests.CreateAsync(admin, Name("Ức gà (cân sống)"));

        var response = await admin.DeleteAsync(Url(food.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using (var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            Assert.Equal("food.in_use", json.RootElement.GetProperty("code").GetString());
            Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
        }
        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(Url(food.Id, "hide"), null)).StatusCode);
    }

    // @ADR-f04-thu-vien-thuc-pham-005 @ADR-f05b-thuc-don-chi-tieu-012: F05b đăng ký lại IFoodUsage bằng truy vấn thực đơn (đăng ký sau
    // thắng NoFoodUsage); thực phẩm chưa vào thực đơn nào → "chưa được dùng"
    [Fact]
    public async Task ADR005_Registered_usage_is_the_menu_query()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IFoodUsage>();

        Assert.IsType<PhaseFoodUsage>(usage);
        Assert.False(await usage.IsUsedAsync(Guid.NewGuid()));
    }

    // NFR-f04-thu-vien-thuc-pham-002: thực phẩm của coach khác → 404 cho ẩn/bỏ ẩn/xoá, không bị đổi
    [Fact]
    public async Task Coach_cannot_hide_or_delete_another_coachs_food()
    {
        var (_, other) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var theirs = await FoodRequests.CreateAsync(other, Name("Riêng"));
        var admin = await factory.AdminClientAsync();

        await FoodRequests.AssertProblemAsync(await admin.PostAsync(Url(theirs.Id, "hide"), null), HttpStatusCode.NotFound, "food.not_found");
        await FoodRequests.AssertProblemAsync(await admin.PostAsync(Url(theirs.Id, "unhide"), null), HttpStatusCode.NotFound, "food.not_found");
        await FoodRequests.AssertProblemAsync(await admin.DeleteAsync(Url(theirs.Id)), HttpStatusCode.NotFound, "food.not_found");
        Assert.False((await FoodRequests.GetAsync(other, theirs.Id)).IsHidden);
    }

    // NFR-f04-thu-vien-thuc-pham-002: học viên không ẩn/xoá được
    [Fact]
    public async Task Student_cannot_hide_or_delete_foods()
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, Name("Táo"), "Fruit");
        var student = await ExerciseRequests.StudentClientAsync(factory);

        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync(Url(food.Id, "hide"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.PostAsync(Url(food.Id, "unhide"), null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await student.DeleteAsync(Url(food.Id))).StatusCode);
    }

    private sealed class AlwaysUsed : IFoodUsage
    {
        public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => Task.FromResult(true);
    }
}
