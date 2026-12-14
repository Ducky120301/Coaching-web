using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Coaching.Application.Plans;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 5 — gia hạn phase (BR-f10-chuyen-phase-008…013, 025, 029, 030, NFR-001 học viên, NFR-002 gia hạn + phát hành, NFR-003 đề xuất cũ).
/// "coach nhận đề xuất lùi …", "phase … đã lên lịch bắt đầu …, N tuần" là step của Task 4; "phase … có ngày kết thúc dự kiến …" của Task 3.
/// </summary>
[Binding]
public sealed class PhaseExtendSteps(AcceptanceContext ctx, PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseChangeApi change, StudentApi students)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static int Weeks(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    // ---------- Given ----------

    // NFR-f10-chuyen-phase-003: coach đã xem đề xuất gia hạn
    [Given("^coach đã nhận đề xuất lùi phase " + Q + " sang " + Q + " khi gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public async Task ReceivedProposal(string shifted, string newStart, string phase, string weeks) =>
        Assert.Contains((await change.ExtendPreviewAsync(phase, Weeks(weeks))).Shifts, s => s.Name == shifted && s.NewStart == Date(newStart));

    // NFR-f10-chuyen-phase-003: lịch đổi sau khi coach xem đề xuất (thu hồi qua API F06a)
    [Given("^phase " + Q + " đã được thu hồi về nháp$")]
    public async Task Unscheduled(string phase)
    {
        var response = await lifecycle.TryUnscheduleAsync(phase);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    // ---------- When ----------

    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public Task Extend(string phase, string weeks) => change.ExtendAsync(phase, Weeks(weeks));

    // @BR-f10-chuyen-phase-029
    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần với lý do " + Q + "$")]
    public Task ExtendWithReason(string phase, string weeks, string reason) => change.ExtendAsync(phase, Weeks(weeks), reason);

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-013
    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần và xác nhận đề xuất lùi$")]
    public Task ExtendConfirming(string phase, string weeks) => change.ExtendAsync(phase, Weeks(weeks), confirmShifts: true);

    [When("^coach gia hạn phase " + Q + " thêm " + Q + " tuần mà không xác nhận đề xuất lùi$")]
    public Task ExtendWithoutConfirming(string phase, string weeks) => change.ExtendAsync(phase, Weeks(weeks));

    // @BR-f14-chinh-hanh-vi-nho-023
    [When("^coach xem trước gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public Task PreviewExtend(string phase, string weeks) =>
        ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/extend-preview?weeks={weeks}", students.AdminToken);

    // @BR-f14-chinh-hanh-vi-nho-023
    [Then("^việc xem trước bị từ chối vì học viên đã kết thúc coaching$")]
    public Task PreviewRejected() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f14-chinh-hanh-vi-nho-023
    [Then("^xem trước cho ngày kết thúc dự kiến mới " + Q + "$")]
    public async Task PreviewNewEnd(string date)
    {
        Assert.Equal(HttpStatusCode.OK, ctx.LastResponse!.StatusCode);
        var preview = await ctx.LastResponse.Content.ReadFromJsonAsync<ShiftPreviewDto>();
        Assert.Equal(Date(date), preview!.NewEndDate);
    }

    // NFR-f10-chuyen-phase-001: phiên học viên gọi API admin → 403
    [When("^học viên " + Q + " gia hạn phase " + Q + " thêm " + Q + " tuần$")]
    public async Task StudentExtends(string student, string phase, string weeks)
    {
        await lifecycle.LoginStudentAsync();
        await change.ExtendAsync(phase, Weeks(weeks), accessToken: lifecycle.StudentToken);
    }

    // NFR-f10-chuyen-phase-003
    [When("^coach xác nhận đề xuất lùi đã nhận$")]
    public Task ConfirmReceived() => change.ConfirmLastExtendPreviewAsync();

    // NFR-f10-chuyen-phase-002
    [When("^coach cùng lúc gia hạn phase " + Q + " thêm " + Q + " tuần và phát hành phase " + Q + "$")]
    public Task ExtendAndPublish(string live, string weeks, string draft) => change.ExtendAndPublishConcurrentlyAsync(live, Weeks(weeks), draft);

    // ---------- Then ----------

    [Then("^phase " + Q + @" vẫn có (\d+) tuần$")]
    public async Task StillWeeks(string phase, int weeks) => Assert.Equal(weeks, (await phases.GetAsync(phase)).Weeks);

    [Then("^việc gia hạn bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.extend_not_running");

    [Then("^việc gia hạn bị từ chối vì phase vượt 52 tuần$")]
    public Task RejectedOverMax() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.extend_over_max");

    [Then("^việc gia hạn bị từ chối vì ngày kết thúc mới trước hôm nay$")]
    public Task RejectedEndPast() => phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.extend_end_past");

    // @BR-f10-chuyen-phase-025
    [Then("^việc gia hạn bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // NFR-f10-chuyen-phase-001
    [Then("^việc gia hạn bị từ chối vì không có quyền$")]
    public void RejectedForbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);

    // NFR-f10-chuyen-phase-003
    [Then("^việc gia hạn bị từ chối vì đề xuất đã cũ$")]
    public Task RejectedStale() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.shift_stale");

    // NFR-f10-chuyen-phase-002
    [Then("^đúng một trong hai thao tác thành công$")]
    public void ExactlyOneSucceeded() => Assert.Single(change.ConcurrentStatuses, s => s == HttpStatusCode.OK);

    [Then("^phase " + Q + " và phase " + Q + " không chồng ngày nhau$")]
    public async Task NoOverlap(string first, string second)
    {
        var a = await phases.GetAsync(first);
        var b = await phases.GetAsync(second);
        if (b.Status != "Draft")
            Assert.True(a.EndDate < b.StartDate || b.EndDate < a.StartDate, $"{a.StartDate}–{a.EndDate} chồng {b.StartDate}–{b.EndDate}");
    }

    // @BR-f10-chuyen-phase-029
    [Then("^lịch sử phase " + Q + @" có thêm đúng một dòng gia hạn (\d+) tuần, kết thúc " + Q + " → " + Q + ", lý do " + Q + ", người thực hiện " + Q + "$")]
    public async Task ExtendedRow(string phase, int weeks, string from, string to, string reason, string actor)
    {
        var row = Assert.Single((await lifecycle.HistoryAsync(phase)).Skip(change.HistoryBefore));
        Assert.Equal(("phase.extended", (int?)weeks, (DateOnly?)Date(from), (DateOnly?)Date(to), reason, actor),
            (row.Action, row.WeeksAdded, row.PreviousEnd, row.NewEnd, row.Reason, row.ActorName));
    }

    // @BR-f10-chuyen-phase-029: thao tác bị từ chối / không được xác nhận không ghi dòng nào
    [Then("^lịch sử phase " + Q + " không có dòng mới$")]
    public async Task NoNewHistory(string phase) => Assert.Equal(change.HistoryBefore, (await lifecycle.HistoryAsync(phase)).Count);
}
