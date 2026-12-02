using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// Buổi tập + lịch tuần mẫu của phase nháp qua /api/admin (F05a Task 3). Tìm phase trong các học viên của scenario
/// (StudentApi.Ids) nên dùng được với phase do step Task 1–2 tạo. Đọc KHÔNG ghi đè ctx.LastResponse; lưu (POST/PUT) thì có.
/// </summary>
public sealed class PhaseSessionApi(AcceptanceContext ctx, StudentApi coach)
{
    public const string PhasesUrl = "/api/admin/phases";

    /// <summary>Thứ Ba 10/11/2026.</summary>
    public static readonly DateOnly StartDate = new(2026, 11, 10);

    /// <summary>Chữ thứ trong living doc; vị trí trong mảng = Weekday (0 = Thứ Hai … 6 = Chủ nhật).</summary>
    public const string WeekdayPattern = "(thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)";

    private static readonly string[] WeekdayNames = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"];

    public static int Weekday(string text)
    {
        var index = Array.FindIndex(WeekdayNames, n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : throw new ArgumentException($"Không hiểu thứ \"{text}\".", nameof(text));
    }

    /// <summary>Phase nháp (10/11/2026) cho học viên, lưu kèm <paramref name="sessions"/> nếu có.</summary>
    public async Task<PhaseDetailDto> CreateDraftAsync(string student, string phase, int weeks = 4, int sessionsPerWeek = 4,
        IReadOnlyList<SessionDraft>? sessions = null)
    {
        var studentId = await coach.EnsureAsync(student);
        var response = await ctx.SendJsonAsync(HttpMethod.Post, $"/api/admin/students/{studentId}/phases",
            new { name = phase, startDate = StartDate, weeks, sessionsPerWeek }, coach.AdminToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
        if (sessions is null || sessions.Count == 0)
            return created;

        var saved = await TrySaveAsync(created, sessions);
        Assert.True(saved.StatusCode == HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        return (await saved.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    public async Task<PhaseDetailDto> GetAsync(Guid id)
    {
        using var response = await SendGetAsync($"{PhasesUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>Mọi phase (chi tiết) của các học viên scenario đã tạo.</summary>
    public async Task<IReadOnlyList<PhaseDetailDto>> AllAsync()
    {
        var phases = new List<PhaseDetailDto>();
        foreach (var studentId in coach.Ids.Values)
        {
            using var response = await SendGetAsync($"/api/admin/students/{studentId}/phases");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            foreach (var item in (await response.Content.ReadFromJsonAsync<List<PhaseListItemDto>>())!)
                phases.Add(await GetAsync(item.Id));
        }
        return phases;
    }

    public async Task<PhaseDetailDto> NamedAsync(string phase) => (await AllAsync()).Single(p => p.Name == phase);

    /// <summary>"phase đó": phase duy nhất của scenario.</summary>
    public async Task<PhaseDetailDto> OnlyAsync() => Assert.Single(await AllAsync());

    public async Task<PhaseDetailDto> WithSessionAsync(string session) =>
        (await AllAsync()).Single(p => p.Sessions.Any(s => s.Name == session));

    public static SessionDraft NewSession(string? name, int? weekday = null, string? type = null,
        IReadOnlyList<SessionExerciseDraft>? exercises = null) =>
        new(null, name, type, null, null, null, weekday, exercises ?? []);

    /// <summary>Buổi đang có: giữ Id, chi tiết và dòng bài (dòng cũ giữ Id — Task 4), đặt vào <paramref name="weekday"/>.</summary>
    public static SessionDraft Draft(PhaseSessionDto s, int? weekday) =>
        new(s.Id, s.Name, s.Type, s.MuscleGroups, s.DurationMinutes, s.Note, weekday,
            s.Exercises.OrderBy(e => e.Position)
                .Select(e => new SessionExerciseDraft(e.Id, e.ExerciseId, e.Sets, e.Reps, e.Rir, null, e.RestSeconds, e.Note))
                .ToList());

    public static IReadOnlyList<PhaseSessionDto> Ordered(PhaseDetailDto phase) => phase.Sessions.OrderBy(s => s.Position).ToList();

    public Task<HttpResponseMessage> TrySaveAsync(PhaseDetailDto phase, IReadOnlyList<SessionDraft> sessions,
        int? sessionsPerWeek = null) =>
        ctx.SendJsonAsync(HttpMethod.Put, $"{PhasesUrl}/{phase.Id}", new
        {
            name = phase.Name,
            startDate = phase.StartDate,
            weeks = phase.Weeks,
            sessionsPerWeek = sessionsPerWeek ?? phase.SessionsPerWeek,
            goal = phase.Goal,
            scheduleNote = phase.ScheduleNote,
            sessions,
            version = phase.Version,
        }, coach.AdminToken);

    /// <summary>Lưu phase, giữ mọi buổi theo thứ tự, thứ của từng buổi do <paramref name="weekdayOf"/> quyết định.</summary>
    public Task<HttpResponseMessage> TryScheduleAsync(PhaseDetailDto phase, Func<PhaseSessionDto, int?> weekdayOf) =>
        TrySaveAsync(phase, Ordered(phase).Select(s => Draft(s, weekdayOf(s))).ToList());

    private async Task<HttpResponseMessage> SendGetAsync(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", coach.AdminToken);
        return await ctx.Client().SendAsync(request);
    }
}
