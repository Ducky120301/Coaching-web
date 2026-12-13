using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F06a (Task 1 sở hữu): tiền đề trạng thái phase dùng chung (dựng bằng PhaseStateSeeder), kiểm trạng thái, thời điểm hiện tại, phân quyền,
/// phát hành đồng thời. Task 2–5 KHÔNG bind lại các câu ở đây.
/// </summary>
[Binding]
public sealed class PhaseLifecycleSteps(AcceptanceContext ctx, PhaseLifecycleApi lifecycle, PhaseApi phases, StudentApi students,
    PhaseStateSeeder seeder, MyPlanApi myPlan)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private async Task AssertStatusAsync(string phase, string status) =>
        Assert.Equal(status, (await lifecycle.StateAsync(phase)).Status);

    // ---------- Given: trạng thái dựng sẵn ----------

    // @BR-f06a-phat-hanh-vong-doi-001 (tiền đề dùng chung — BR-001, 016, 019, 024…030, 034, 035): phase Đã lên lịch 4 tuần
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    public Task HasScheduled(string student, string phase, string start) =>
        lifecycle.SeedScheduledAsync(student, phase, Date(start));

    [Given("^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    public Task ThatStudentHasScheduled(string phase, string start) =>
        lifecycle.SeedScheduledAsync(phases.Student, phase, Date(start));

    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$")]
    public Task HasScheduledWeeks(string student, string phase, string start, int weeks) =>
        lifecycle.SeedScheduledAsync(student, phase, Date(start), weeks);

    [Given("^học viên đó có phase " + Q + " đã lên lịch bắt đầu " + Q + @", (\d+) tuần$")]
    public Task ThatStudentHasScheduledWeeks(string phase, string start, int weeks) =>
        lifecycle.SeedScheduledAsync(phases.Student, phase, Date(start), weeks);

    // tiền đề BR-015/018/034/NFR-001: chương trình chưa có phase chạy (đọc DB — không qua API)
    [Given("^học viên " + Q + " có phase " + Q + " đã lên lịch bắt đầu " + Q + " và không có phase nào đang chạy$")]
    public async Task HasScheduledAlone(string student, string phase, string start)
    {
        await lifecycle.SeedScheduledAsync(student, phase, Date(start));
        Assert.Equal(0, await seeder.RunningCountAsync(students.Ids[student]));
    }

    // tiền đề BR-007/013/016/019…028/032: phase Đang chạy (kể cả đã quá ngày dự kiến) — dựng bằng DB cho tất định, không phụ thuộc
    // khoá/chồng ngày/BR-013
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần$")]
    public Task HasRunning(string student, string phase, string start, int weeks) =>
        lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);

    // tiền đề BR-019/022/029/033
    [Given("^học viên " + Q + " có phase " + Q + " đã kết thúc ngày " + Q + "$")]
    public Task HasEnded(string student, string phase, string endedOn) =>
        lifecycle.SeedEndedAsync(student, phase, Date(endedOn));

    // tiền đề BR-019 (Scenario Outline "ở dạng nháp")
    [Given("^học viên " + Q + " có phase " + Q + " ở dạng nháp$")]
    public Task HasDraftPhase(string student, string phase) =>
        lifecycle.CreateDraftAsync(student, phase, PhaseLifecycleApi.DraftStart, 4);

    // @BR-f06a-phat-hanh-vong-doi-013 (OQ-05): tiền đề "coach đã kết thúc phase …" — đặt Kết thúc từ hôm nay (giữ ngày bắt đầu) bằng
    // PhaseStateSeeder; không gọi POST …/end của Task 4, không ghi lịch sử
    [Given("^coach đã kết thúc phase " + Q + "$")]
    public async Task AlreadyEnded(string phase)
    {
        var current = await lifecycle.StateAsync(phase);
        Assert.Equal("Running", current.Status);
        await seeder.EndedAsync(current.Id, current.StartDate, lifecycle.Today);
    }

    // tiền đề BR-006/012/014/NFR-002
    [Given("^học viên " + Q + " chưa có phase nào đang chạy$")]
    public async Task NoRunningYet(string student)
    {
        await students.EnsureAsync(student);
        phases.CurrentStudent = student;
        Assert.Equal(0, await seeder.RunningCountAsync(students.Ids[student]));
    }

    // tiền đề BR-017
    [Given("^học viên đó không có phase nào đang chạy$")]
    public async Task ThatStudentNoRunning() =>
        Assert.Equal(0, await seeder.RunningCountAsync(students.Ids[phases.Student]));

    // ---------- thời điểm hiện tại ----------

    // @ADR-f06a-phat-hanh-vong-doi-005 NFR-f06a-phat-hanh-vong-doi-004: tua đồng hồ tới giờ VN rồi coach mở màn Giáo án của mọi học viên
    // scenario — đường "tính lại khi đọc" (Task 3); trước Task 3 chỉ là GET
    [Given("^thời điểm hiện tại là " + Q + " theo giờ Việt Nam$")]
    [When("^thời điểm hiện tại là " + Q + " theo giờ Việt Nam$")]
    public async Task NowIs(string dateTime)
    {
        var parts = dateTime.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        await students.MoveClockToAsync(StepText.VietnamTime(parts[0], time.Hour, time.Minute));
        await lifecycle.ReadAllAsync();
    }

    // ---------- Then: trạng thái ----------

    // @BR-f06a-phat-hanh-vong-doi-001 @BR-f06a-phat-hanh-vong-doi-003: phát hành thành công → Đã lên lịch hoặc Đang chạy
    [Then("^phase " + Q + " được phát hành$")]
    public async Task Published(string phase)
    {
        Assert.True(ctx.LastResponse!.StatusCode == HttpStatusCode.OK, await ctx.LastResponse.Content.ReadAsStringAsync());
        Assert.Contains((await lifecycle.StateAsync(phase)).Status, new[] { "Scheduled", "Running" });
    }

    // @BR-f06a-phat-hanh-vong-doi-002 @BR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-013 @BR-f06a-phat-hanh-vong-doi-014
    [Then("^phase " + Q + " đã lên lịch bắt đầu " + Q + "$")]
    [Then("^phase " + Q + " vẫn đã lên lịch bắt đầu " + Q + "$")]
    public async Task ScheduledFrom(string phase, string start)
    {
        var state = await lifecycle.StateAsync(phase);
        Assert.Equal(("Scheduled", Date(start)), (state.Status, state.StartDate));
    }

    [Then("^phase " + Q + " vẫn đã lên lịch$")]
    public Task StillScheduled(string phase) => AssertStatusAsync(phase, "Scheduled");

    // @BR-f06a-phat-hanh-vong-doi-006 @BR-f06a-phat-hanh-vong-doi-013 (+ BR-015…018, 021, 024, 028 của task sau)
    [Then("^phase " + Q + " đang chạy$")]
    [Then("^phase " + Q + " vẫn đang chạy$")]
    public Task Running(string phase) => AssertStatusAsync(phase, "Running");

    [Then("^phase " + Q + " vẫn là nháp$")]
    public Task StillDraft(string phase) => AssertStatusAsync(phase, "Draft");

    [Then("^phase " + Q + " vẫn đã kết thúc$")]
    public Task StillEnded(string phase) => AssertStatusAsync(phase, "Ended");

    // @BR-f06a-phat-hanh-vong-doi-012: Đang chạy và hôm nay (giờ VN) thuộc tuần n
    [Then("^phase " + Q + @" đang chạy, hôm nay thuộc tuần (\d+)$")]
    public Task RunningInWeek(string phase, int week) => AssertRunningWeekAsync(phase, week);

    [Then("^phase " + Q + @" đang chạy, hôm nay thuộc tuần (\d+) từ " + Q + " đến " + Q + "$")]
    public async Task RunningInWeekRange(string phase, int week, string from, string to)
    {
        var range = await AssertRunningWeekAsync(phase, week);
        Assert.Equal((Date(from), Date(to)), (range.Start, range.End));
    }

    private async Task<WeekRangeDto> AssertRunningWeekAsync(string phase, int number)
    {
        var state = await lifecycle.StateAsync(phase);
        Assert.Equal("Running", state.Status);
        var today = lifecycle.Today;
        var week = Assert.Single(state.WeekRanges, w => w.Start <= today && today <= w.End);
        Assert.Equal(number, week.Number);
        return week;
    }

    // ---------- NFR-f06a-phat-hanh-vong-doi-005: học viên không gọi được thao tác của coach ----------

    // Dùng chung F06a và F11 (Background: học viên có tài khoản đăng nhập được, tên do scenario đặt). Học viên chưa có → MyPlanApi.SignUpAsync (Đã kích hoạt,
    // mật khẩu riêng, nhớ email cho token học viên F11); đã có (F06a đã dựng) → giữ EnsureAsync. Mỗi câu step chỉ một binding (trùng → Ambiguous).
    [Given("^học viên " + Q + " đã đăng nhập$")]
    public async Task StudentLoggedIn(string student)
    {
        if (students.Ids.ContainsKey(student))
            await students.EnsureAsync(student);
        else
            await myPlan.SignUpAsync(student);
        await lifecycle.LoginStudentAsync();
    }

    [When("^học viên đó gọi thao tác phát hành phase " + Q + "$")]
    public Task StudentPublishes(string phase) => lifecycle.TryPublishAsync(phase, accessToken: lifecycle.StudentToken);

    [Then("^thao tác bị từ chối vì không có quyền$")]
    public void Forbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);

    // ---------- NFR-f06a-phat-hanh-vong-doi-002: phát hành đồng thời ----------

    [When("^coach phát hành đồng thời phase " + Q + " và phase " + Q + "$")]
    public Task PublishConcurrently(string first, string second) => lifecycle.PublishConcurrentlyAsync(first, second);

    [Then("^chương trình của học viên " + Q + " có tối đa một phase đang chạy$")]
    public async Task AtMostOneRunning(string student)
    {
        Assert.All(lifecycle.ConcurrentStatuses,
            status => Assert.Contains(status, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.True(await seeder.RunningCountAsync(students.Ids[student]) <= 1);
    }
}
