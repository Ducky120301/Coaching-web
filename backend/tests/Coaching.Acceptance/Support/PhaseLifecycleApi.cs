using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Domain.Plans;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F06a: dựng phase cho scenario vòng đời và gọi các lệnh vòng đời (POST …/publish, …/end, …/unschedule) bằng phiên coach. Lệnh Try… ghi
/// ctx.LastResponse; đọc (StateAsync, HistoryAsync, ReadAllAsync) KHÔNG ghi. Phase nháp luôn được tạo + soạn ở <see cref="SafeStart"/> rồi
/// đặt ngày thật bằng DB — F05a chặn tạo/lưu nháp chồng ngày phase đã phát hành, mà Given của F06a cần (BR-f06a-phat-hanh-vong-doi-007).
/// </summary>
public sealed class PhaseLifecycleApi(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PlanExerciseApi planExercises,
    MenuApi menus, PhaseStateSeeder seeder)
{
    public const int FullSessionsPerWeek = 5;

    public const string Goal = "Recomp · giảm mỡ, tăng cơ";

    public static readonly DateOnly SafeStart = new(2030, 1, 7);

    public static readonly DateOnly DraftStart = new(2026, 12, 8);

    /// <summary>"đủ buổi và bài": 5 buổi/tuần, mỗi buổi một bài thư viện có video (PlanExerciseApi.EnsureExerciseAsync).</summary>
    public static readonly IReadOnlyList<(string Session, int Weekday, string Exercise)> FullSessions =
    [
        ("Push", 0, "Bench press"),
        ("Pull", 1, "Lat pulldown"),
        ("Upper", 3, "Overhead press"),
        ("Legs", 4, "Back squat"),
        ("Lower", 5, "Romanian deadlift"),
    ];

    private readonly List<HttpStatusCode> _concurrent = [];

    /// <summary>Tên phase → tên học viên sở hữu.</summary>
    public Dictionary<string, string> Owners { get; } = new();

    public PublishCheckDto? LastCheck { get; private set; }

    public string? StudentToken { get; private set; }

    public IReadOnlyList<HttpStatusCode> ConcurrentStatuses => _concurrent;

    /// <summary>NFR-f06a-phat-hanh-vong-doi-004: ngày giờ VN của đồng hồ scenario.</summary>
    public DateOnly Today => StepText.VietnamDate(ctx.Clock.GetUtcNow());

    /// <summary>
    /// Học viên (tạo nếu chưa có) + phase nháp <paramref name="phase"/> bắt đầu <paramref name="start"/>; <paramref name="full"/> = đủ buổi và
    /// bài (<see cref="FullSessions"/>) + một bữa "Bữa sáng" (Ức gà 150 g). Đặt PhaseApi.CurrentStudent / CurrentPhase.
    /// </summary>
    public async Task<PhaseDetailDto> CreateDraftAsync(string student, string phase, DateOnly start, int weeks, bool full = true,
        int sessionsPerWeek = FullSessionsPerWeek)
    {
        await students.EnsureAsync(student);
        await phases.CreateOkAsync(student, new CreatePhaseCommand(phase, SafeStart, weeks, sessionsPerWeek, Goal, null));
        Owners[phase] = student;
        if (full)
            await SaveFullContentAsync(phase);
        await seeder.SetStartAsync(phases.IdOf(phase), start);
        return await phases.GetAsync(phase);
    }

    public async Task SaveFullContentAsync(string phase)
    {
        var sessions = new List<SessionDraft>();
        foreach (var (session, weekday, exercise) in FullSessions)
            sessions.Add(PhaseSessionApi.NewSession(session, weekday,
                exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync(exercise))]));
        var meal = MenuApi.NewMeal("Bữa sáng", "07:00", "08:00", MenuApi.NewItem(await menus.EnsureFoodAsync("Ức gà", "gram"), 150m));
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = sessions, Meals = [meal] });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    /// <summary>PUT phase với danh sách buổi mới (giữ thông tin khác), Assert 200.</summary>
    public async Task SaveSessionsAsync(string phase, IReadOnlyList<SessionDraft> sessions)
    {
        var response = await phases.TrySaveAsync(phase, c => c with { Sessions = sessions });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // Seed…: tạo nháp đủ buổi rồi đặt trạng thái bằng DB; KHÔNG đọc lại qua API (tránh kích hoạt khi đọc trong Given)
    public async Task<Guid> SeedScheduledAsync(string student, string phase, DateOnly start, int weeks = 4)
    {
        var draft = await CreateDraftAsync(student, phase, start, weeks);
        await seeder.ScheduledAsync(draft.Id, start);
        return draft.Id;
    }

    public async Task<Guid> SeedRunningAsync(string student, string phase, DateOnly start, int weeks = 4)
    {
        var draft = await CreateDraftAsync(student, phase, start, weeks);
        await seeder.RunningAsync(draft.Id, start);
        return draft.Id;
    }

    /// <summary>Phase đã kết thúc ngày <paramref name="endedOn"/>; ngày bắt đầu lùi sao cho kết thúc dự kiến = <paramref name="endedOn"/>.</summary>
    public async Task<Guid> SeedEndedAsync(string student, string phase, DateOnly endedOn, int weeks = 4)
    {
        var start = endedOn.AddDays(-(7 * weeks - 1));
        var draft = await CreateDraftAsync(student, phase, start, weeks);
        await seeder.EndedAsync(draft.Id, start, endedOn);
        return draft.Id;
    }

    /// <summary>POST …/phases/{id}/{action} với version mới nhất (đọc bằng phiên coach) + <paramref name="extra"/>. Ghi ctx.LastResponse.</summary>
    public async Task<HttpResponseMessage> PostAsync(string phase, string action, Dictionary<string, object?>? extra = null,
        string? accessToken = null)
    {
        var current = await phases.GetAsync(phase);
        var body = new Dictionary<string, object?> { ["version"] = current.Version };
        foreach (var (key, value) in extra ?? new Dictionary<string, object?>())
            body[key] = value;
        return await ctx.SendJsonAsync(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/{action}", body,
            accessToken ?? students.AdminToken);
    }

    public Task<HttpResponseMessage> TryPublishAsync(string phase, bool? startToday = null, string? accessToken = null) =>
        PostAsync(phase, "publish", new Dictionary<string, object?> { ["startToday"] = startToday }, accessToken);

    public async Task<PhaseDetailDto> PublishOkAsync(string phase)
    {
        var response = await TryPublishAsync(phase);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhaseDetailDto>())!;
    }

    /// <summary>@BR-f10-chuyen-phase-002: kết luận mặc định các bước kết thúc F06a gửi (F10 bắt buộc kết luận — tech-design §7).</summary>
    public const string DefaultConclusion = "Hoàn thành phase";

    /// <summary>
    /// POST …/end { version, nextStart, reason, conclusion, nextPhaseNote } — nextStart null = không chọn; reason null = không ghi lý do
    /// (BR-f06a-phat-hanh-vong-doi-023); conclusion mặc định <see cref="DefaultConclusion"/> (null = không gửi — BR-f10-chuyen-phase-002).
    /// </summary>
    public Task<HttpResponseMessage> TryEndAsync(string phase, string? nextStart, string? reason = null, string? conclusion = DefaultConclusion,
        string? nextPhaseNote = null) =>
        PostAsync(phase, "end", new Dictionary<string, object?>
        {
            ["nextStart"] = nextStart,
            ["reason"] = reason,
            ["conclusion"] = conclusion,
            ["nextPhaseNote"] = nextPhaseNote,
        });

    /// <summary>POST …/unschedule { version } — endpoint do Task 5 thêm.</summary>
    public Task<HttpResponseMessage> TryUnscheduleAsync(string phase) => PostAsync(phase, "unschedule");

    /// <summary>NFR-f06a-phat-hanh-vong-doi-002: phát hành song song (version đọc trước), trả mã HTTP theo thứ tự tên.</summary>
    public async Task<IReadOnlyList<HttpStatusCode>> PublishConcurrentlyAsync(params string[] phaseNames)
    {
        var targets = new List<PhaseDetailDto>();
        foreach (var name in phaseNames)
            targets.Add(await phases.GetAsync(name));

        var statuses = await Task.WhenAll(targets.Select(async target =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{PhaseApi.Url}/{target.Id}/publish")
            {
                Content = JsonContent.Create(new { version = target.Version }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
            using var response = await ctx.Client().SendAsync(request);
            return response.StatusCode;
        }));
        _concurrent.Clear();
        _concurrent.AddRange(statuses);
        return statuses;
    }

    /// <summary>GET …/publish-check (When) — ghi ctx.LastResponse và <see cref="LastCheck"/>.</summary>
    public async Task<PublishCheckDto> CheckAsync(string phase)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/publish-check", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastCheck = (await response.Content.ReadFromJsonAsync<PublishCheckDto>())!;
        return LastCheck;
    }

    public async Task<IReadOnlyList<PhaseHistoryItemDto>> HistoryAsync(string phase)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{PhaseApi.Url}/{phases.IdOf(phase)}/history");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<PhaseHistoryItemDto>>())!;
    }

    /// <summary>Trạng thái phase như coach thấy khi mở phase (GET chi tiết — đường activation-on-read của Task 3).</summary>
    public Task<PhaseDetailDto> StateAsync(string phase) => phases.GetAsync(phase);

    /// <summary>@ADR-f06a-phat-hanh-vong-doi-005: coach mở màn Giáo án của mọi học viên scenario (GET danh sách — tự chuyển khi đọc, Task 3).</summary>
    public async Task ReadAllAsync()
    {
        foreach (var student in students.Ids.Keys.ToList())
            await phases.ListAsync(student);
    }

    /// <summary>NFR-f06a-phat-hanh-vong-doi-005: đăng nhập web học viên bằng một học viên mới (có mật khẩu riêng).</summary>
    public async Task LoginStudentAsync()
    {
        var (email, password) = await ctx.CreateStudentAsync();
        StudentToken = (await ctx.LoginOkAsync(email, password, "client")).AccessToken;
    }

    /// <summary>Extension "issues" của ProblemDetails phase.not_publishable (rỗng nếu không có).</summary>
    public static async Task<IReadOnlyList<PublishIssueDto>> IssuesAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("issues", out var issues)
            ? issues.Deserialize<List<PublishIssueDto>>(JsonSerializerOptions.Web)!
            : [];
    }

    /// <summary>ProblemDetails.title (câu chữ lỗi).</summary>
    public static async Task<string?> TitleAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("title", out var title) ? title.GetString() : null;
    }
}
