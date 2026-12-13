using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Auth;
using Coaching.Application.Common;
using Coaching.Application.Plans;
using Coaching.Domain.Coaches;
using Coaching.Domain.Common;
using Coaching.Infrastructure.Identity;
using Coaching.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F10: dựng phase Đang chạy / Tạm dừng và gọi các lệnh F10 (Task 2: pause; Task 3: resume; Task 4: shifted; Task 5: extend).</summary>
internal static class PhaseChangeRequests
{
    public static string Url(Guid id, string action) => $"{PhaseRequests.PhaseUrl(id)}/{action}";

    /// <summary>Phase Đang chạy từ <paramref name="start"/> của một học viên mới: nháp đủ điều kiện (1 buổi/tuần) rồi đặt Running thẳng DB.</summary>
    public static async Task<(Guid StudentId, PhaseDetailDto Phase)> RunningAsync(ApiFactory factory, HttpClient admin, DateOnly start,
        int weeks = 4, string name = "Phase 2")
    {
        var student = await StudentRequests.CreateAsync(admin);
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, student.Id, start, weeks, name);
        await PhaseRequests.SetStatusAsync(factory, draft.Id, "Running");
        return (student.Id, await PhaseRequests.GetAsync(admin, draft.Id));
    }

    public static async Task<PhaseDetailDto> PauseOkAsync(HttpClient admin, PhaseDetailDto phase, string? reason = null)
    {
        var response = await admin.PostAsJsonAsync(Url(phase.Id, "pause"), new { version = phase.Version, reason });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>@ADR-f10-chuyen-phase-002: phase Đang chạy → Tạm dừng từ <paramref name="pausedOn"/> (ngày dừng ở quá khứ) thẳng DB.</summary>
    public static async Task PausedSinceAsync(ApiFactory factory, Guid phaseId, DateOnly pausedOn)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [Phases] SET [Status] = 'Paused' WHERE [Id] = {phaseId}");
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO [PhasePauses] ([Id], [PhaseId], [PausedOn], [ResumedOn]) VALUES ({Guid.NewGuid()}, {phaseId}, {pausedOn.ToDateTime(TimeOnly.MinValue)}, NULL)");
    }

    /// <summary>@ADR-f10-chuyen-phase-003: extension "shifts" của ProblemDetails phase.shift_confirmation_required / phase.shift_stale.</summary>
    public static async Task<List<ShiftItemDto>> ShiftsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("shifts", out var shifts)
            ? shifts.Deserialize<List<ShiftItemDto>>(JsonSerializerOptions.Web)!
            : [];
    }

    /// <summary>POST …/resume { version, scheduleConfirmed, shifts }.</summary>
    public static Task<HttpResponseMessage> ResumeAsync(HttpClient admin, PhaseDetailDto phase, bool scheduleConfirmed = true,
        object[]? shifts = null) =>
        admin.PostAsJsonAsync(Url(phase.Id, "resume"), new { version = phase.Version, scheduleConfirmed, shifts = shifts ?? [] });

    /// <summary>NFR-f10-chuyen-phase-001: phiên học viên (role Student) đăng nhập web học viên.</summary>
    public static async Task<HttpClient> StudentClientAsync(ApiFactory factory)
    {
        var (email, password) = await factory.CreateStudentAsync();
        var tokens = await factory.LoginAsync(email, password, ClientApp.Client);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    /// <summary>NFR-f10-chuyen-phase-001: phiên của một coach khác (role Admin + hồ sơ Coach riêng).</summary>
    public static async Task<HttpClient> OtherCoachClientAsync(ApiFactory factory)
    {
        var email = $"coach-{Guid.NewGuid():N}@test.local";
        const string password = "Coach@12345";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var sp = scope.ServiceProvider;
            var users = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser { UserName = email, Email = email, FullName = "Coach khác", EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(user, Roles.Admin)).Succeeded);
            var db = sp.GetRequiredService<AppDbContext>();
            db.Coaches.Add(Coach.Create(user.Id, "Coach khác", Email.Create(email)));
            await db.SaveChangesAsync();
        }
        var tokens = await factory.LoginAsync(email, password, ClientApp.Admin);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }
}
