using System.Net;
using System.Net.Http.Json;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>Phase nháp + lưu buổi/bài qua /api/admin/phases (F05a Task 4/5).</summary>
internal static class SessionExerciseRequests
{
    public const string PhasesUrl = "/api/admin/phases";
    public const string DefaultsUrl = "/api/admin/phase-exercise-defaults";

    /// <summary>Học viên mới + phase nháp "PPL + Upper" (10/11/2026, 4 tuần, 4 buổi/tuần), chưa có buổi.</summary>
    public static async Task<PhaseDetailDto> NewPhaseAsync(HttpClient admin)
    {
        var student = await StudentRequests.CreateAsync(admin, "Học viên Giáo án");
        var response = await admin.PostAsJsonAsync($"/api/admin/students/{student.Id}/phases",
            new { name = "PPL + Upper", startDate = new DateOnly(2026, 11, 10), weeks = 4, sessionsPerWeek = 4 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static SessionExerciseDraft Row(Guid exerciseId, int? sets = null, string? reps = null, string? rir = null,
        string? rpe = null, int? rest = null, string? note = null, Guid? id = null) =>
        new(id, exerciseId, sets, reps, rir, rpe, rest, note);

    public static SessionDraft Legs(params SessionExerciseDraft[] rows) => new(null, "Legs", null, null, null, null, null, rows);

    /// <summary>Buổi/bài hiện có của phase (giữ Id) — để lưu lại.</summary>
    public static List<SessionDraft> Drafts(PhaseDetailDto phase) => phase.Sessions
        .OrderBy(s => s.Position)
        .Select(s => new SessionDraft(s.Id, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, s.Weekday,
            s.Exercises.OrderBy(e => e.Position)
                .Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId, e.Sets, e.Reps, e.Rir, null, e.RestSeconds, e.Note))
                .ToList()))
        .ToList();

    public static Task<HttpResponseMessage> SaveAsync(HttpClient admin, PhaseDetailDto phase, IReadOnlyList<SessionDraft> sessions) =>
        admin.PutAsJsonAsync($"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name,
            startDate = phase.StartDate,
            weeks = phase.Weeks,
            sessionsPerWeek = phase.SessionsPerWeek,
            goal = phase.Goal,
            scheduleNote = phase.ScheduleNote,
            sessions,
            version = phase.Version,
        });

    public static async Task<PhaseDetailDto> SaveOkAsync(HttpClient admin, PhaseDetailDto phase, IReadOnlyList<SessionDraft> sessions)
    {
        var response = await SaveAsync(admin, phase, sessions);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public static async Task<PhaseDetailDto> GetAsync(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<PhaseDetailDto>($"{PhasesUrl}/{id}"))!;

    public static List<SessionExerciseDto> Rows(PhaseDetailDto phase, string session = "Legs") =>
        phase.Sessions.Single(s => s.Name == session).Exercises.OrderBy(e => e.Position).ToList();

    /// <summary>Số dòng SessionExercises của mọi buổi trong phase (kiểm dòng bài bị xoá thật cùng buổi, không chỉ ẩn khỏi DTO).</summary>
    public static async Task<int> ExerciseRowsAsync(ApiFactory factory, Guid phaseId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [SessionExercises] e JOIN [PhaseSessions] s ON s.[Id] = e.[SessionId] WHERE s.[PhaseId] = {phaseId}")
            .SingleAsync();
    }

    public static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await StudentRequests.ErrorCodeAsync(response));
    }
}
