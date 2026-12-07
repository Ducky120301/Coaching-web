using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Tracking;

internal static class DashboardRequests
{
    public const string Url = "/api/admin/dashboard";

    public static async Task<DashboardDto> GetAsync(HttpClient client, string query = "")
    {
        var response = await client.GetAsync(Url + query);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<DashboardDto>())!;
    }

    /// <summary>Đặt thẳng trạng thái + ngày bắt đầu (+ ngày kết thúc thực tế) của phase trong DB — tiền đề test (như PhaseRequests.SetStatusAsync).</summary>
    public static async Task SetPhaseAsync(ApiFactory factory, Guid phaseId, PhaseStatus status, DateOnly start, DateOnly? endedOn = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Phases.Where(p => p.Id == phaseId).ExecuteUpdateAsync(s => s
            .SetProperty(p => p.Status, status)
            .SetProperty(p => p.StartDate, start)
            .SetProperty(p => p.EndedOn, endedOn));
        Assert.Equal(1, rows);
    }

    public static async Task ActivateAsync(ApiFactory factory, Guid studentId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Students.Where(s => s.Id == studentId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.AccountStatus, AccountStatus.Activated)
            .SetProperty(x => x.ActivatedAt, DateTimeOffset.UtcNow));
        Assert.Equal(1, rows);
    }

    public static string ProgressUrl(Guid studentId, Guid phaseId) => $"/api/admin/students/{studentId}/phases/{phaseId}/progress";

    public static async Task<PhaseProgressDto> GetProgressAsync(HttpClient client, Guid studentId, Guid phaseId)
    {
        var response = await client.GetAsync(ProgressUrl(studentId, phaseId));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseProgressDto>())!;
    }

    /// <summary>Ghi thẳng dữ liệu theo dõi (nhật ký, check-in, review, dời buổi) — F12/F09/F11 chưa có API ghi.</summary>
    public static async Task SeedAsync(ApiFactory factory, Action<AppDbContext> add)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        add(db);
        await db.SaveChangesAsync();
    }

    public static string ActivitiesUrl(Guid studentId) => $"/api/admin/students/{studentId}/activities";

    public static async Task<List<ActivityDto>> GetActivitiesAsync(HttpClient client, Guid studentId)
    {
        var response = await client.GetAsync(ActivitiesUrl(studentId));
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<List<ActivityDto>>())!;
    }
}
