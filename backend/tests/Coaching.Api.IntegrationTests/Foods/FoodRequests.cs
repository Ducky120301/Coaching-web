using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Foods;
using Coaching.Application.Foods.Commands;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Foods;

internal static class FoodRequests
{
    public const string Url = "/api/admin/foods";

    /// <summary>Tên duy nhất trong DB dùng chung của collection (các test cùng coach admin).</summary>
    public static string UniqueName(string label) => $"{label} {Guid.NewGuid():N}";

    public static SaveFoodCommand Command(string? name, string? group = "Protein", string? unit = "Gram") =>
        new(name, group, unit, null, null, null, null, null);

    public static async Task<FoodDetailDto> CreateAsync(HttpClient client, string name, string group = "Protein",
        string unit = "Gram", Func<SaveFoodCommand, SaveFoodCommand>? change = null)
    {
        var command = Command(name, group, unit);
        var response = await client.PostAsJsonAsync(Url, change is null ? command : change(command));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<FoodDetailDto>())!;
    }

    public static async Task<FoodDetailDto> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<FoodDetailDto>($"{Url}/{id}"))!;

    public static SaveFoodCommand ToCommand(FoodDetailDto d) =>
        new(d.Name, d.Group, d.Unit, d.Kcal, d.Carb, d.Fat, d.Protein, d.Version);

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, FoodDetailDto current,
        Func<SaveFoodCommand, SaveFoodCommand> change) =>
        client.PutAsJsonAsync($"{Url}/{current.Id}", change(ToCommand(current)));

    /// <summary>Đặt thực phẩm ở trạng thái ẩn thẳng trong DB (API ẩn có ở Task 4).</summary>
    public static async Task HideInDatabaseAsync(ApiFactory factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Foods] SET [IsHidden] = 1 WHERE [Id] = {id}");
    }

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }
}
