using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Client;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Abstractions;
using Coaching.Infrastructure.Audit;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Reviews;

/// <summary>F09: coach (admin seed) + học viên đăng nhập web học viên + phase "Phase 2" 4 tuần bắt đầu hôm nay − 13 (tuần 2 kết thúc hôm nay), Đang chạy.</summary>
internal sealed record ReviewTestWorld(HttpClient Coach, HttpClient Student, Guid StudentId, Guid PhaseId, Guid CoachUserId, DateOnly Start)
{
    public string Iso(int day) => Start.AddDays(day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static async Task<ReviewTestWorld> CreateAsync(ApiFactory factory)
    {
        var admin = await factory.AdminClientAsync();
        var (student, studentId) = await ClientRequests.StudentAsync(factory);
        var start = PhaseLifecycleRequests.Today(factory).AddDays(-13);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, start, weeks: 4, name: "Phase 2");
        var phase = await PhaseLifecycleRequests.PublishOkAsync(admin, draft);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var coachUserId = await (from s in db.Students join c in db.Coaches on s.CoachId equals c.Id where s.Id == studentId select c.UserId).SingleAsync();
        return new ReviewTestWorld(admin, student, studentId, phase.Id, coachUserId, start);
    }

    /// <summary>Dòng AuditLogs của MỘT entity (loại + id), cũ trước.</summary>
    public static async Task<IReadOnlyList<AuditLogEntry>> AuditAsync(ApiFactory factory, string entityType, Guid entityId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var id = entityId.ToString();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs.AsNoTracking()
            .Where(a => a.EntityType == entityType && a.EntityId == id).OrderBy(a => a.OccurredAt).ToListAsync();
    }

    /// <summary>Id review của tuần (đã nộp).</summary>
    public async Task<Guid> ReviewIdAsync(ApiFactory factory, int week)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().WeeklyReviews.AsNoTracking()
            .Where(r => r.StudentId == StudentId && r.PhaseId == PhaseId && r.WeekNumber == week).Select(r => r.Id).SingleAsync();
    }

    public static DateTimeOffset Now(ApiFactory factory) => factory.Services.GetRequiredService<IClock>().UtcNow;

    /// <summary>Route template của mọi endpoint /api/admin.</summary>
    public static IReadOnlyList<string> AdminRouteTemplates(ApiFactory factory) =>
        factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(e => e.RoutePattern.RawText ?? string.Empty).Where(t => t.StartsWith("api/admin", StringComparison.OrdinalIgnoreCase)).ToList();
}

/// <summary>JSON nhanh cho test review.</summary>
internal static class ReviewHttp
{
    public static async Task<T> GetJsonAsync<T>(this HttpClient client, string url) => (await client.GetFromJsonAsync<T>(url))!;

    public static async Task<T> PostJsonAsync<T>(this HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static async Task<T> PutJsonAsync<T>(this HttpClient client, string url, object body)
    {
        var response = await client.PutAsJsonAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public static Task<HttpResponseMessage> PutJsonAsync(this HttpClient client, string url, object body) => client.PutAsJsonAsync(url, body);

    public static Task<HttpResponseMessage> PostBodyAsync(this HttpClient client, string url, object body) => client.PostAsJsonAsync(url, body);

    public static Task<HttpResponseMessage> PutBodyAsync(this HttpClient client, string url, object body) => client.PutAsJsonAsync(url, body);

    /// <summary>(status, code của ProblemDetails) — ResultExtensions đặt extension "code".</summary>
    public static async Task<(HttpStatusCode Status, string? Code)> ErrorOf(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (response.StatusCode, body.TryGetProperty("code", out var code) ? code.GetString() : null);
    }

    public static async Task<T> DeleteJsonAsync<T>(this HttpClient client, string url)
    {
        var response = await client.DeleteAsync(url);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
