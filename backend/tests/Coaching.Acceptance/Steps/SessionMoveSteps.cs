using System.Net;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 6 — học viên dời buổi (BR-f11-hom-nay-lich-dinh-duong-011…020, NFR-f11-hom-nay-lich-dinh-duong-001, NFR-f11-hom-nay-lich-dinh-duong-003).
/// Task 7 thêm Then sau khi coach tạm dừng phase (BR-f11-hom-nay-lich-dinh-duong-021). Phase của When = phase hiện tại của học viên
/// (GET /api/client/me/today → phase.id), trừ câu "của học viên …".
/// </summary>
[Binding]
public sealed class SessionMoveSteps(AcceptanceContext ctx, MyPlanApi myPlan, PhaseApi phases, StudentApi students)
{
    private const string Q = @"""([^""]*)""";
    private const string W = "(thứ Hai|thứ Ba|thứ Tư|thứ Năm|thứ Sáu|thứ Bảy|Chủ nhật)";

    private static readonly IReadOnlyDictionary<string, (HttpStatusCode Status, string Code)> Reasons =
        new Dictionary<string, (HttpStatusCode, string)>
        {
            ["phase không đang chạy"] = (HttpStatusCode.Conflict, "session_move.phase_not_running"),
            ["buổi đã có nhật ký"] = (HttpStatusCode.Conflict, "session_move.logged"),
            ["ngày mới khác tuần, cần liên hệ coach"] = (HttpStatusCode.BadRequest, "session_move.other_week"),
            ["ngày mới đã qua"] = (HttpStatusCode.BadRequest, "session_move.past_day"),
            ["ngày mới sau ngày kết thúc dự kiến của phase"] = (HttpStatusCode.BadRequest, "session_move.after_end"),
            ["ngày đó đã có buổi"] = (HttpStatusCode.Conflict, "session_move.day_taken"),
            ["ngày đó đã có nhật ký"] = (HttpStatusCode.Conflict, "session_move.day_logged"),
            ["học viên đã kết thúc coaching"] = (HttpStatusCode.Conflict, "session_move.coaching_ended"),
        };

    private HttpResponseMessage? _last;
    private IReadOnlyList<(HttpStatusCode Status, string? Code, string Body)> _concurrent = [];

    /// <summary>Phase của lần dời gần nhất (Task 7 dùng để xem lại lịch).</summary>
    public Guid? LastPhaseId { get; private set; }

    /// <summary>Học viên gửi lần dời gần nhất (null = "học viên đó").</summary>
    public string? LastStudent { get; private set; }

    // ---------- Given ----------

    // @BR-f11-hom-nay-lich-dinh-duong-016: ngày đích đã có buổi theo lịch — thêm buổi vào thứ của ngày đó bằng phiên bản hiệu lực từ ngày mai (phase dựng DB đã có Bản 1 hiệu lực ngày bắt đầu = hôm nay nên không trùng ngày) (Task 4/5
    // không bind câu này; dòng Examples: thứ Năm "03/12/2026" có buổi "Legs" theo lịch)
    [Given("^" + W + " " + Q + " có buổi " + Q + " theo lịch$")]
    public async Task ScheduledOn(string weekday, string date, string session)
    {
        var slot = PhaseSession.WeekdayOf(StepText.ParseDate(date));
        await myPlan.CreateVersionAsync(await CurrentPhaseIdAsync(), myPlan.Today.AddDays(1), content =>
        {
            var template = content.Sessions.First(s => s.Weekday is not null);
            return content with
            {
                Sessions = [.. content.Sessions.Where(s => s.Weekday != slot), template with { Id = Guid.NewGuid(), Name = session, Weekday = slot }],
                SessionsPerWeek = Math.Min(7, content.SessionsPerWeek + 1),
            };
        });
    }

    // ---------- When ----------

