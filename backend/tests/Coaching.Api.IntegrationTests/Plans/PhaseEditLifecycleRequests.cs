using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Api.IntegrationTests.Exercises;
using Coaching.Api.IntegrationTests.Students;
using Coaching.Application.Plans;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Api.IntegrationTests.Plans;

/// <summary>F06a Task 5 — dựng phase đủ buổi, đặt trạng thái thẳng trong DB, thu hồi, đọc lịch sử.</summary>
internal static class PhaseEditLifecycleRequests
{
    /// <summary>ApiFactory dùng đồng hồ thật — "hôm nay" theo giờ Việt Nam như VietnamClock.</summary>
    public static DateOnly VietnamToday => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

    public static string UnscheduleUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/unschedule";

    public static string HistoryUrl(Guid id) => $"{PhaseRequests.PhaseUrl(id)}/history";

    /// <summary>
    /// Phase nháp đủ buổi để phát hành: 4 tuần, 2 buổi/tuần — "Push" (Thứ Hai, 1 bài) + "Legs" (Thứ Tư, 1 bài). Mặc định học viên mới,
    /// bắt đầu hôm nay + 30 (Scheduled đặt bằng SetStateAsync không bị activation-on-read đụng tới).
    /// </summary>
    public static async Task<(StudentDetailDto Student, PhaseDetailDto Phase)> ReadyPhaseAsync(HttpClient admin,
        StudentDetailDto? student = null, string name = "Phase 3", DateOnly? start = null)
    {
        student ??= await StudentRequests.CreateAsync(admin);
        var bench = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Bench press"));
        var squat = await ExerciseRequests.CreateAsync(admin, ExerciseRequests.UniqueName("Back squat"), "Đùi trước", "Barbell");
        var created = await PhaseRequests.CreateAsync(admin, student.Id,
            PhaseRequests.Command(name, start ?? VietnamToday.AddDays(30), weeks: 4, sessionsPerWeek: 2));
        var phase = await SessionExerciseRequests.SaveOkAsync(admin, created,
        [
            new SessionDraft(null, "Push", null, null, null, null, 0, [SessionExerciseRequests.Row(bench.Id)]),
            new SessionDraft(null, "Legs", null, null, null, null, 2, [SessionExerciseRequests.Row(squat.Id)]),
        ]);
        return (student, phase);
    }

    /// <summary>Đặt trạng thái thẳng trong DB (thoả CK_Phases_EndedOn: chỉ Ended có EndedOn). Version đổi → GET lại trước khi lưu.</summary>
    public static async Task SetStateAsync(ApiFactory factory, Guid id, string status, DateOnly? endedOn = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (status == "Ended")
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Phases] SET [Status] = {status}, [EndedOn] = {endedOn ?? VietnamToday} WHERE [Id] = {id}");
        else
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE [Phases] SET [Status] = {status}, [EndedOn] = NULL WHERE [Id] = {id}");
    }

    public static Task<HttpResponseMessage> UnscheduleAsync(HttpClient client, Guid id, string? version) =>
        client.PostAsJsonAsync(UnscheduleUrl(id), new { version });

    public static async Task<List<JsonElement>> HistoryAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<List<JsonElement>>(HistoryUrl(id)))!;

    public static List<SessionDraft> Drafts(PhaseDetailDto phase) => SessionExerciseRequests.Drafts(phase);

    /// <summary>Chữ ký nội dung (thông tin + buổi + bài + liều) để so "không đổi" — bỏ qua version và trạng thái.</summary>
    public static string Content(PhaseDetailDto p) => JsonSerializer.Serialize(new
    {
        p.Name, p.StartDate, p.Weeks, p.SessionsPerWeek, p.Goal, p.ScheduleNote,
        Sessions = p.Sessions.OrderBy(s => s.Position).Select(s => new
        {
            s.Name, s.Weekday,
            Exercises = s.Exercises.OrderBy(e => e.Position).Select(e => new { e.ExerciseId, e.Name, e.Sets, e.Reps, e.Rir, e.RestSeconds }),
        }),
    });

    /// <summary>`issues` của ProblemDetails phase.not_publishable (extensions làm phẳng ra cấp gốc).</summary>
    public static async Task<List<(string Code, string[] Sessions)>> IssuesAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("issues").EnumerateArray()
            .Select(i => (i.GetProperty("code").GetString()!,
                i.GetProperty("sessions").EnumerateArray().Select(s => s.GetString()!).ToArray()))
            .ToList();
    }
}
