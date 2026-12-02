using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Buổi tập của phase nháp qua /api/admin/phases (F05a Task 3). Buổi gửi lên là object ẩn danh, không bài.</summary>
internal static class PhaseSessionRequests
{
    public const string PhasesUrl = "/api/admin/phases";

    /// <summary>Thứ Ba 10/11/2026.</summary>
    public static readonly DateOnly Start = new(2026, 11, 10);

    public static readonly string[] AllTypeCodes =
    [
        "PUSH", "PULL", "LEGS", "UPPER", "LOWER", "FULL BODY", "POS", "ANT", "ARMS", "CHEST + BACK", "SHOULDERS + ARMS",
        "GLUTES", "QUADS",
    ];

    /// <summary>Học viên mới của coach admin + phase nháp 4 tuần, chưa có buổi.</summary>
    public static async Task<PhaseDetailDto> NewPhaseAsync(HttpClient admin, int sessionsPerWeek = 4)
    {
        var student = await StudentRequests.CreateAsync(admin);
        var response = await admin.PostAsJsonAsync($"/api/admin/students/{student.Id}/phases",
            new { name = "PPL + Upper", startDate = Start, weeks = 4, sessionsPerWeek });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static object Session(string? name, int? weekday = null, Guid? id = null, string? type = null,
        string? muscleGroups = null, int? durationMinutes = null, string? note = null) =>
        new { id, name, type, muscleGroups, durationMinutes, note, weekday, exercises = Array.Empty<object>() };

    /// <summary>Buổi đang có (giữ Id và chi tiết), đặt vào <paramref name="weekday"/>.</summary>
    public static object Keep(PhaseSessionDto s, int? weekday) =>
        Session(s.Name, weekday, s.Id, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note);

    /// <summary>PUT trọn phase; <paramref name="sessions"/> null = không gửi buổi (giữ nguyên).</summary>
    public static Task<HttpResponseMessage> SaveAsync(HttpClient admin, PhaseDetailDto phase, IEnumerable<object>? sessions,
        int? sessionsPerWeek = null) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name,
            startDate = phase.StartDate,
            weeks = phase.Weeks,
            sessionsPerWeek = sessionsPerWeek ?? phase.SessionsPerWeek,
            goal = phase.Goal,
            scheduleNote = phase.ScheduleNote,
            sessions,
            version = phase.Version,
        });

    public static async Task<PhaseDetailDto> SaveOkAsync(HttpClient admin, PhaseDetailDto phase, params object[] sessions)
    {
        var response = await SaveAsync(admin, phase, sessions);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PhaseDetailDto> GetAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<PhaseDetailDto>($"{PhasesUrl}/{id}"))!;

    public static PhaseSessionDto Named(PhaseDetailDto phase, string name) => phase.Sessions.Single(s => s.Name == name);

    public static string? NameOn(PhaseDetailDto phase, int weekday) => phase.Sessions.SingleOrDefault(s => s.Weekday == weekday)?.Name;

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }

    /// <summary>Số dòng PhaseSessions của phase trong DB (kiểm buổi bị xoá thật, không chỉ ẩn khỏi DTO).</summary>
    public static async Task<int> SessionRowsAsync(ApiFactory factory, Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [PhaseSessions] WHERE [PhaseId] = {phaseId}")
            .SingleAsync();
    }
}