    // @BR-f11-hom-nay-lich-dinh-duong-011 … @BR-f11-hom-nay-lich-dinh-duong-020: POST …/session-moves { from, to } bằng token học viên
    [When("^học viên dời buổi " + Q + " " + W + " " + Q + " sang " + W + " " + Q + "$")]
    public async Task Move(string session, string fromDay, string from, string toDay, string to)
    {
        var phaseId = await CurrentPhaseIdAsync();
        await myPlan.SnapshotMovesAsync(phaseId);
        _last = await PostMoveAsync(phaseId, StepText.ParseDate(from), StepText.ParseDate(to), null);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên dời buổi trong phase của học viên khác → phase coi như không tồn tại (404)
    [When("^học viên " + Q + " dời buổi " + Q + " " + W + " " + Q + " của học viên " + Q + " sang " + W + " " + Q + "$")]
    public async Task MoveOthers(string actor, string session, string fromDay, string from, string owner, string toDay, string to)
    {
        var phaseId = (await phases.ListAsync(owner)).Single(p => p.Status is "Running" or "Paused").Id;
        await myPlan.SnapshotMovesAsync(phaseId);
        _last = await PostMoveAsync(phaseId, StepText.ParseDate(from), StepText.ParseDate(to), actor);
    }

    // NFR-f11-hom-nay-lich-dinh-duong-003: hai lần dời gửi đồng thời vào cùng một ngày
    [When("^học viên cùng lúc dời buổi " + Q + " " + W + " và buổi " + Q + " " + W + " sang " + W + " " + Q + "$")]
    public async Task MoveConcurrently(string first, string firstDay, string second, string secondDay, string toDay, string to)
    {
        var target = StepText.ParseDate(to);
        var phaseId = await CurrentPhaseIdAsync();
        await myPlan.SnapshotMovesAsync(phaseId);
        // token lấy MỘT lần trước khi gửi song song — không đăng nhập (ghi ctx.Tokens / ctx.LastResponse dùng chung) trong từng task
        var token = await myPlan.TokenAsync();
        LastPhaseId = phaseId;
        LastStudent = null;
        var url = $"/api/client/me/phases/{phaseId}/session-moves";
        var responses = await Task.WhenAll(
            myPlan.SendWithTokenAsync(HttpMethod.Post, url, MoveBody(DayOfSameWeek(target, firstDay), target), token),
            myPlan.SendWithTokenAsync(HttpMethod.Post, url, MoveBody(DayOfSameWeek(target, secondDay), target), token));
        ctx.LastResponse = responses[^1]; // xác định sau khi cả hai xong
        var results = new List<(HttpStatusCode, string?, string)>();
        foreach (var response in responses)
        {
            var body = await response.Content.ReadAsStringAsync();
            results.Add((response.StatusCode, response.IsSuccessStatusCode ? null : await StudentApi.ErrorCodeAsync(response), body));
        }
        _concurrent = results;
    }

    // ---------- Then ----------

    // @BR-f11-hom-nay-lich-dinh-duong-011 … @BR-f11-hom-nay-lich-dinh-duong-020: lệnh dời bị từ chối đúng lý do (mã tech-design §3)
    [Then("^việc dời bị từ chối vì (phase không đang chạy|buổi đã có nhật ký|ngày mới khác tuần, cần liên hệ coach|ngày mới đã qua|ngày mới sau ngày kết thúc dự kiến của phase|ngày đó đã có buổi|ngày đó đã có nhật ký|học viên đã kết thúc coaching)$")]
    public async Task Rejected(string reason)
    {
        var (status, code) = Reasons[reason];
        Assert.NotNull(_last);
        var body = await _last!.Content.ReadAsStringAsync();
        Assert.True(_last.StatusCode == status, $"{(int)_last.StatusCode}: {body}");
        Assert.Equal(code, await StudentApi.ErrorCodeAsync(_last));
    }

    // @BR-f14-chinh-hanh-vi-nho-007: câu báo (title của ProblemDetails) của lần dời gần nhất
    [Then("^học viên được báo " + Q + "$")]
    public async Task Told(string message)
    {
        Assert.NotNull(_last);
        using var json = JsonDocument.Parse(await _last!.Content.ReadAsStringAsync());
        Assert.Equal(message, json.RootElement.GetProperty("title").GetString());
    }

    // NFR-f11-hom-nay-lich-dinh-duong-003: đúng một 204, lần còn lại 409 session_move.day_taken
    [Then("^đúng một lần dời thành công, lần còn lại bị từ chối vì ngày đó đã có buổi$")]
    public void ExactlyOneMoved()
    {
        var detail = string.Join(" | ", _concurrent.Select(r => $"{(int)r.Status}: {r.Body}"));
        Assert.True(_concurrent.Count == 2, detail);
        Assert.True(_concurrent.Count(r => r.Status == HttpStatusCode.NoContent) == 1, detail);
        Assert.True(_concurrent.Count(r => r.Status == HttpStatusCode.Conflict && r.Code == "session_move.day_taken") == 1, detail);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-020: học viên Đã kết thúc coaching vẫn xem được giáo án (GET lịch tuần 1 → 200)
    [Then("^học viên vẫn xem được giáo án phase " + Q + "$")]
    public async Task StillSeesPlan(string phase)
    {
        var phaseId = LastPhaseId ?? phases.IdOf(phase);
        var response = await myPlan.TryWeekAsync(phaseId, 1);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // @BR-f11-hom-nay-lich-dinh-duong-021: lần dời huỷ → buổi về ngày gốc, ngày mới không còn buổi (lịch học viên)
    [Then("^buổi " + Q + " trở về " + W + " " + Q + " và " + W + " " + Q + " không có buổi$")]
    public async Task SessionBackToOrigin(string session, string originDay, string origin, string movedDay, string moved)
    {
        var phaseId = PhaseOfStudent();
        Assert.Contains((await myPlan.DayAsync(phaseId, StepText.ParseDate(origin))).Sessions, s => s.Name == session);
        Assert.Empty((await myPlan.DayAsync(phaseId, StepText.ParseDate(moved))).Sessions);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-021: lần dời đã qua (trước ngày tạm dừng) giữ nguyên
    [Then("^buổi " + Q + " của tuần (\\d+) vẫn vào " + W + " " + Q + "$")]
    public async Task SessionStillMoved(string session, int weekNumber, string weekday, string date)
    {
        var view = await myPlan.WeekAsync(PhaseOfStudent(), weekNumber);
        var days = view.Days.Where(d => d.Sessions.Any(s => s.Name == session)).Select(d => d.Date).ToList();
        Assert.Equal([StepText.ParseDate(date)], days);
    }

    /// <summary>Hai scenario chỉ có lần dời dựng sẵn (Given Task 4) — LastPhaseId null nên lấy "phase đó" của PhaseApi.</summary>
    private Guid PhaseOfStudent() => LastPhaseId ?? phases.IdOf(phases.Phase);

    /// <summary>
    /// @BR-f11-hom-nay-lich-dinh-duong-019: coach thấy buổi ở ngày mới qua tiến độ phase (API admin) — tiến độ đếm buổi dự kiến tới HÔM QUA nên số buổi
    /// dự kiến khi hôm nay là ngày sau <paramref name="date"/> lớn hơn khi hôm nay là <paramref name="date"/> đúng 1 ⇔ có một buổi dự kiến vào
    /// <paramref name="date"/>. Tiến độ không trả tên buổi theo ngày; tên đã được kiểm ở lịch tuần của học viên (BR-f11-hom-nay-lich-dinh-duong-017).
    /// </summary>
    [Then("^coach thấy buổi " + Q + " của học viên đó dự kiến vào " + W + " " + Q + "$")]
    public async Task CoachSeesMovedSession(string session, string weekday, string date)
    {
        var day = StepText.ParseDate(date);
        Assert.NotNull(LastPhaseId);
        var studentId = students.Ids[myPlan.Me];
        var before = await PlannedUntilYesterdayAsync(studentId, LastPhaseId!.Value, day);
        var after = await PlannedUntilYesterdayAsync(studentId, LastPhaseId.Value, day.AddDays(1));
        Assert.Equal(1, after - before);
    }

    // ---------- helpers ----------

    private async Task<Guid> CurrentPhaseIdAsync()
    {
        var today = await myPlan.TodayAsync();
        Assert.NotNull(today.Phase);
        return today.Phase!.Id;
    }

    private static Dictionary<string, object?> MoveBody(DateOnly from, DateOnly to) => new() { ["from"] = from, ["to"] = to };

    private async Task<HttpResponseMessage> PostMoveAsync(Guid phaseId, DateOnly from, DateOnly to, string? student)
    {
        LastPhaseId = phaseId;
        LastStudent = student;
        var response = await myPlan.SendAsync(HttpMethod.Post, $"/api/client/me/phases/{phaseId}/session-moves",
            MoveBody(from, to), student);
        ctx.LastResponse = response;
        return response;
    }

    /// <summary>Ngày có thứ <paramref name="weekday"/> trong tuần lịch (Thứ Hai → Chủ nhật) chứa <paramref name="anchor"/>.</summary>
    private static DateOnly DayOfSameWeek(DateOnly anchor, string weekday)
    {
        string[] names = ["thứ Hai", "thứ Ba", "thứ Tư", "thứ Năm", "thứ Sáu", "thứ Bảy", "Chủ nhật"];
        var monday = anchor.AddDays(-(((int)anchor.DayOfWeek + 6) % 7));
        return monday.AddDays(Array.IndexOf(names, weekday));
    }

    /// <summary>Tổng buổi dự kiến (tới hôm qua) của phase khi hôm nay là <paramref name="today"/> — tua đồng hồ tới đó (chỉ tiến) rồi đọc tiến độ.</summary>
    private async Task<int> PlannedUntilYesterdayAsync(Guid studentId, Guid phaseId, DateOnly today)
    {
        if (StepText.VietnamDate(ctx.Clock.GetUtcNow()) < today)
            await students.MoveClockToAsync(TrackingSeeder.Vn(today, 0));
        if (students.AdminToken is null)
            await students.LoginCoachAsync();
        var response = await ctx.GetAsync(ProgressApi.Url(studentId, phaseId), students.AdminToken);
        var json = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, json);
        var progress = JsonSerializer.Deserialize<PhaseProgressDto>(json, JsonSerializerOptions.Web)!;
        return progress.Weeks.Sum(w => w.Sessions.Planned);
    }
}
