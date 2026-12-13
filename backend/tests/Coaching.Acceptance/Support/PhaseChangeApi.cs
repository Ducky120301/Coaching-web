using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Coaching.Infrastructure.Identity;
using Coaching.Domain.Students;
using Coaching.Domain.Common;
using Coaching.Application.Client.Queries;
using Coaching.Application.Common;
using Coaching.Application.Auth;
using Coaching.Application.Abstractions;
using Coaching.Domain.Plans;
using Coaching.Application.Plans;
using Coaching.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coaching.Acceptance.Support;

/// <summary>
/// F10: lệnh tạm dừng / tiếp tục / gia hạn / kết thúc kèm kết luận bằng phiên coach (hoặc token khác). Lệnh ghi ctx.LastResponse (qua
/// PhaseLifecycleApi.PostAsync); trước lệnh nhớ số dòng lịch sử của phase để Then "không có dòng mới".
/// </summary>
public sealed class PhaseChangeApi(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, AccountApi accounts, PhaseApi phases, StudentApi students)
{
    private string? _otherCoachToken;

    /// <summary>Số dòng lịch sử của phase vừa nhận lệnh, đọc ngay trước lệnh.</summary>
    public int HistoryBefore { get; private set; }

    public async Task RememberHistoryAsync(string phase) => HistoryBefore = (await lifecycle.HistoryAsync(phase)).Count;

    /// <summary>@BR-f10-chuyen-phase-019: lịch xem trước của lần tiếp tục gần nhất (null nếu phase không tạm dừng).</summary>
    public ResumePreviewDto? LastResumePreview { get; private set; }

    /// <summary>GET …/resume-preview bằng phiên coach; phase không tạm dừng (409) → null.</summary>
    public async Task<ResumePreviewDto?> ResumePreviewAsync(string phase)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/resume-preview", students.AdminToken);
        return response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<ResumePreviewDto>() : null;
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-019 @BR-f10-chuyen-phase-024: xem trước lịch rồi POST …/resume { scheduleConfirmed, shifts } — shifts = đề xuất lùi vừa
    /// xem khi <paramref name="confirmShifts"/>, ngược lại rỗng. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> ResumeAsync(string phase, bool scheduleConfirmed, bool confirmShifts = false)
    {
        LastResumePreview = await ResumePreviewAsync(phase);
        await RememberHistoryAsync(phase);
        var shifts = confirmShifts && LastResumePreview is not null
            ? LastResumePreview.Shifts.Select(s => (object)new { phaseId = s.PhaseId, newStart = s.NewStart }).ToList()
            : [];
        return await lifecycle.PostAsync(phase, "resume",
            new Dictionary<string, object?> { ["scheduleConfirmed"] = scheduleConfirmed, ["shifts"] = shifts });
    }

    /// <summary>NFR-f10-chuyen-phase-002: mã HTTP của các lệnh song song gần nhất.</summary>
    public IReadOnlyList<HttpStatusCode> ConcurrentStatuses { get; private set; } = [];

