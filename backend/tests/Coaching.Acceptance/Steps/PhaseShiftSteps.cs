using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 4 — đề xuất lùi khi tiếp tục, lịch sử phase bị lùi, hai lần tiếp tục đồng thời (BR-f10-chuyen-phase-013, 024, 030, NFR-002). Bước
/// "coach nhận đề xuất lùi …" và "phase … đã lên lịch bắt đầu …, N tuần" Task 5 dùng lại cho gia hạn.
/// </summary>
[Binding]
public sealed class PhaseShiftSteps(AcceptanceContext ctx, PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-024: xem trước rồi gửi lại đúng đề xuất vừa xem
    [When("^coach tiếp tục phase " + Q + ", xác nhận lịch và xác nhận đề xuất lùi$")]
    public Task ResumeConfirmingShifts(string phase) => change.ResumeAsync(phase, scheduleConfirmed: true, confirmShifts: true);

    // @BR-f10-chuyen-phase-024
    [When("^coach tiếp tục phase " + Q + " và xác nhận lịch mà không xác nhận đề xuất lùi$")]
    public Task ResumeWithoutShifts(string phase) => change.ResumeAsync(phase, scheduleConfirmed: true);

    // NFR-f10-chuyen-phase-002
    [When("^hai coach cùng lúc tiếp tục phase " + Q + " và xác nhận lịch$")]
    public Task ResumeTwice(string phase) => change.ResumeConcurrentlyAsync(phase);

    // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-024: 409 kèm đề xuất lùi
    [Then("^coach nhận đề xuất lùi phase " + Q + " sang " + Q + "$")]
    public async Task GotProposal(string phase, string newStart)
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.shift_confirmation_required");
        Assert.Contains(await PhaseChangeApi.ShiftsAsync(ctx.LastResponse!), s => s.Name == phase && s.NewStart == Date(newStart));
    }

    // @BR-f10-chuyen-phase-013: số tuần giữ nguyên
    [Then("^phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$")]
    public async Task ScheduledWithWeeks(string phase, string start, int weeks)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Scheduled", Date(start), weeks), (detail.Status, detail.StartDate, detail.Weeks));
    }

    // @BR-f10-chuyen-phase-030
    [Then("^lịch sử phase " + Q + " có thêm đúng một dòng lùi ngày bắt đầu " + Q + " → " + Q + ", người xác nhận " + Q + "$")]
    public async Task ShiftedRow(string phase, string from, string to, string actor)
    {
        var row = Assert.Single(await lifecycle.HistoryAsync(phase), r => r.Action == "phase.shifted");
        Assert.Equal(((DateOnly?)Date(from), (DateOnly?)Date(to), actor), (row.PreviousStart, row.NewStart, row.ActorName));
    }

    // NFR-f10-chuyen-phase-002
    [Then("^đúng một lần tiếp tục thành công$")]
    public void ExactlyOneResumed()
    {
        Assert.Single(change.ConcurrentStatuses, s => s == HttpStatusCode.OK);
        Assert.All(change.ConcurrentStatuses.Where(s => s != HttpStatusCode.OK), s => Assert.Equal(HttpStatusCode.Conflict, s));
    }
}
