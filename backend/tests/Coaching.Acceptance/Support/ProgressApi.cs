using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>F08: GET tiến độ phase bằng phiên coach + dựng phase / dữ liệu cho bước tiến độ. Nhớ bản trả về gần nhất (DTO và JSON thô).</summary>
public sealed class ProgressApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, DashboardApi dashboard)
{
    /// <summary>T2 Push, T4 Pull, T5 Legs, T6 Upper, T7 Lower — thứ Ba trống (dời buổi thứ Hai sang được), có buổi thứ Sáu.</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday)> MonWedToSat =
        [("Push", 0), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];

    /// <summary>T3 → T7 — có buổi thứ Ba.</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday)> TueToSat =
        [("Push", 1), ("Pull", 2), ("Legs", 3), ("Upper", 4), ("Lower", 5)];

    public PhaseProgressDto? Last { get; private set; }

    public string? LastJson { get; private set; }

    /// <summary>"hôm nay là ngày thứ N của tuần W" → số ngày từ ngày bắt đầu phase tới hôm nay (phase dựng sau đó bắt đầu từ hôm nay − giá trị này).</summary>
    public int? DayInPhase { get; set; }

    public DateOnly Today => dashboard.Today;

    public static string Url(Guid studentId, Guid phaseId) => $"/api/admin/students/{studentId}/phases/{phaseId}/progress";

    /// <summary>Tua đồng hồ tới 00:00 giờ VN của <paramref name="date"/> nếu hôm nay còn sớm hơn.</summary>
    public async Task EnsureTodayAsync(DateOnly date)
    {
        if (Today < date)
            await students.MoveClockToAsync(TrackingSeeder.Vn(date, 0));
    }

    public async Task<PhaseProgressDto> ViewAsync(string phase, string student)
    {
        var response = await ctx.GetAsync(Url(students.Ids[student], phases.IdOf(phase)), students.AdminToken);
        LastJson = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, LastJson);
        Last = JsonSerializer.Deserialize<PhaseProgressDto>(LastJson, JsonSerializerOptions.Web)!;
        return Last;
    }

    public ProgressWeekDto Week(int number) => Last!.Weeks.Single(w => w.Number == number);

    /// <summary>Phase Đang chạy <paramref name="phase"/> của học viên (dựng nếu chưa có): MonWedToSat, chỉ số mặc định, bắt đầu hôm nay − DayInPhase (mặc định 7).</summary>
    public async Task<Guid> EnsurePhaseAsync(string student, string phase = "Phase 2")
    {
        if (dashboard.RunningPhases.TryGetValue(student, out var running) && phases.Ids.GetValueOrDefault(phase) == running)
            return running;
        await dashboard.StudentAsync(student);
        return await dashboard.RunningAsync(student, phase, Today.AddDays(-(DayInPhase ?? 7)), 4, MonWedToSat, CheckInMetrics.Default);
    }

    public async Task<DateOnly> StartOfAsync(string phase) => (await phases.GetAsync(phase)).StartDate;

    /// <summary>Ngày có buổi theo lịch tuần trong [from, to].</summary>
    public static IReadOnlyList<DateOnly> PlannedDays(IReadOnlyList<(string Session, int Weekday)> sessions, DateOnly from, DateOnly to)
    {
        var days = new List<DateOnly>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            if (sessions.Any(s => s.Weekday == PhaseSession.WeekdayOf(day)))
                days.Add(day);
        }
        return days;
    }

    /// <summary>"10.000" → 10000; "72,5" → 72.5.</summary>
    public static decimal Number(string text) =>
        decimal.Parse(text.Trim().Replace(".", "", StringComparison.Ordinal).Replace(",", ".", StringComparison.Ordinal), CultureInfo.InvariantCulture);

    /// <summary>Phase 1: thứ Hai 05/10/2026, 4 tuần, kết thúc 01/11 (mọi tuần đã qua).</summary>
    public static readonly DateOnly FirstStart = new(2026, 10, 5);

    /// <summary>Phase 2: thứ Hai 02/11/2026, đang chạy; hôm nay 16/11 → đã bắt đầu 3 tuần, buổi dự kiến tới hôm qua = 2 tuần × 5 = 10.</summary>
    public static readonly DateOnly SecondStart = new(2026, 11, 2);

    public IReadOnlyList<ActivityDto>? LastActivities { get; private set; }

    /// <summary>Phase 1 Đã kết thúc + Phase 2 Đang chạy (cùng lịch MonWedToSat, chỉ số mặc định), hôm nay ≥ 16/11/2026. Trả (Id phase 1, Id phase 2).</summary>
    public async Task<(Guid First, Guid Second)> TwoPhasesAsync(string student)
    {
        await dashboard.StudentAsync(student);
        var first = await dashboard.EndedAsync(student, "Phase 1", FirstStart, 4, FirstStart.AddDays(27), MonWedToSat, CheckInMetrics.Default);
        var second = await dashboard.RunningAsync(student, "Phase 2", SecondStart, 4, MonWedToSat, CheckInMetrics.Default);
        await EnsureTodayAsync(SecondStart.AddDays(14));
        return (first, second);
    }

    public async Task<IReadOnlyList<ActivityDto>> ActivitiesAsync(string student)
    {
        var response = await ctx.GetAsync($"/api/admin/students/{students.Ids[student]}/activities", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastActivities = (await response.Content.ReadFromJsonAsync<List<ActivityDto>>())!;
        return LastActivities;
    }
}