    /// <summary>NFR-f10-chuyen-phase-002: hai lệnh tiếp tục song song cùng version (đã xác nhận lịch, không lùi phase nào).</summary>
    public async Task ResumeConcurrentlyAsync(string phase)
    {
        var current = await phases.GetAsync(phase);
        ConcurrentStatuses = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{PhaseApi.Url}/{current.Id}/resume")
            {
                Content = JsonContent.Create(new { version = current.Version, scheduleConfirmed = true, shifts = Array.Empty<object>() }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
            using var response = await ctx.Client().SendAsync(request);
            return response.StatusCode;
        }));
    }

    /// <summary>@ADR-f10-chuyen-phase-003: extension "shifts" của ProblemDetails (đề xuất lùi).</summary>
    public static async Task<IReadOnlyList<ShiftItemDto>> ShiftsAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("shifts", out var shifts)
            ? shifts.Deserialize<List<ShiftItemDto>>(JsonSerializerOptions.Web)!
            : [];
    }

    /// <summary>@BR-f10-chuyen-phase-021: ngày có buổi của phase theo Phase.SessionOn (đọc aggregate qua repository của host, không qua API).</summary>
    public async Task<IReadOnlyList<DateOnly>> SessionDatesAsync(string phase)
    {
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var id = phases.IdOf(phase);
        var coachId = await sp.GetRequiredService<AppDbContext>().Phases.Where(p => p.Id == id).Select(p => p.CoachId).SingleAsync();
        var loaded = await sp.GetRequiredService<IPhaseRepository>().GetAsync(id, coachId)
            ?? throw new InvalidOperationException($"Không có phase {phase}.");
        var days = new List<DateOnly>();
        for (var day = loaded.StartDate; day <= loaded.EndDate; day = day.AddDays(1))
        {
            if (loaded.SessionOn(day) is not null)
                days.Add(day);
        }
        return days;
    }

    // @BR-f10-chuyen-phase-014: POST …/pause { version, reason }
    public async Task<HttpResponseMessage> PauseAsync(string phase, string? reason = null, string? accessToken = null)
    {
        await RememberHistoryAsync(phase);
        return await lifecycle.PostAsync(phase, "pause", new Dictionary<string, object?> { ["reason"] = reason }, accessToken);
    }

    /// <summary>NFR-f10-chuyen-phase-001: token của một coach không phụ trách học viên (tạo một lần mỗi scenario).</summary>
    public async Task<string> OtherCoachTokenAsync()
    {
        if (_otherCoachToken is not null)
            return _otherCoachToken;
        var email = $"coach-{Guid.NewGuid():N}@acceptance.local";
        await accounts.CreateCoachAccountAsync(email);
        _otherCoachToken = (await ctx.LoginOkAsync(email, "Coach@12345", "admin")).AccessToken;
        return _otherCoachToken;
    }

    private (string Phase, int Weeks)? _previewed;

    /// <summary>@BR-f10-chuyen-phase-012: đề xuất gia hạn coach vừa xem (GET …/extend-preview).</summary>
    public ShiftPreviewDto? LastExtendPreview { get; private set; }

    public async Task<ShiftPreviewDto> ExtendPreviewAsync(string phase, int weeks)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/extend-preview?weeks={weeks}", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastExtendPreview = (await response.Content.ReadFromJsonAsync<ShiftPreviewDto>())!;
        _previewed = (phase, weeks);
        return LastExtendPreview;
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-008 @BR-f10-chuyen-phase-012: POST …/extend { weeks, reason, shifts } — <paramref name="confirmShifts"/> = xem trước rồi gửi lại
    /// đúng đề xuất; ngược lại shifts rỗng. Ghi ctx.LastResponse.
    /// </summary>
    public async Task<HttpResponseMessage> ExtendAsync(string phase, int weeks, string? reason = null, bool confirmShifts = false,
        string? accessToken = null)
    {
        var shifts = confirmShifts ? (await ExtendPreviewAsync(phase, weeks)).Shifts : [];
        return await PostExtendAsync(phase, weeks, reason, shifts, accessToken);
    }

    /// <summary>NFR-f10-chuyen-phase-003: gửi lại đúng đề xuất đã xem trước đó (kể cả khi lịch đã đổi).</summary>
    public Task<HttpResponseMessage> ConfirmLastExtendPreviewAsync() =>
        PostExtendAsync(_previewed!.Value.Phase, _previewed.Value.Weeks, null, LastExtendPreview!.Shifts, null);

    /// <summary>NFR-f10-chuyen-phase-002: gia hạn (không xác nhận lùi) và phát hành song song, cùng version đọc trước.</summary>
    public async Task ExtendAndPublishConcurrentlyAsync(string live, int weeks, string draft)
    {
        var extendTarget = await phases.GetAsync(live);
        var publishTarget = await phases.GetAsync(draft);
        ConcurrentStatuses = await Task.WhenAll(
            SendAsync($"{PhaseApi.Url}/{extendTarget.Id}/extend", new { version = extendTarget.Version, weeks, shifts = Array.Empty<object>() }),
            SendAsync($"{PhaseApi.Url}/{publishTarget.Id}/publish", new { version = publishTarget.Version }));
    }

    private async Task<HttpStatusCode> SendAsync(string url, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", students.AdminToken);
        using var response = await ctx.Client().SendAsync(request);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> PostExtendAsync(string phase, int weeks, string? reason, IReadOnlyList<ShiftItemDto> shifts,
        string? accessToken)
    {
        await RememberHistoryAsync(phase);
        return await lifecycle.PostAsync(phase, "extend", new Dictionary<string, object?>
        {
            ["weeks"] = weeks,
            ["reason"] = reason,
            ["shifts"] = shifts.Select(s => new { phaseId = s.PhaseId, newStart = s.NewStart }).ToList(),
        }, accessToken);
    }

    private readonly Dictionary<string, (string Email, string Password)> _logins = new();

    /// <summary>@ADR-f10-chuyen-phase-007: phản hồi thô (JSON) và danh sách kết luận của lần GET /api/client/me/phase-conclusions gần nhất.</summary>
    public string? LastConclusionsJson { get; private set; }

    public IReadOnlyList<MyPhaseConclusionDto> LastConclusions { get; private set; } = [];

    /// <summary>
    /// @BR-f10-chuyen-phase-004: học viên đăng nhập được mang đúng họ tên (StudentApi.Ids[họ tên]) — gọi TRƯỚC khi tạo phase cho học viên đó.
    /// Tạo như AcceptanceContext.CreateStudentAsync (tài khoản có mật khẩu + hồ sơ Student Đã kích hoạt của coach admin).
    /// </summary>
    public async Task EnsureLoginStudentAsync(string fullName)
    {
        if (_logins.ContainsKey(fullName))
            return;
        Assert.False(students.Ids.ContainsKey(fullName), $"Học viên {fullName} đã được tạo mà không có mật khẩu.");
        var email = $"hv-{Guid.NewGuid():N}@acceptance.local";
        const string password = "Student@123";
        await using var scope = ctx.Host.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, Roles.Student)).Succeeded);
        var db = sp.GetRequiredService<AppDbContext>();
        var adminEmail = Email.Create(AcceptanceContext.AdminEmail);
        var coach = await db.Coaches.SingleAsync(c => c.Email == adminEmail);
        var now = sp.GetRequiredService<IClock>().UtcNow;
        var student = Student.Create(coach.Id, user.Id, fullName, Email.Create(email), now);
        student.Activate(now);
        db.Students.Add(student);
        await db.SaveChangesAsync();
        students.Ids[fullName] = student.Id;
        _logins[fullName] = (email, password);
    }

    public async Task<string> StudentTokenAsync(string fullName)
    {
        await EnsureLoginStudentAsync(fullName);
        var (email, password) = _logins[fullName];
        return (await ctx.LoginOkAsync(email, password, "client")).AccessToken;
    }

    // @ADR-f10-chuyen-phase-007 @BR-f10-chuyen-phase-004
    public async Task MyConclusionsAsync(string fullName)
    {
        var response = await ctx.GetAsync("/api/client/me/phase-conclusions", await StudentTokenAsync(fullName));
        LastConclusionsJson = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, LastConclusionsJson);
        LastConclusions = JsonSerializer.Deserialize<List<MyPhaseConclusionDto>>(LastConclusionsJson, JsonSerializerOptions.Web)!;
    }

    // @BR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-007: POST …/end kèm kết luận (null = không gửi) và lý do / mục tiêu phase tiếp theo
    public Task<HttpResponseMessage> EndAsync(string phase, string? conclusion, string? nextPhaseNote = null, string? nextStart = null) =>
        lifecycle.TryEndAsync(phase, nextStart, conclusion: conclusion, nextPhaseNote: nextPhaseNote);

    // @BR-f10-chuyen-phase-006: PUT …/conclusion
    public Task<HttpResponseMessage> ReviseConclusionAsync(string phase, string? conclusion) =>
        ctx.SendJsonAsync(HttpMethod.Put, $"{PhaseApi.Url}/{phases.IdOf(phase)}/conclusion", new { conclusion }, students.AdminToken);

    /// <summary>@ADR-f10-chuyen-phase-006: dữ liệu màn tổng kết lần đọc gần nhất.</summary>
    public PhaseSummaryDto? LastSummary { get; private set; }

    public async Task<PhaseSummaryDto> SummaryAsync(string phase)
    {
        var response = await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/summary", students.AdminToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        LastSummary = (await response.Content.ReadFromJsonAsync<PhaseSummaryDto>())!;
        return LastSummary;
    }
}
