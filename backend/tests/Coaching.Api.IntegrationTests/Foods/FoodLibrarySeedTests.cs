using Coaching.Infrastructure.Hosting;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Application.Foods;
using Coaching.Domain.Common;
using Coaching.Domain.Foods;
using Coaching.Infrastructure.Persistence;
using Coaching.Infrastructure.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

[Collection(ApiCollection.Name)]
public sealed class FoodLibrarySeedTests(ApiFactory factory)
{
    private static readonly string[] NoMacroFoods = ["Organic Lemon juice + 50ml", "Bột quế", "Muối hồng"];

    /// <summary>Khởi động (rồi tắt) một host trên cùng DB → DatabaseInitializer chạy lại.</summary>
    private async Task StartAsync(string environment, bool seedLibrary)
    {
        await using var host = factory.WithWebHostBuilder(b =>
        {
            b.UseEnvironment(environment);
            // Capture + endpoint test bị cấm, bí mật mẫu bị từ chối ngoài dev/e2e (ADR-f01-p1-tai-khoan-hoc-vien-007)
            if (!DevEnvironments.Contains(new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = environment }))
                ApiFactory.UseNonDevSettings(b);
            b.UseSetting(FoodLibrarySeeder.EnabledKey, seedLibrary ? "true" : "false");
        });
        _ = host.Services;
    }

    private async Task<int> CountAsync(Guid coachId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Foods.CountAsync(f => f.CoachId == coachId);
    }

    private static async Task<FoodListItemDto> FindAsync(HttpClient client, string name, bool hidden = false) =>
        Assert.Single((await client.GetFromJsonAsync<List<FoodListItemDto>>(
                $"{FoodRequests.Url}?q={Uri.EscapeDataString(name)}{(hidden ? "&hidden=true" : "")}"))!, r => r.Name == name);

    // @ADR-f04-thu-vien-thuc-pham-006 NFR-f04-thu-vien-thuc-pham-003: file nhúng có đủ 95 thực phẩm prototype, không trùng tên
    // chuẩn hoá, mọi số liệu hợp lệ theo luật nhập tay; "spoon" → Spoon (muỗng); 3 thực phẩm không tính macro
    [Fact]
    public void ADR006_Seed_file_has_the_95_prototype_foods()
    {
        var seeds = FoodLibrarySeeder.Load();

        Assert.Equal(95, seeds.Count);
        Assert.Equal(95, seeds.Select(s => LibraryNameKey.For(s.Name)).Distinct().Count());
        Assert.All(seeds, s => FoodNutrition.Create(s.Kcal, s.Carb, s.Fat, s.Protein)); // không ném lỗi
        Assert.Equal(
            new Dictionary<FoodGroup, int>
            {
                [FoodGroup.Protein] = 15, [FoodGroup.Carb] = 10, [FoodGroup.Fat] = 9,
                [FoodGroup.Fruit] = 34, [FoodGroup.Vegetable] = 24, [FoodGroup.Other] = 3,
            },
            seeds.GroupBy(s => s.Group).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal(
            new Dictionary<FoodUnit, int>
            {
                [FoodUnit.Gram] = 89, [FoodUnit.Piece] = 1, [FoodUnit.Scoop] = 1, [FoodUnit.Spoon] = 3, [FoodUnit.Teaspoon] = 1,
            },
            seeds.GroupBy(s => s.Unit).ToDictionary(g => g.Key, g => g.Count()));
        Assert.Equal(NoMacroFoods.Order(StringComparer.Ordinal),
            seeds.Where(s => s.Kcal is null).Select(s => s.Name).Order(StringComparer.Ordinal));
        Assert.All(new[] { "HIGH Quality Organic Extra Virgin Olive Oil", "Dầu dừa (1 muỗng canh)" },
            name => Assert.Equal(FoodUnit.Spoon, seeds.Single(s => s.Name == name).Unit));
    }

    // @ADR-f04-thu-vien-thuc-pham-006 NFR-f04-thu-vien-thuc-pham-003: (a) coach thư viện trống nhận 95 thực phẩm ở host Production;
    // (b) khởi động lại không nhân đôi; (c) coach đã có ≥ 1 thực phẩm không được nạp; coach đã xoá hết sau khi nạp cũng không được nạp lại
    [Fact]
    public async Task ADR006_Empty_library_gets_95_foods_once_in_every_environment()
    {
        var admin = await factory.AdminClientAsync();
        await FoodRequests.CreateAsync(admin, FoodRequests.UniqueName("Giữ thư viện admin")); // admin không trống → không bị nạp
        var (emptyCoach, emptyClient) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        var (busyCoach, busyClient) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);
        await FoodRequests.CreateAsync(busyClient, "Thực phẩm riêng của coach");

        await StartAsync("Production", seedLibrary: true);

        Assert.Equal(95, await CountAsync(emptyCoach)); // (a)
        Assert.Equal(1, await CountAsync(busyCoach)); // (c)
        var whey = await FindAsync(emptyClient, "Whey");
        Assert.Equal(("Protein", "Scoop", 92m, 0m, 0m, 23m),
            (whey.Group, whey.Unit, whey.Kcal!.Value, whey.Carb!.Value, whey.Fat!.Value, whey.Protein!.Value));
        var coconut = await FindAsync(emptyClient, "Dầu dừa (1 muỗng canh)");
        Assert.Equal(("Fat", "Spoon", 121m, 13.5m), (coconut.Group, coconut.Unit, coconut.Kcal!.Value, coconut.Fat!.Value));
        Assert.Equal("Spoon", (await FindAsync(emptyClient, "HIGH Quality Organic Extra Virgin Olive Oil")).Unit);
        var chicken = await FindAsync(emptyClient, "Ức gà hoặc Cá trắng (cân sống)");
        Assert.Equal((103.6m, 0.87m, 1.73m, 21.13m), (chicken.Kcal!.Value, chicken.Carb!.Value, chicken.Fat!.Value, chicken.Protein!.Value));
        foreach (var name in NoMacroFoods)
        {
            var food = await FindAsync(emptyClient, name);
            Assert.Equal(("Other", (decimal?)null, (decimal?)null), (food.Group, food.Kcal, food.Protein));
        }
        var egg = await FindAsync(emptyClient, "Trứng gà (quả lớn ~50g)");
        Assert.Equal(("Piece", 72m), (egg.Unit, egg.Kcal!.Value));

        await StartAsync("Production", seedLibrary: true);
        Assert.Equal(95, await CountAsync(emptyCoach)); // (b)

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [Foods] WHERE [CoachId] = {emptyCoach}");
        }
        await StartAsync("Staging", seedLibrary: true); // không dùng Development: appsettings.Development.json bật DemoSeed
        Assert.Equal(0, await CountAsync(emptyCoach)); // đã nạp một lần → không bao giờ nạp lại
        Assert.Equal(1, await CountAsync(busyCoach));
    }

    // @ADR-f04-thu-vien-thuc-pham-006: Seed:FoodLibrary=false (host test) → không nạp, không đánh dấu
    [Fact]
    public async Task ADR006_Seed_is_skipped_when_disabled_by_configuration()
    {
        var (coachId, _) = await ExerciseRequests.NewCoachAsync(factory, withCatalog: false);

        await StartAsync("Production", seedLibrary: false);

        Assert.Equal(0, await CountAsync(coachId));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Set<FoodLibrarySeed>().AnyAsync(s => s.CoachId == coachId));
    }
}
