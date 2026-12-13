using System.Globalization;
using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 8 — dinh dưỡng của học viên (BR-f11-hom-nay-lich-dinh-duong-022, BR-f11-hom-nay-lich-dinh-duong-023). Phase dựng bằng API admin ở dạng Nháp
/// (thực đơn, thực phẩm bổ sung) rồi đặt Đang chạy từ hôm nay thẳng DB (PhaseStateSeeder) — chưa có phiên bản nên nội dung = bảng nội dung phase.
/// </summary>
[Binding]
public sealed class StudentNutritionSteps(AcceptanceContext ctx, MyPlanApi myPlan, MenuApi menus, PhaseApi phases, PhaseStateSeeder seeder)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> GroupCodes = new Dictionary<string, string>
    {
        ["Pre-workout"] = "PreWorkout",
        ["Post-workout"] = "PostWorkout",
        ["Vitamin"] = "Vitamin",
        ["Vi chất"] = "Micronutrient",
    };

    private static readonly IReadOnlyDictionary<string, string> Schedules = new Dictionary<string, string>
    {
        ["ngày tập"] = "TrainingDays",
        ["mỗi ngày"] = "EveryDay",
    };

    private string? _phase;
    private MyNutritionDto? _nutrition;

    // ---------- Given ----------

    // @BR-f11-hom-nay-lich-dinh-duong-022: một bữa "Bữa sáng" có một món 100 g mang đúng tổng (kcal, protein trên 100 g)
    [Given("^học viên đó có phase " + Q + " đang chạy với thực đơn tổng " + Q + " kcal, protein " + Q + " g$")]
    public Task WithMenuTotals(string phase, string kcal, string protein) => RunningWithMenuAsync(phase, Number(kcal), Number(protein));

    [Given("^học viên đó có phase " + Q + " đang chạy với thực đơn tổng " + Q + " kcal$")]
    public Task WithMenuKcal(string phase, string kcal) => RunningWithMenuAsync(phase, Number(kcal), 0m);

    [Given("^học viên đó có phase " + Q + " đang chạy chưa có thực đơn$")]
    public Task WithoutMenu(string phase) => RunningAsync(phase, _ => Task.CompletedTask);

    [Given("^học viên đó có phase " + Q + " đang chạy không có thực phẩm bổ sung$")]
    public Task WithoutSupplements(string phase) => RunningAsync(phase, _ => Task.CompletedTask);

    // @BR-f11-hom-nay-lich-dinh-duong-023
    [Given("^học viên đó có phase " + Q + " đang chạy với thực phẩm bổ sung " + Q + " nhóm " + Q + "$")]
    public Task WithSupplement(string phase, string product, string group) =>
        RunningAsync(phase, name => menus.SaveSupplementsAsync(name, [new SupplementCommand(product, "5 g", GroupCodes[group], "Sau tập")]));

    // @BR-f11-hom-nay-lich-dinh-duong-022: món của thực phẩm không có số liệu (không tính macro) — sửa lúc phase còn Nháp rồi chạy lại từ hôm nay
    [Given("^bữa " + Q + " của phase đó có thêm món " + Q + " không tính được macro$")]
    public async Task AddNonMacroItem(string meal, string food)
    {
        Assert.NotNull(_phase);
        var id = phases.IdOf(_phase!);
        await SetDraftAsync(id);
        var response = await menus.TryAddItemAsync(_phase!, meal, await menus.ItemAsync(food, 200m, "gram"));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        await seeder.RunningAsync(id, Today());
    }

    // ---------- When ----------

    [When("^học viên xem dinh dưỡng$")]
    public async Task View()
    {
        var response = await myPlan.GetAsync("/api/client/me/nutrition");
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        _nutrition = JsonSerializer.Deserialize<MyNutritionDto>(json, JsonSerializerOptions.Web)!;
    }

    // ---------- Then ----------

    // @BR-f11-hom-nay-lich-dinh-duong-022
    [Then("^mục tiêu mỗi ngày là " + Q + " kcal, protein " + Q + " g$")]
    public void TotalsAre(string kcal, string protein)
    {
        Assert.NotNull(_nutrition!.Totals);
        Assert.Equal((Number(kcal), Number(protein)), (Math.Round(_nutrition.Totals!.Kcal), Math.Round(_nutrition.Totals.Protein)));
    }

    [Then("^mục tiêu mỗi ngày vẫn là " + Q + " kcal$")]
    public void KcalStill(string kcal) => Assert.Equal(Number(kcal), Math.Round(_nutrition!.Totals!.Kcal));

    [Then("^bữa " + Q + " có món " + Q + " kèm lượng$")]
    public void MealHasItem(string meal, string food)
    {
        var item = _nutrition!.Meals.Single(m => m.Name == meal).Items.Single(i => i.Name == food);
        Assert.True(item.Quantity > 0m);
        Assert.False(item.CountsMacro);
    }

    [Then("^học viên không có mục tiêu kcal và biết coach chưa thêm thực đơn$")]
    public void NoMenu()
    {
        Assert.NotNull(_nutrition!.Phase);
        Assert.Null(_nutrition.Totals);
        Assert.Empty(_nutrition.Meals);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-023
    [Then("^" + Q + " được dùng vào " + Q + "$")]
    public void SupplementSchedule(string product, string schedule) =>
        Assert.Equal(Schedules[schedule], _nutrition!.Supplements.Single(s => s.Name == product).Schedule);

    [Then("^học viên biết phase này không có thực phẩm bổ sung$")]
    public void NoSupplements()
    {
        Assert.NotNull(_nutrition!.Phase);
        Assert.Empty(_nutrition.Supplements);
    }

    // ---------- helpers ----------

    private async Task RunningWithMenuAsync(string phase, decimal kcal, decimal protein)
    {
        var foodName = $"Thực đơn {phase} {Guid.NewGuid():N}";
        var food = await menus.EnsureFoodAsync(foodName, "Khác", "gram", kcal, 0m, 0m, protein);
        await RunningAsync(phase, name => menus.SaveMenuAsync(name, _ => [MenuApi.NewMeal("Bữa sáng", null, null, MenuApi.NewItem(food, 100m))]));
    }

    /// <summary>Phase nháp của "học viên đó" + <paramref name="fill"/> (lưu qua API admin) → Đang chạy từ hôm nay (DB).</summary>
    private async Task RunningAsync(string phase, Func<string, Task> fill)
    {
        _phase = phase;
        var created = await menus.CreateDraftAsync(myPlan.Me, phase);
        await fill(phase);
        await seeder.RunningAsync(created.Id, Today());
    }

    private async Task SetDraftAsync(Guid phaseId)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PhaseStatus.Draft));
        Assert.Equal(1, rows);
    }

    private DateOnly Today() => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    /// <summary>Số kiểu Việt Nam trong living doc: "2.204" = 2204, "0,5" = 0.5.</summary>
    private static decimal Number(string text) =>
        decimal.Parse(text.Replace(".", "", StringComparison.Ordinal).Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
}
