using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 6 — kết thúc kèm kết luận, sửa kết luận, kết luận phía học viên (BR-f10-chuyen-phase-001…007, BR-016 kết thúc sau khi tiếp tục, BR-025).
/// "phase … đã kết thúc", "… đã kết thúc, ngày kết thúc …", "việc kết thúc bị từ chối vì ngày bắt đầu phase kế tiếp không hợp lệ" là step F06a.
/// </summary>
[Binding]
public sealed class PhaseConclusionSteps(AcceptanceContext ctx, PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseStateSeeder seeder,
    PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private string? _seededNote;
    private string? _coachNote;
    private string? _readPhase;
    private HttpStatusCode? _adminReadStatus;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f10-chuyen-phase-004 (tiền đề BR-005, BR-006): học viên đăng nhập được, phase Đã kết thúc hôm nay kèm kết luận
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc với kết luận " + Q + "$")]
    public async Task EndedWithConclusion(string student, string phase, string conclusion)
    {
        await change.EnsureLoginStudentAsync(student);
        await seeder.ConclusionAsync(await lifecycle.SeedEndedAsync(student, phase, lifecycle.Today), conclusion, null);
    }

    // @BR-f10-chuyen-phase-005
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc với lý do và mục tiêu phase tiếp theo " + Q + "$")]
    public async Task EndedWithNote(string student, string phase, string note)
    {
        await change.EnsureLoginStudentAsync(student);
        await seeder.ConclusionAsync(await lifecycle.SeedEndedAsync(student, phase, lifecycle.Today), PhaseLifecycleApi.DefaultConclusion, note);
        _seededNote = note;
    }

    // @BR-f10-chuyen-phase-006: phase kết thúc trước F10
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc ngày " + Q + " chưa có kết luận$")]
    public Task EndedWithoutConclusion(string student, string phase, string endedOn) =>
        lifecycle.SeedEndedAsync(student, phase, Date(endedOn));

    // @BR-f10-chuyen-phase-004
    [Given("^coach đã sửa kết luận phase " + Q + " thành " + Q + "$")]
    public async Task AlreadyRevised(string phase, string conclusion)
    {
        var response = await change.ReviseConclusionAsync(phase, conclusion);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // ---------- When ----------

    // @BR-f10-chuyen-phase-001 @BR-f10-chuyen-phase-002
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + "$")]
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + " mà không ghi lý do và mục tiêu phase tiếp theo$")]
    public Task End(string phase, string conclusion) => change.EndAsync(phase, conclusion);

    [When("^coach kết thúc phase " + Q + " mà không có kết luận$")]
    public Task EndWithoutConclusion(string phase) => change.EndAsync(phase, null);

    // @BR-f10-chuyen-phase-003: ngày cụ thể (không phải "today"/"scheduled") cho phase kế tiếp
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + " và chọn ngày " + Q + " cho phase kế tiếp$")]
    public Task EndWithNextDate(string phase, string conclusion, string date) =>
        change.EndAsync(phase, conclusion, nextStart: Date(date).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    // @BR-f10-chuyen-phase-007
    [When("^coach kết thúc phase " + Q + " với kết luận " + Q + " và lý do, mục tiêu phase tiếp theo " + Q + "$")]
    public Task EndWithNote(string phase, string conclusion, string note) => change.EndAsync(phase, conclusion, note);

    // @BR-f10-chuyen-phase-006
    [When("^coach lưu kết luận phase " + Q + " là " + Q + "$")]
    public Task Revise(string phase, string conclusion) => change.ReviseConclusionAsync(phase, conclusion);

    [When("^coach lưu kết luận phase " + Q + " là nội dung trống$")]
    public Task ReviseBlank(string phase) => change.ReviseConclusionAsync(phase, "   ");

    // @BR-f10-chuyen-phase-004 @ADR-f10-chuyen-phase-007
    [When("^học viên " + Q + " xem tiến độ của mình$")]
    public Task StudentViewsOwn(string student) => change.MyConclusionsAsync(student);

    // @BR-f10-chuyen-phase-004: học viên khác thử đọc phase của A qua API admin (403) và chỉ nhận kết luận của chính mình
    [When("^học viên " + Q + " xem kết luận phase " + Q + " của học viên " + Q + "$")]
    public async Task OtherStudentReads(string reader, string phase, string owner)
    {
        Assert.NotEqual(reader, owner);
        _readPhase = phase;
        _adminReadStatus = (await ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}", await change.StudentTokenAsync(reader))).StatusCode;
        await change.MyConclusionsAsync(reader);
    }

    // @BR-f10-chuyen-phase-005 @ADR-f10-chuyen-phase-006: coach đọc lý do và mục tiêu phase tiếp theo trên màn tổng kết (GET …/summary)
    [When("^coach xem tổng kết phase " + Q + "$")]
    public async Task CoachViewsSummary(string phase) => _coachNote = (await change.SummaryAsync(phase)).NextPhaseNote;

    // ---------- Then ----------

    // @BR-f10-chuyen-phase-001
    [Then("^việc kết thúc bị từ chối vì phase không đang chạy hay tạm dừng$")]
    public Task RejectedNotLive() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.end_not_running");

    // @BR-f10-chuyen-phase-002
    [Then("^việc kết thúc bị từ chối vì thiếu kết luận$")]
    public Task RejectedNoConclusion() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.conclusion_required");

    // @BR-f10-chuyen-phase-003
    [Then("^phase " + Q + " vẫn đang chạy và chưa có kết luận$")]
    public async Task StillRunningWithoutConclusion(string phase)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Running", (string?)null), (detail.Status, detail.Conclusion));
    }

    [Then("^kết luận của phase " + Q + " là " + Q + "$")]
    [Then("^kết luận của phase " + Q + " vẫn là " + Q + "$")]
    public async Task ConclusionIs(string phase, string conclusion) => Assert.Equal(conclusion, (await phases.GetAsync(phase)).Conclusion);

    // @BR-f10-chuyen-phase-007
    [Then("^lý do và mục tiêu phase tiếp theo của phase " + Q + " là " + Q + "$")]
    public async Task NoteIs(string phase, string note) => Assert.Equal(note, (await phases.GetAsync(phase)).NextPhaseNote);

    // @BR-f10-chuyen-phase-004
    [Then("^học viên đó thấy kết luận " + Q + " của phase " + Q + "$")]
    public void StudentSees(string conclusion, string phase) =>
        Assert.Contains(change.LastConclusions, c => c.PhaseName == phase && c.Conclusion == conclusion);

    [Then("^việc xem bị từ chối$")]
    public void ReadRejected()
    {
        Assert.Equal(HttpStatusCode.Forbidden, _adminReadStatus);
        Assert.DoesNotContain(change.LastConclusions, c => c.PhaseName == _readPhase);
    }

    // @BR-f10-chuyen-phase-005
    [Then("^coach thấy lý do và mục tiêu phase tiếp theo " + Q + "$")]
    public void CoachSeesNote(string note) => Assert.Equal(note, _coachNote);

    [Then("^học viên đó không thấy lý do và mục tiêu phase tiếp theo của phase " + Q + "$")]
    public void StudentDoesNotSeeNote(string phase)
    {
        Assert.Contains(change.LastConclusions, c => c.PhaseName == phase);
        Assert.DoesNotContain("nextPhaseNote", change.LastConclusionsJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(_seededNote!, change.LastConclusionsJson!);
    }

    // @BR-f10-chuyen-phase-006: phản hồi PUT …/conclusion vừa gửi
    [Then("^kết luận đó ghi người sửa " + Q + " và thời điểm sửa$")]
    public async Task RevisedBy(string coach)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        var saved = (await ctx.LastResponse.Content.ReadFromJsonAsync<PhaseConclusionDto>())!;
        Assert.Equal(coach, saved.UpdatedBy);
        Assert.NotNull(saved.UpdatedAt);
    }

    [Then("^kết luận đó ghi người sửa " + Q + " và thời điểm sửa ngày " + Q + "$")]
    public async Task RevisedByOn(string coach, string date)
    {
        var saved = (await ctx.LastResponse!.Content.ReadFromJsonAsync<PhaseConclusionDto>())!;
        Assert.Equal((coach, Date(date)), (saved.UpdatedBy, StepText.VietnamDate(saved.UpdatedAt!.Value)));
    }

    [Then("^việc lưu bị từ chối vì thiếu kết luận$")]
    public Task ReviseRejected() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.conclusion_required");
}
