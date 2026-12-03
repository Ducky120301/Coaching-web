using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Plans;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Thực đơn của phase nháp qua PUT /api/admin/phases/{id} (F05b). Bữa/món gửi lên là object ẩn danh.</summary>
internal static class PhaseMenuRequests
{
    /// <summary>Bữa mới (không Id). Giờ "HH:mm" hoặc null.</summary>
    public static object Meal(string name, string? start = null, string? end = null, params object[] items) =>
        new { name, startTime = start, endTime = end, items };

    /// <summary>Bữa đang có (giữ Id, lineage) với <paramref name="items"/>.</summary>
    public static object Keep(MealDto meal, params object[] items) =>
        new { id = meal.Id, originalMealId = meal.OriginalMealId, name = meal.Name, startTime = meal.StartTime, endTime = meal.EndTime, items };

    public static object Item(Guid foodId, decimal quantity, Guid? id = null, Guid? originalItemId = null) =>
        new { id, originalItemId, foodId, quantity };

    /// <summary>Thực phẩm mới của coach (tên duy nhất) với số liệu; group/unit là mã API ("Protein", "Gram").</summary>
    public static Task<Coaching.Application.Foods.FoodDetailDto> FoodAsync(HttpClient c, string label, string group = "Protein",
        string unit = "Gram", decimal? kcal = 165m, decimal? carb = 0m, decimal? fat = 3.6m, decimal? protein = 22.5m) =>
        Foods.FoodRequests.CreateAsync(c, Foods.FoodRequests.UniqueName(label), group, unit,
            x => x with { Kcal = kcal, Carb = carb, Fat = fat, Protein = protein });

    /// <summary>Món đang có (giữ Id, lineage) với lượng/thực phẩm có thể đổi.</summary>
    public static object KeepItem(MealItemDto item, Guid? foodId = null, decimal? quantity = null) =>
        Item(foodId ?? item.FoodId, quantity ?? item.Quantity, item.Id, item.OriginalItemId);

    /// <summary>Thân PUT giữ nguyên thông tin phase (buổi null = giữ nguyên) + <paramref name="meals"/> (null = giữ nguyên thực đơn).</summary>
    public static object Body(PhaseDetailDto phase, object? meals) => new
    {
        name = phase.Name,
        startDate = phase.StartDate,
        weeks = phase.Weeks,
        sessionsPerWeek = phase.SessionsPerWeek,
        goal = phase.Goal,
        scheduleNote = phase.ScheduleNote,
        version = phase.Version,
        meals,
    };

    /// <summary>PUT thân bất kỳ, phải 200; trả JSON của PhaseDetailDto (để kiểm cả trường DTO chưa khai báo).</summary>
    public static async Task<JsonElement> PutAsync(HttpClient c, Guid phaseId, object body)
    {
        var response = await c.PutAsJsonAsync(PhaseRequests.PhaseUrl(phaseId), body);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    public static Task<HttpResponseMessage> TrySaveMenuAsync(HttpClient c, PhaseDetailDto phase, params object?[]? meals) =>
        c.PutAsJsonAsync(PhaseRequests.PhaseUrl(phase.Id), Body(phase, meals));

    public static async Task<PhaseDetailDto> SaveMenuOkAsync(HttpClient c, PhaseDetailDto phase, params object[] meals)
    {
        var response = await TrySaveMenuAsync(c, phase, meals);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static MealDto MealNamed(PhaseDetailDto phase, string name) => phase.Menu.Meals.Single(m => m.Name == name);
}
