using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Plans;
using Coaching.Application.Abstractions;
using Coaching.Application.Auth;
using Coaching.Application.Plans;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Client;

/// <summary>F11: học viên đăng nhập web học viên, phase Đang chạy từ hôm nay, URL API học viên, đọc mọi chuỗi trong JSON.</summary>
internal static class ClientRequests
{
    public const string TodayUrl = "/api/client/me/today";

    public static string WeekUrl(Guid phaseId, int week) => $"/api/client/me/phases/{phaseId}/weeks/{week}";

    public static async Task<(HttpClient Client, Guid StudentId)> StudentAsync(ApiFactory factory)
    {
        var (email, password) = await factory.CreateStudentAsync();
        Guid studentId;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var mail = Email.Create(email);
            studentId = await db.Students.Where(s => s.Email == mail).Select(s => s.Id).SingleAsync();
        }
        var tokens = await factory.LoginAsync(email, password, ClientApp.Client);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return (client, studentId);
    }

    /// <summary>Phase 1 tuần bắt đầu hôm nay (đồng hồ thật), một buổi "Full body" đúng thứ của hôm nay, phát hành → Đang chạy.</summary>
    public static async Task<PhaseDetailDto> RunningTodayAsync(ApiFactory factory, HttpClient admin, Guid studentId, string name = "Phase 3")
    {
        var draft = await PhaseLifecycleRequests.PublishableDraftAsync(admin, studentId, PhaseLifecycleRequests.Today(factory), 1, name);
        return await PhaseLifecycleRequests.PublishOkAsync(admin, draft);
    }

    /// <summary>Đổi phase bằng method nghiệp vụ (coach của phase là người sửa) rồi lưu — mỗi lần gọi một lần lưu.</summary>
    public static async Task ChangePhaseAsync(ApiFactory factory, Guid phaseId, Action<Phase, DateOnly, Guid, DateTimeOffset> change)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var coachUserId = await db.Coaches.Where(c => c.Id == coachId).Select(c => c.UserId).SingleAsync();
        var phase = await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phaseId}.");
        var clock = sp.GetRequiredService<IClock>();
        change(phase, clock.Today, coachUserId, clock.UtcNow);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    /// <summary>Mọi tên trường và chuỗi của JSON đã giải mã — body mặc định escape tiếng Việt (\uXXXX) nên so chuỗi thô dễ "qua" sai.</summary>
    public static IReadOnlyList<string> Strings(string json)
    {
        using var document = JsonDocument.Parse(json);
        var all = new List<string>();
        Walk(document.RootElement, all);
        return all;

        static void Walk(JsonElement element, List<string> all)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        all.Add(property.Name);
                        Walk(property.Value, all);
                    }
                    break;
                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                        Walk(item, all);
                    break;
                case JsonValueKind.String:
                    all.Add(element.GetString()!);
                    break;
            }
        }
    }

    /// <summary>F13: phiên bản hiệu lực ngày mai (bản chờ) của phase Đang chạy, lý do <paramref name="reason"/> — sửa qua Domain như F11 (DB scope).</summary>
    public static async Task CreateVersionAsync(ApiFactory factory, Guid phaseId, string reason)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var coachId = await db.Phases.Where(p => p.Id == phaseId).Select(p => p.CoachId).SingleAsync();
        var phase = (await sp.GetRequiredService<IPhaseRepository>().GetAsync(phaseId, coachId))!;
        var today = sp.GetRequiredService<IClock>().Today;
        phase.CreateVersion(phase.CaptureContent() with { Goal = "Bản 2 F13" }, today.AddDays(1), reason, today, Guid.NewGuid(),
            new DateTimeOffset(today.ToDateTime(new TimeOnly(8, 0)), TimeSpan.FromHours(7)));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    /// <summary>F13: check-in cân nặng của chính học viên qua API học viên (F12).</summary>
    public static async Task CheckInWeightAsync(HttpClient student, DateOnly day, decimal kg)
    {
        var response = await student.PutAsJsonAsync($"/api/client/me/check-ins/{day:yyyy-MM-dd}", new { weightKg = kg });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    /// <summary>F13: <paramref name="count"/> phase Đã kết thúc liền nhau trước hôm nay, mỗi phase <paramref name="weeksEach"/> tuần (dựng bằng DB).</summary>
    public static async Task EndedPhasesAsync(ApiFactory factory, HttpClient admin, Guid studentId, int count, int weeksEach)
    {
        var today = PhaseLifecycleRequests.Today(factory);
        for (var i = count; i >= 1; i--)
        {
            var start = today.AddDays(-7 * weeksEach * i);
            var draft = await PhaseRequests.CreateAsync(admin, studentId, PhaseRequests.Command($"Phase {count - i + 1}", start, weeksEach));
            await PhaseRequests.SetStatusAsync(factory, draft.Id, "Ended"); // EndedOn = ngày bắt đầu + 7 × số tuần − 1
        }
    }
}
