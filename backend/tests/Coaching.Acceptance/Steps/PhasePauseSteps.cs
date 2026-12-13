using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 2 — tạm dừng phase, phase sống chặn tự chạy / phát hành, trạng thái coaching (BR-f10-chuyen-phase-014…017, 025, 026, NFR-001 coach
/// khác). Tiền đề trạng thái dựng bằng PhaseStateSeeder (không ghi lịch sử).
/// </summary>
[Binding]
public sealed class PhasePauseSteps(AcceptanceContext ctx, PhaseApi phases, StudentApi students, PhaseLifecycleApi lifecycle,
    PhaseStateSeeder seeder, PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f10-chuyen-phase-014 (tiền đề BR-001, 008, 013, 016…025, NFR-002): phase Đang chạy đã dựng → Tạm dừng từ ngày nêu
    [Given("^phase " + Q + " đã tạm dừng từ " + Q + "$")]
    [Given("^phase " + Q + " đã tạm dừng từ " + Q + " và chưa tiếp tục$")]
    public Task PausedFrom(string phase, string from) => seeder.PausedAsync(phases.IdOf(phase), Date(from));

    // @BR-f10-chuyen-phase-025: "học viên đó đã kết thúc coaching" dùng binding có sẵn PhaseDraftSteps.ThatStudentEnded (F05a) — không khai lại (Ambiguous)

    // @BR-f10-chuyen-phase-026
    [Given("^học viên " + Q + " đang coaching, có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$")]
    public async Task ActiveWithRunning(string student, string phase, string start, int weeks)
    {
        await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);
        Assert.Equal("Active", (await students.GetAsync(student)).CoachingStatus);
    }

    // tiền đề BR-012, BR-017, NFR-002: phase nháp đủ buổi và bài của học viên đó, bắt đầu ngày nêu
    [Given("^học viên đó có phase " + Q + " ở dạng nháp bắt đầu " + Q + "$")]
    public Task ThatHasDraftFrom(string phase, string start) => lifecycle.CreateDraftAsync(phases.Student, phase, Date(start), 4);

    // ---------- When ----------

    // @BR-f10-chuyen-phase-014
    [When("^coach tạm dừng phase " + Q + "$")]
    public Task Pause(string phase) => change.PauseAsync(phase);

    // NFR-f10-chuyen-phase-001: coach khác → 404 phase.not_found
    [When("^một coach không phụ trách học viên đó tạm dừng phase " + Q + "$")]
    public async Task OtherCoachPauses(string phase) => await change.PauseAsync(phase, accessToken: await change.OtherCoachTokenAsync());

    // @BR-f10-chuyen-phase-026
    [When("^coach đổi trạng thái coaching của học viên đó sang " + Q + " với lý do " + Q + "$")]
    public async Task ChangeCoaching(string status, string reason)
    {
        var response = await students.TryChangeStatusAsync(phases.Student, StudentApi.CoachingStatuses[status], reason);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    // ---------- Then ----------

    [Then("^phase " + Q + " đang tạm dừng$")]
    [Then("^phase " + Q + " vẫn đang tạm dừng$")]
    public async Task IsPaused(string phase) => Assert.Equal("Paused", (await phases.GetAsync(phase)).Status);

    // @BR-f10-chuyen-phase-015
    [Then("^phase " + Q + " tạm dừng từ " + Q + "$")]
    [Then("^phase " + Q + " vẫn tạm dừng từ " + Q + "$")]
    public async Task PausedSince(string phase, string from)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Paused", (DateOnly?)Date(from)), (detail.Status, detail.PausedSince));
    }

    [Then("^việc tạm dừng bị từ chối vì phase không đang chạy$")]
    public Task RejectedNotRunning() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.pause_not_running");

    // @BR-f10-chuyen-phase-025
    [Then("^việc tạm dừng bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f10-chuyen-phase-026
    [Then("^học viên đó vẫn ở trạng thái coaching " + Q + "$")]
    public async Task CoachingStatusIs(string label) =>
        Assert.Equal(StudentApi.CoachingStatuses[label], (await students.GetAsync(phases.Student)).CoachingStatus);

    // NFR-f10-chuyen-phase-001
    [Then("^phase " + Q + " không tìm thấy với coach đó$")]
    public Task NotFoundForOtherCoach(string phase) => phases.AssertErrorAsync(HttpStatusCode.NotFound, "phase.not_found");

    // @BR-f10-chuyen-phase-017: 409 phase.running_exists, câu chữ nêu phase đang tạm dừng
    [Then("^việc phát hành bị từ chối vì chương trình đang có phase tạm dừng$")]
    public async Task PublishRejectedPaused()
    {
        await phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.running_exists");
        Assert.Contains("đang tạm dừng", await PhaseLifecycleApi.TitleAsync(ctx.LastResponse!));
    }
}
