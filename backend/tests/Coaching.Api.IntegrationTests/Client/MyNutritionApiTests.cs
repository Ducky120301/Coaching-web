using System.Net;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Client;
using Coaching.Application.Plans.Commands;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11 Task 8: GET /api/client/me/nutrition.</summary>
[Collection(ApiCollection.Name)]
public sealed class MyNutritionApiTests(ApiFactory factory)
{
    private const string Url = "/api/client/me/nutrition";

    private static async Task<MyNutritionDto> ReadAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        return JsonSerializer.Deserialize<MyNutritionDto>(json, JsonSerializerOptions.Web)!;
    }

    // @BR-f11-hom-nay-lich-dinh-duong-022 @BR-f11-hom-nay-lich-dinh-duong-023 NFR-f11-hom-nay-lich-dinh-duong-002: tổng chỉ gồm món tính được macro; thực phẩm
    // bổ sung kèm ngày dùng; không có thực đơn gốc trong JSON
    [Fact]
    public async Task BR022_BR023_Student_reads_menu_totals_and_supplements()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var chicken = await PhaseMenuRequests.FoodAsync(admin, "Ức gà", "Protein", "Gram", 165m, 0m, 3.6m, 23m);
        var coffee = await PhaseMenuRequests.FoodAsync(admin, "Cà phê đen", "Other", "Gram", null, null, null, null);
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 1", PhaseLifecycleRequests.Today(factory)));
        await PhaseRequests.SaveOkAsync(admin, draft, c => c with
        {
            Meals = [new MealCommand(null, null, "Bữa sáng", "07:00", null,
                [new MealItemCommand(null, null, chicken.Id, 200m), new MealItemCommand(null, null, coffee.Id, 200m)])],
            Supplements = [new SupplementCommand("Creatine", "5 g", "PostWorkout", "Sau tập"), new SupplementCommand("Vitamin D", "1 viên", "Vitamin", null)],
        });
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");

        var response = await student.GetAsync(Url);
        var json = await response.Content.ReadAsStringAsync();
        var dto = await ReadAsync(response);

        Assert.Equal((330m, 46m), (dto.Totals!.Kcal, dto.Totals.Protein));
        Assert.Equal([true, false], dto.Meals.Single().Items.Select(i => i.CountsMacro));
        Assert.Equal([("Creatine", "TrainingDays"), ("Vitamin D", "EveryDay")], dto.Supplements.Select(s => (s.Name, s.Schedule)));
        Assert.DoesNotContain("originalMeal", json, StringComparison.OrdinalIgnoreCase);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-022: phase chưa có thực đơn → totals null, không bữa nào
    [Fact]
    public async Task BR022_No_menu_returns_no_totals()
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await SessionMoveRequests.StudentAsync(factory);
        var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command("Phase 1", PhaseLifecycleRequests.Today(factory)));
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");

        var dto = await ReadAsync(await student.GetAsync(Url));

        Assert.Equal(("Phase 1", (MyMacroDto?)null), (dto.Phase!.Name, dto.Totals));
        Assert.Empty(dto.Meals);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên chưa có phase → phase null; coach gọi → 403
    [Fact]
    public async Task NFR001_No_phase_is_empty_and_coaches_are_forbidden()
    {
        var (student, _) = await SessionMoveRequests.StudentAsync(factory);
        var admin = await factory.AdminClientAsync();

        Assert.Null((await ReadAsync(await student.GetAsync(Url))).Phase);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Url)).StatusCode);
    }
}
