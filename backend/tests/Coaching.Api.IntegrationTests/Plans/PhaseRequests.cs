using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

internal static class PhaseRequests
{
    public static readonly DateOnly Start = new(2026, 11, 10);

    public static string StudentPhasesUrl(Guid studentId) => $"{StudentRequests.Url}/{studentId}/phases";

    public static string PhaseUrl(Guid id) => $"/api/admin/phases/{id}";

    public static CreatePhaseCommand Command(string? name = "PPL + Upper", DateOnly? start = null, int? weeks = 4,
        int? sessionsPerWeek = 4) =>
        new(name, start ?? Start, weeks, sessionsPerWeek, null, null);

    public static async Task<PhaseDetailDto> CreateAsync(HttpClient client, Guid studentId, CreatePhaseCommand? command = null)
    {
        var response = await client.PostAsJsonAsync(StudentPhasesUrl(studentId), command ?? Command());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PhaseDetailDto> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<PhaseDetailDto>(PhaseUrl(id)))!;

    public static async Task<List<PhaseListItemDto>> ListAsync(HttpClient client, Guid studentId) =>
        (await client.GetFromJsonAsync<List<PhaseListItemDto>>(StudentPhasesUrl(studentId)))!;

    /// <summary>Đổi trạng thái coaching qua API F02 (Active / Paused / Ended).</summary>
    public static async Task ChangeCoachingStatusAsync(HttpClient admin, Guid studentId, string status)
    {
        var current = (await admin.GetFromJsonAsync<StudentDetailDto>($"{StudentRequests.Url}/{studentId}"))!;
        var response = await admin.PostAsJsonAsync($"{StudentRequests.Url}/{studentId}/coaching-status",
            new { status, reason = "Kiểm thử phase", version = current.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public static async Task<int> CountAsync(ApiFactory factory, FormattableString sql)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database.SqlQuery<int>(sql).SingleAsync();
    }

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }
}
