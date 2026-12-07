using System.Net;
using Coaching.Acceptance.Support;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 2 — nhóm việc dựa trên phase, vị trí phase, các bước Then chung của dashboard (Task 3, 4 dùng lại).</summary>
[Binding]
public sealed class DashboardSteps(DashboardApi dashboard, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    PhaseStateSeeder seeder, TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private async Task AssertNothingAfterAsync(string student, string phase)
    {
        var list = await phases.ListAsync(student);
        var current = list.Single(p => p.Name == phase);
        Assert.DoesNotContain(list, p => p.Status is "Draft" or "Scheduled" && p.StartDate > current.StartDate);
    }

    // ---------- Given ----------

    // @BR-f08-dashboard-tien-do-001: phase "Phase đang chạy" đủ buổi (lịch F06a), học viên đã kích hoạt
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần$")]
    public async Task RunningFrom(string student, string start, int weeks)
    {
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, "Phase đang chạy", Date(start), weeks);
    }

    // @BR-f08-dashboard-tien-do-002 (BR-f08-dashboard-tien-do-029 dùng lại)
    [Given("^học viên " + Q + " có phase " + Q + " từ " + Q + @", (\d+) tuần, đã được coach kết thúc ngày " + Q + "$")]
    public async Task EndedByCoach(string student, string phase, string start, int weeks, string endedOn)
    {
        await dashboard.StudentAsync(student);
        var draft = await lifecycle.CreateDraftAsync(student, phase, Date(start), weeks);
        await seeder.EndedAsync(draft.Id, Date(start), Date(endedOn));
    }

    // @BR-f08-dashboard-tien-do-003 @BR-f08-dashboard-tien-do-017
    [Given("^học viên đó có phase " + Q + " đã lên lịch từ " + Q + "$")]
    public async Task ThatHasScheduled(string phase, string start)
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        await lifecycle.SeedScheduledAsync(student, phase, Date(start));
    }

    // @BR-f08-dashboard-tien-do-003
    [Given("^học viên đó có phase " + Q + " nháp từ " + Q + "$")]
    public async Task ThatHasDraft(string phase, string start) =>
        await lifecycle.CreateDraftAsync(dashboard.ThatStudent, phase, Date(start), 4);

    // @BR-f08-dashboard-tien-do-003
    [Given("^học viên đó không có phase nào sau " + Q + "$")]
    public Task ThatHasNothingAfter(string phase) => AssertNothingAfterAsync(dashboard.ThatStudent, phase);

    // @BR-f08-dashboard-tien-do-004
    [Given("^không có phase nào sau " + Q + "$")]
    public Task NothingAfter(string phase) => AssertNothingAfterAsync(dashboard.ThatStudent, phase);

    // @BR-f08-dashboard-tien-do-003
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch từ " + Q + " và phase " + Q + " nháp từ " + Q + "$")]
    public async Task ScheduledAndDraft(string student, string scheduled, string scheduledStart, string draft, string draftStart)
    {
        await lifecycle.SeedScheduledAsync(student, scheduled, Date(scheduledStart));
        await lifecycle.CreateDraftAsync(student, draft, Date(draftStart), 4);
    }

    // @BR-f08-dashboard-tien-do-004: phase kế tiếp Nháp / Đã lên lịch / Nháp sau khi thu hồi lịch (thu hồi thật qua API F06a)
    [Given("^học viên " + Q + " có phase " + Q + " (nháp|đã lên lịch|nháp sau khi bị thu hồi lịch) từ " + Q + "$")]
    public async Task NextPhase(string student, string phase, string state, string start)
    {
        if (state == "nháp")
        {
            await lifecycle.CreateDraftAsync(student, phase, Date(start), 4);
            return;
        }
        await lifecycle.SeedScheduledAsync(student, phase, Date(start));
        if (state == "đã lên lịch")
            return;
        var response = await lifecycle.TryUnscheduleAsync(phase);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        Assert.Equal("Draft", (await phases.GetAsync(phase)).Status);
    }

    // @BR-f08-dashboard-tien-do-005
    [Given("^học viên " + Q + " đang coaching và mọi phase của học viên đó đã kết thúc$")]
    public async Task AllEnded(string student)
    {
        await dashboard.StudentAsync(student);
        await lifecycle.SeedEndedAsync(student, "Phase 1", dashboard.Today.AddDays(-1));
    }

    // @BR-f08-dashboard-tien-do-005
    [Given("^học viên " + Q + " đang coaching và chỉ có một phase (nháp|đã lên lịch)$")]
    public async Task OnlyOnePhase(string student, string state)
    {
        await dashboard.StudentAsync(student);
        if (state == "nháp")
            await lifecycle.CreateDraftAsync(student, "Phase 1", dashboard.Today.AddDays(7), 4);
        else
            await lifecycle.SeedScheduledAsync(student, "Phase 1", dashboard.Today.AddDays(7));
    }

    // @BR-f08-dashboard-tien-do-009
    [Given("^học viên " + Q + " có tài khoản chờ kích hoạt$")]
    public async Task PendingAccount(string student) => await dashboard.StudentAsync(student, activated: false);

    // @BR-f08-dashboard-tien-do-009
    [Given("^học viên " + Q + " có tài khoản đã kích hoạt$")]
    public async Task ActivatedAccount(string student) => await dashboard.StudentAsync(student);

    // @BR-f08-dashboard-tien-do-017
    [Given("^học viên đó có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$")]
    public async Task ThatHasRunning(string phase, string start, int weeks)
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);
    }

    // @BR-f08-dashboard-tien-do-017: tạm dừng qua API F02 rồi dời thời điểm của dòng lịch sử về ngày đã nêu
    [Given("^học viên đó có phase " + Q + " đang chạy và tạm dừng coaching từ " + Q + "$")]
    public async Task ThatRunningAndPausedFrom(string phase, string pausedFrom)
    {
        var student = dashboard.ThatStudent;
        var id = await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, phase, dashboard.Today.AddDays(-14), 4);
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Paused", "Đi công tác")).StatusCode);
        await tracking.PausedFromAsync(id, TrackingSeeder.Vn(Date(pausedFrom), 8));
    }

    // @BR-f08-dashboard-tien-do-017
    [Given("^học viên đó không có phase nào$")]
    public async Task ThatHasNoPhase()
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        Assert.Empty(await phases.ListAsync(student));
    }

    // ---------- When ----------

    [When("^coach xem việc cần xử lý$")]
    public Task View() => dashboard.ViewAsync();

    // ---------- Then ----------

    [Then("^học viên " + Q + " thuộc nhóm " + Q + "$")]
    public void InGroup(string student, string group) =>
        Assert.Contains(DashboardText.Groups[group], DashboardText.GroupsOf(dashboard.Row(student)));

    [Then("^học viên " + Q + " không thuộc nhóm " + Q + "$")]
    public void NotInGroup(string student, string group)
    {
        if (dashboard.RowOf(student) is { } row)
            Assert.DoesNotContain(DashboardText.Groups[group], DashboardText.GroupsOf(row));
    }

    [Then("^học viên " + Q + " thuộc nhóm " + Q + " với việc " + Q + "$")]
    public void InGroupWithTask(string student, string group, string task)
    {
        InGroup(student, group);
        Assert.Contains(task, DashboardText.Tasks(dashboard.Row(student)));
    }

    [Then("^việc của học viên " + Q + " có " + Q + "$")]
    public void HasTask(string student, string task) => Assert.Contains(task, DashboardText.Tasks(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-010
    [Then("^việc của học viên " + Q + " lần lượt là (.+)$")]
    public void TasksInOrder(string student, string list) =>
        Assert.Equal(StepText.Quoted(list), DashboardText.Tasks(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-010
    [Then("^việc của học viên " + Q + " là " + Q + "$")]
    public void OnlyTask(string student, string task) => Assert.Equal(new[] { task }, DashboardText.Tasks(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-015 (dùng ở BR-008, BR-014)
    [Then("^nhóm " + Q + @" có (\d+) học viên$")]
    public void GroupCount(string group, int count) =>
        Assert.Equal(count, dashboard.Last!.Groups.Single(g => g.Key == DashboardText.Groups[group]).Count);

    // @BR-f08-dashboard-tien-do-017
    [Then("^phase và tuần của học viên " + Q + " là " + Q + "$")]
    public void PositionIs(string student, string text) => Assert.Equal(text, DashboardText.Position(dashboard.Row(student).Position));
}
