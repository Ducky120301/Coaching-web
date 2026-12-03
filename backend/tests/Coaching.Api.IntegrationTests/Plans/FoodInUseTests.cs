using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Foods;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Foods;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>@BR-f05b-thuc-don-chi-tieu-049 @ADR-f05b-thuc-don-chi-tieu-012: thực phẩm trong thực đơn hoặc thực đơn gốc chỉ ẩn được.</summary>
[Collection(ApiCollection.Name)]
public sealed class FoodInUseTests(ApiFactory factory)
{
    private static string Url(Guid id) => $"{FoodRequests.Url}/{id}";

    private static MealCommand Meal(string name, params Guid[] foods) =>
        new(null, null, name, null, null, foods.Select(f => (MealItemCommand?)new MealItemCommand(null, null, f, 250)).ToList());

    /// <summary>Thực đơn đang lưu, bỏ mọi món của <paramref name="foodId"/> (giữ Id bữa/món và lineage gốc).</summary>
    private static List<MealCommand?> Without(MenuDto menu, Guid foodId) =>
        menu.Meals.Select(m => (MealCommand?)new MealCommand(m.Id, m.OriginalMealId, m.Name, m.StartTime, m.EndTime,
            m.Items.Where(i => i.FoodId != foodId)
                .Select(i => (MealItemCommand?)new MealItemCommand(i.Id, i.OriginalItemId, i.FoodId, i.Quantity)).ToList()))
            .ToList();

    private async Task<(HttpClient Admin, FoodDetailDto Food, PhaseDetailDto Phase)> FoodInMenuAsync(bool pin = false)
    {
        var admin = await factory.AdminClientAsync();
        var food = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Cơm trắng"), "Carb");
        var student = await StudentRequests.CreateAsync(admin);
        var phase = await PhaseRequests.SaveOkAsync(admin, await PhaseRequests.CreateAsync(admin, student.Id),
            c => c with { Meals = [Meal("Bữa trưa", food.Id)], PinOriginalMenu = pin ? true : null });
        return (admin, food, phase);
    }

    private static async Task AssertInUseAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("food.in_use", json.RootElement.GetProperty("code").GetString());
        Assert.Equal("Thực phẩm đang có trong thực đơn, chỉ ẩn được.", json.RootElement.GetProperty("title").GetString());
    }

    // @BR-f05b-thuc-don-chi-tieu-049: món trong thực đơn phase nháp → 409 food.in_use, thực phẩm còn, ẩn được
    [Fact]
    public async Task BR049_Food_in_a_draft_menu_cannot_be_deleted_only_hidden()
    {
        var (admin, food, _) = await FoodInMenuAsync();

        await AssertInUseAsync(await admin.DeleteAsync(Url(food.Id)));

        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Url(food.Id)}/hide", null)).StatusCode);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: đã bỏ khỏi thực đơn nhưng còn trong thực đơn gốc → vẫn 409
    [Fact]
    public async Task BR049_Food_only_in_the_original_menu_cannot_be_deleted()
    {
        var (admin, food, pinned) = await FoodInMenuAsync(pin: true);
        var dropped = await PhaseRequests.SaveOkAsync(admin, pinned, c => c with { Meals = Without(pinned.Menu, food.Id) });
        Assert.DoesNotContain(dropped.Menu.Meals.SelectMany(m => m.Items), i => i.FoodId == food.Id);
        Assert.Contains(dropped.OriginalMenu!.Meals.SelectMany(m => m.Items), i => i.FoodId == food.Id);

        await AssertInUseAsync(await admin.DeleteAsync(Url(food.Id)));

        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
    }

    // @BR-f05b-thuc-don-chi-tieu-049: xoá phase nháp duy nhất có thực phẩm (thực đơn + gốc xoá theo cascade) → xoá được thực phẩm
    [Fact]
    public async Task BR049_Deleting_the_only_phase_frees_the_food()
    {
        var (admin, food, phase) = await FoodInMenuAsync(pin: true);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(PhaseRequests.PhaseUrl(phase.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(food.Id))).StatusCode);

        await FoodRequests.AssertProblemAsync(await admin.GetAsync(Url(food.Id)), HttpStatusCode.NotFound, "food.not_found");
    }

    // @BR-f05b-thuc-don-chi-tieu-049: chưa chốt gốc, bỏ món khỏi thực đơn duy nhất có nó rồi lưu → xoá được
    [Fact]
    public async Task BR049_Removing_the_item_frees_the_food()
    {
        var (admin, food, phase) = await FoodInMenuAsync();
        await PhaseRequests.SaveOkAsync(admin, phase, c => c with { Meals = Without(phase.Menu, food.Id) });

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(Url(food.Id))).StatusCode);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012: bước kiểm bị vượt (IFoodUsage giả "chưa dùng" — như phase vừa thêm món giữa lúc kiểm và lúc
    // xoá) → FK NO ACTION (SQL 547) vẫn chặn, ReferenceConstraintException → 409 food.in_use; áp cho cả món thực đơn và món gốc
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADR012_Foreign_key_blocks_the_delete_when_the_check_is_bypassed(bool onlyInOriginal)
    {
        var (admin, food, phase) = await FoodInMenuAsync(pin: onlyInOriginal);
        if (onlyInOriginal)
            await PhaseRequests.SaveOkAsync(admin, phase, c => c with { Meals = Without(phase.Menu, food.Id) });
        await using var host = factory.WithWebHostBuilder(b => b.ConfigureServices(services =>
        {
            services.RemoveAll<IFoodUsage>();
            services.AddScoped<IFoodUsage, NeverUsed>();
        }));
        var racing = await ExerciseRequests.AdminClientAsync(factory, host);

        await AssertInUseAsync(await racing.DeleteAsync(Url(food.Id)));

        Assert.Equal(food.Name, (await FoodRequests.GetAsync(admin, food.Id)).Name);
    }

    // @ADR-f05b-thuc-don-chi-tieu-012 @ADR-f04-thu-vien-thuc-pham-005: cài đặt đăng ký sau cùng là truy vấn thực đơn
    [Fact]
    public async Task ADR012_Registered_usage_reports_foods_in_menus()
    {
        var (admin, used, _) = await FoodInMenuAsync();
        var unused = await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Khoai lang"), "Carb");

        await using var scope = factory.Services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IFoodUsage>();

        Assert.IsType<PhaseFoodUsage>(usage);
        Assert.True(await usage.IsUsedAsync(used.Id));
        Assert.False(await usage.IsUsedAsync(unused.Id));
    }

    private sealed class NeverUsed : IFoodUsage
    {
        public Task<bool> IsUsedAsync(Guid foodId, CancellationToken ct = default) => Task.FromResult(false);
    }
}
