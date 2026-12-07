using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 4 — tìm, lọc, đếm; học viên đã kết thúc; phân quyền; mốc nửa đêm giờ Việt Nam.</summary>
[Binding]
public sealed class DashboardFilterSteps(AcceptanceContext ctx, DashboardApi dashboard, StudentApi students, PhaseLifecycleApi lifecycle,
    TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> Statuses = new Dictionary<string, string>
    {
        ["Tất cả"] = "all",
        ["Đang coaching"] = "active",
        ["Chờ kích hoạt"] = "pending",
        ["Tạm dừng"] = "paused",
        ["Đã kết thúc"] = "ended",
    };

    private static readonly IReadOnlyDictionary<string, string> PhaseFilters = new Dictionary<string, string>
    {
        ["Tất cả"] = "all",
        ["Đang chạy"] = "running",
        ["Đã lên lịch"] = "scheduled",
        ["Nháp"] = "draft",
    };

    private DateOnly Today => dashboard.Today;

    private IReadOnlyList<string> Names => dashboard.Last!.Rows.Select(r => r.FullName).ToList();

    private async Task ChangeStatusAsync(string student, string status) =>
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, status, "Chuẩn bị kịch bản")).StatusCode);

    /// <summary>Phase đang chạy kết thúc sau <paramref name="daysLeft"/> ngày (4 tuần, đủ buổi, không theo dõi chỉ số nào → không thiếu log/check-in).</summary>
    private Task<Guid> EndingInAsync(string student, string phase, int daysLeft) =>
        dashboard.RunningAsync(student, phase, Today.AddDays(daysLeft - 27), 4, DashboardApi.FullWeek.Take(1).ToList(), CheckInMetric.None);

    // ---------- Given ----------

    // @BR-f08-dashboard-tien-do-010: dựng phase khi còn Đang coaching rồi mới kết thúc coaching (học viên đã kết thúc không tạo được phase)
    [Given("^học viên " + Q + " đã kết thúc coaching và (phase đang chạy còn 3 ngày, đã có phase kế tiếp|phase đang chạy đã quá hạn, không có phase kế tiếp|mọi phase đã kết thúc)$")]
    public async Task EndedWith(string student, string situation)
    {
        await dashboard.StudentAsync(student);
        switch (situation)
        {
            case "phase đang chạy còn 3 ngày, đã có phase kế tiếp":
                await EndingInAsync(student, "Phase 2", 3);
                await lifecycle.CreateDraftAsync(student, "Phase 3", Today.AddDays(4), 4);
                break;
            case "phase đang chạy đã quá hạn, không có phase kế tiếp":
                await EndingInAsync(student, "Phase 2", -2);
                break;
            default:
                await lifecycle.SeedEndedAsync(student, "Phase 1", Today.AddDays(-1));
                break;
        }
        await ChangeStatusAsync(student, "Ended");
    }

    // @BR-f08-dashboard-tien-do-011
    [Given("^có học viên " + Q + " email " + Q + " và học viên " + Q + " email " + Q + "$")]
    public async Task TwoWithEmails(string first, string firstEmail, string second, string secondEmail)
    {
        await tracking.ActivateAsync((await students.CreateOkAsync(first, firstEmail)).Id);
        await tracking.ActivateAsync((await students.CreateOkAsync(second, secondEmail)).Id);
    }

    // @BR-f08-dashboard-tien-do-012
    [Given("^có học viên đang coaching " + Q + ", chờ kích hoạt " + Q + ", tạm dừng " + Q + " và đã kết thúc " + Q + "$")]
    public async Task FourStatuses(string active, string pending, string paused, string ended)
    {
        await dashboard.StudentAsync(active);
        await dashboard.StudentAsync(pending, activated: false);
        await dashboard.StudentAsync(paused);
        await ChangeStatusAsync(paused, "Paused");
        await dashboard.StudentAsync(ended);
        await ChangeStatusAsync(ended, "Ended");
    }

    // @BR-f08-dashboard-tien-do-012
    [Given("^có học viên đang coaching " + Q + " và đã kết thúc " + Q + "$")]
    public async Task ActiveAndEnded(string active, string ended)
    {
        await dashboard.StudentAsync(active);
        await dashboard.StudentAsync(ended);
        await ChangeStatusAsync(ended, "Ended");
    }

    // @BR-f08-dashboard-tien-do-013
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy và phase " + Q + " nháp$")]
    public async Task RunningAndDraft(string student, string running, string draft)
    {
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, running, Today.AddDays(-7), 4);
        await lifecycle.CreateDraftAsync(student, draft, Today.AddDays(30), 4);
    }

    // @BR-f08-dashboard-tien-do-013
    [Given("^học viên " + Q + " chỉ có phase " + Q + " đã lên lịch$")]
    public async Task OnlyScheduled(string student, string phase)
    {
        await dashboard.StudentAsync(student);
        await lifecycle.SeedScheduledAsync(student, phase, Today.AddDays(7));
    }

    // @BR-f08-dashboard-tien-do-014: N học viên có review Đã nộp, chỉ một tên khớp từ khoá (kiểm tiền đề bằng cùng phép chuẩn hoá với server)
    [Given(@"^có (\d+) học viên có review chờ xem, trong đó chỉ " + Q + " khớp từ khoá " + Q + "$")]
    public async Task ReviewsWithKeyword(int count, string matching, string keyword)
    {
        var names = new[] { matching, "Lê Quốc Bảo", "Hoàng Minh Đức", "Vũ Minh Tâm" }.Take(count).ToList();
        Assert.Equal(count, names.Count);
        foreach (var name in names)
        {
            var studentId = await dashboard.StudentAsync(name);
            var phaseId = await dashboard.RunningAsync(name, $"Phase của {name}", Today.AddDays(-14), 4, DashboardApi.FullWeek.Take(1).ToList(),
                CheckInMetric.None);
            dashboard.Reviews[(name, 2)] = await tracking.ReviewAsync(studentId, phaseId, 2, TrackingSeeder.Vn(Today.AddDays(-1), 21));
        }
        Assert.Equal(new[] { matching }, names.Where(n => SearchText.Normalize(n).Contains(SearchText.Normalize(keyword), StringComparison.Ordinal)));
    }

    // @BR-f08-dashboard-tien-do-014
    [Given("^học viên tạm dừng " + Q + " và học viên đang coaching " + Q + " cùng có phase còn 3 ngày$")]
    public async Task PausedAndActiveEnding(string paused, string active)
    {
        foreach (var student in new[] { paused, active })
        {
            await dashboard.StudentAsync(student);
            await EndingInAsync(student, $"Phase của {student}", 3);
        }
        await ChangeStatusAsync(paused, "Paused");
    }

    // @BR-f08-dashboard-tien-do-015
    [Given("^học viên " + Q + " là học viên duy nhất, phase đang chạy còn 4 ngày và chưa có phase kế tiếp$")]
    public async Task OnlyStudentEnding(string student)
    {
        await dashboard.StudentAsync(student);
        await EndingInAsync(student, "Phase 1", 4);
        Assert.Equal(new[] { student }, students.Ids.Keys);
    }

    // NFR-f08-dashboard-tien-do-002
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy$")]
    public async Task HasRunningPhase(string student, string phase)
    {
        await dashboard.StudentAsync(student);
        dashboard.RunningPhases[student] = await lifecycle.SeedRunningAsync(student, phase, Today.AddDays(-7), 4);
    }

    // NFR-f08-dashboard-tien-do-003: "08/12/2026 00:30" giờ VN = 07/12 17:30 UTC
    [Given("^bây giờ là " + Q + @" giờ Việt Nam \(vẫn là ngày " + Q + @" theo UTC\)$")]
    public async Task VietnamMidnight(string vietnamTime, string utcDate)
    {
        var parts = vietnamTime.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        var instant = StepText.VietnamTime(parts[0], time.Hour, time.Minute);
        Assert.Equal(StepText.ParseDate(utcDate), DateOnly.FromDateTime(instant.UtcDateTime));
        await students.MoveClockToAsync(instant);
    }

    // ---------- When ----------

    // @BR-f08-dashboard-tien-do-010
    [When("^coach xem việc cần xử lý của các học viên đã kết thúc$")]
    public Task ViewEnded() => dashboard.ViewAsync(status: "ended");

    // @BR-f08-dashboard-tien-do-011 @BR-f08-dashboard-tien-do-014
    [When("^coach tìm học viên với " + Q + "$")]
    public Task Search(string keyword) => dashboard.ViewAsync(q: keyword);

    // @BR-f08-dashboard-tien-do-012
    [When("^coach xem việc cần xử lý với trạng thái " + Q + "$")]
    public Task ViewStatus(string status) => dashboard.ViewAsync(status: Statuses[status]);

    // @BR-f08-dashboard-tien-do-013
    [When("^coach xem việc cần xử lý với phase " + Q + "$")]
    public Task ViewPhase(string phase) => dashboard.ViewAsync(phase: PhaseFilters[phase]);

    // @BR-f08-dashboard-tien-do-014
    [When("^coach xem nhóm " + Q + " với trạng thái " + Q + "$")]
    public Task ViewGroupWithStatus(string group, string status) =>
        dashboard.ViewAsync(status: Statuses[status], group: DashboardText.Groups[group]);

    // NFR-f08-dashboard-tien-do-002: học viên (có mật khẩu riêng) gọi API của khu vực coach
    [When("^học viên đó đăng nhập web học viên và yêu cầu xem việc cần xử lý của coach$")]
    public async Task StudentRequestsDashboard()
    {
        await lifecycle.LoginStudentAsync();
        await ctx.GetAsync(DashboardApi.Url, lifecycle.StudentToken);
    }

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-010
    [Then("^học viên " + Q + " không thuộc nhóm việc nào$")]
    public void NoGroup(string student) => Assert.Empty(DashboardText.GroupsOf(dashboard.Row(student)));

    // @BR-f08-dashboard-tien-do-011
    [Then("^kết quả chỉ có học viên " + Q + "$")]
    public void OnlyResult(string student) => Assert.Equal(new[] { student }, Names);

    // @BR-f08-dashboard-tien-do-012 @BR-f08-dashboard-tien-do-013
    // Scope theo Feature: ưu tiên hơn ExerciseListSteps.ListHas (không scope) trong feature dashboard
    [Scope(Feature = "Việc cần xử lý của coach")]
    [Then(@"^danh sách có (""[^""]*""(?:, ""[^""]*"")*)$")]
    public void ListHas(string list)
    {
        foreach (var name in StepText.Quoted(list))
            Assert.Contains(name, Names);
    }

    [Then("^danh sách không có " + Q + "$")]
    public void ListLacks(string student) => Assert.DoesNotContain(student, Names);

    [Then("^danh sách chỉ có " + Q + "$")]
    public void ListOnly(string student) => Assert.Equal(new[] { student }, Names);

    // @BR-f08-dashboard-tien-do-015
    [Then(@"^""Tất cả"" có (\d+) học viên$")]
    public void AllCount(int count) => Assert.Equal(count, dashboard.Last!.Groups.Single(g => g.Key == "all").Count);

    // NFR-f08-dashboard-tien-do-002
    [Then("^hệ thống từ chối vì học viên không có quyền$")]
    public void Forbidden() => Assert.Equal(HttpStatusCode.Forbidden, ctx.LastResponse!.StatusCode);
}
