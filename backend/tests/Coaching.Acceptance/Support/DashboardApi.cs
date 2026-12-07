using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F08: GET /api/admin/dashboard bằng phiên coach + dựng học viên / phase cho bước dashboard và tiến độ. Phase dựng qua API (nháp + nội dung) rồi đặt
/// trạng thái bằng PhaseStateSeeder. Nhớ phase đang chạy và review theo học viên.
/// </summary>
public sealed class DashboardApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises,
    PhaseStateSeeder seeder, TrackingSeeder tracking)
{
    public const string Url = "/api/admin/dashboard";

    /// <summary>"Học viên đó" khi scenario chưa nói tới học viên nào (living doc BR-017 chỉ nêu tên ở bước Then).</summary>
    public const string DefaultStudent = "Hoàng Minh Đức";

    public const string DefaultExercise = "Bench press";

    /// <summary>Lịch tuần đủ buổi của F06a: T2 Push, T3 Pull, T5 Upper, T6 Legs, T7 Lower — Chủ nhật nghỉ.</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday)> FullWeek =
        PhaseLifecycleApi.FullSessions.Select(s => (s.Session, s.Weekday)).ToList();

    public DashboardDto? Last { get; private set; }

    /// <summary>Phase Đang chạy dựng gần nhất cho mỗi học viên — review / nhật ký gắn vào đây.</summary>
    public Dictionary<string, Guid> RunningPhases { get; } = new();

    /// <summary>Review đã dựng theo (học viên, tuần).</summary>
    public Dictionary<(string Student, int Week), Guid> Reviews { get; } = new();

    public DateOnly Today => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    public string ThatStudent => phases.CurrentStudent ?? DefaultStudent;

    public async Task<DashboardDto> ViewAsync(string? q = null, string? status = null, string? phase = null, string? group = null)
    {
        var query = new List<string>();
        if (q is not null)
            query.Add($"q={Uri.EscapeDataString(q)}");
        if (status is not null)
            query.Add($"status={status}");
        if (phase is not null)
            query.Add($"phase={phase}");
        if (group is not null)
            query.Add($"group={group}");
        var url = query.Count == 0 ? Url : $"{Url}?{string.Join('&', query)}";
        var response = await ctx.GetAsync(url, students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        Last = (await response.Content.ReadFromJsonAsync<DashboardDto>())!;
        return Last;
    }

    public DashboardRowDto? RowOf(string fullName) =>
        (Last ?? throw new InvalidOperationException("Scenario chưa xem việc cần xử lý.")).Rows.SingleOrDefault(r => r.FullName == fullName);

    public DashboardRowDto Row(string fullName) =>
        RowOf(fullName) ?? throw new InvalidOperationException($"Việc cần xử lý không có dòng của học viên \"{fullName}\".");

    /// <summary>Học viên (tạo nếu chưa có), đặt "học viên đó"; mặc định kích hoạt tài khoản.</summary>
    public async Task<Guid> StudentAsync(string fullName, bool activated = true)
    {
        var id = await students.EnsureAsync(fullName);
        phases.CurrentStudent = fullName;
        if (activated)
            await tracking.ActivateAsync(id);
        return id;
    }

    /// <summary>Phase Nháp với buổi theo thứ (mỗi buổi một bài <see cref="DefaultExercise"/>), chỉ số check-in và chỉ tiêu; ngày bắt đầu đặt bằng DB.</summary>
    public async Task<Guid> DraftAsync(string student, string phase, DateOnly start, int weeks, IReadOnlyList<(string Session, int Weekday)> sessions,
        CheckInMetric metrics, TargetsCommand? targets = null)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student,
            new CreatePhaseCommand(phase, PhaseLifecycleApi.SafeStart, weeks, Math.Clamp(sessions.Count, 1, 7), null, null));
        var exerciseId = await planExercises.EnsureExerciseAsync(DefaultExercise);
        var drafts = sessions
            .Select(s => PhaseSessionApi.NewSession(s.Session, s.Weekday, exercises: [PlanExerciseApi.NewRow(exerciseId)]))
            .ToList();
        var codes = CheckInMetrics.Order.Where(m => metrics.HasFlag(m)).Select(m => (string?)m.ToString()).ToList();
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = drafts, CheckInMetrics = codes, Targets = targets });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var id = phases.IdOf(phase);
        await seeder.SetStartAsync(id, start);
        return id;
    }

    public async Task<Guid> RunningAsync(string student, string phase, DateOnly start, int weeks, IReadOnlyList<(string Session, int Weekday)> sessions,
        CheckInMetric metrics, TargetsCommand? targets = null)
    {
        var id = await DraftAsync(student, phase, start, weeks, sessions, metrics, targets);
        await seeder.RunningAsync(id, start);
        RunningPhases[student] = id;
        return id;
    }

    public async Task<Guid> EndedAsync(string student, string phase, DateOnly start, int weeks, DateOnly endedOn,
        IReadOnlyList<(string Session, int Weekday)> sessions, CheckInMetric metrics)
    {
        var id = await DraftAsync(student, phase, start, weeks, sessions, metrics);
        await seeder.EndedAsync(id, start, endedOn);
        return id;
    }

    /// <summary>Một buổi vào thứ của hôm nay — không có buổi dự kiến hôm qua và hôm kia.</summary>
    public IReadOnlyList<(string Session, int Weekday)> QuietSessions() => [("Push", PhaseSession.WeekdayOf(Today))];
}
