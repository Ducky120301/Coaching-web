using System.Globalization;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 8 — kết quả so với chỉ tiêu (BR-f10-chuyen-phase-027, 028). Số liệu học viên dựng bằng TrackingSeeder (F12 chưa có API ghi); tiến độ F08 đọc
/// qua ProgressApi để so cùng một nguồn.
/// </summary>
[Binding]
public sealed class PhaseSummarySteps(PhaseApi phases, StudentApi students, PhaseLifecycleApi lifecycle, PhaseStateSeeder seeder,
    TrackingSeeder tracking, ProgressApi progress, PhaseChangeApi change)
{
    private const string Q = @"""([^""]*)""";

    private static readonly IReadOnlyDictionary<string, string> Verdicts = new Dictionary<string, string>
    {
        ["Đạt"] = "Met",
        ["Chưa đạt"] = "NotMet",
        ["Chưa có số liệu"] = "NoData",
    };

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f10-chuyen-phase-027
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu ngủ từ " + Q + " giờ$")]
    public async Task RunningWithSleepTarget(string student, string phase, string start, int weeks, string hours) =>
        await seeder.SleepTargetAsync(await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks), ProgressApi.Number(hours));

    // @BR-f10-chuyen-phase-027: mọi ngày tuần 1 ngủ X giờ; mọi ngày đã qua của tuần đang chạy (tới hôm qua) ngủ Y giờ; các tuần giữa không nhập
    [Given("^học viên đó có giấc ngủ trung bình " + Q + " giờ tuần đầu và " + Q + " giờ tuần cuối của phase " + Q + "$")]
    public async Task SleepFirstAndLastWeek(string first, string last, string phase)
    {
        var detail = await phases.GetAsync(phase);
        var studentId = students.Ids[phases.Student];
        var yesterday = lifecycle.Today.AddDays(-1);
        var week1 = detail.WeekRanges.Single(w => w.Number == 1);
        var current = detail.WeekRanges.Last(w => w.Start <= yesterday);
        for (var day = week1.Start; day <= week1.End; day = day.AddDays(1))
            await tracking.CheckInAsync(studentId, day, new CheckInValues(null, null, ProgressApi.Number(first), null, null, null));
        for (var day = current.Start; day <= (current.End < yesterday ? current.End : yesterday); day = day.AddDays(1))
            await tracking.CheckInAsync(studentId, day, new CheckInValues(null, null, ProgressApi.Number(last), null, null, null));
    }

    // @BR-f10-chuyen-phase-027: "chỉ tiêu N buổi" = số tuần × 5 buổi/tuần của lịch đủ buổi (PhaseLifecycleApi.FullSessions)
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu " + Q + " buổi hoàn thành$")]
    public async Task RunningWithSessionTarget(string student, string phase, string start, int weeks, string sessions)
    {
        await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks);
        Assert.Equal(int.Parse(sessions, CultureInfo.InvariantCulture), weeks * PhaseLifecycleApi.FullSessionsPerWeek);
    }

    // @BR-f10-chuyen-phase-027: nhật ký Hoàn thành ở N ngày có buổi đầu tiên của phase
    [Given("^học viên đó đã hoàn thành " + Q + " buổi của phase " + Q + "$")]
    public async Task CompletedSessions(string count, string phase)
    {
        var detail = await phases.GetAsync(phase);
        var sessions = PhaseLifecycleApi.FullSessions.Select(s => (s.Session, s.Weekday)).ToList();
        foreach (var day in ProgressApi.PlannedDays(sessions, detail.StartDate, detail.EndDate).Take(int.Parse(count, CultureInfo.InvariantCulture)))
            await tracking.LogAsync(students.Ids[phases.Student], detail.Id, day,
                sessions.Single(s => s.Weekday == PhaseSession.WeekdayOf(day)).Session, SessionLogStatus.Completed);
    }

    // @BR-f10-chuyen-phase-028
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chỉ tiêu cân nặng giảm " + Q + " đến " + Q + " kg$")]
    public async Task RunningWithWeightTarget(string student, string phase, string start, int weeks, string from, string to) =>
        await seeder.WeightTargetAsync(await lifecycle.SeedRunningAsync(student, phase, Date(start), weeks), $"Giảm {from}–{to} kg");

    [Given("^học viên đó chưa có check-in nào trong phase " + Q + "$")]
    public async Task NoCheckIns(string phase)
    {
        Assert.Equal(phases.Student, lifecycle.Owners[phase]);
        Assert.Equal(0, await seeder.CheckInCountAsync(students.Ids[phases.Student]));
    }

    // ---------- When ----------

    [When("^coach xem kết quả so với chỉ tiêu của phase " + Q + "$")]
    public Task ViewResults(string phase) => change.SummaryAsync(phase);

    // ---------- Then ----------

    // @BR-f10-chuyen-phase-027
    [Then("^chỉ tiêu ngủ có đầu phase " + Q + ", cuối phase " + Q + ", đánh giá " + Q + "$")]
    public void SleepResult(string start, string end, string verdict)
    {
        var row = change.LastSummary!.Results.Single(r => r.Metric == "sleep");
        Assert.Equal(((decimal?)ProgressApi.Number(start), (decimal?)ProgressApi.Number(end), Verdicts[verdict]), (row.Start, row.End, row.Verdict));
    }

    // @BR-f10-chuyen-phase-027 @ADR-f10-chuyen-phase-006: cùng số buổi dự kiến / hoàn thành với tiến độ F08, đánh giá theo cùng số đó
    [Then("^đánh giá chỉ tiêu buổi hoàn thành trùng với đánh giá trong tiến độ phase " + Q + "$")]
    public async Task SessionsMatchProgress(string phase)
    {
        var sessions = (await progress.ViewAsync(phase, phases.Student)).Summary.Sessions;
        var expected = sessions.Planned == 0 ? "NoData" : sessions.Completed >= sessions.Planned ? "Met" : "NotMet";
        var row = change.LastSummary!.Results.Single(r => r.Metric == "sessions");
        Assert.Equal(((int?)sessions.Planned, (int?)sessions.Completed, expected), (row.Planned, row.Completed, row.Verdict));
    }

    // @BR-f10-chuyen-phase-028
    [Then("^chỉ tiêu cân nặng của phase " + Q + " được đánh giá " + Q + "$")]
    public async Task WeightVerdict(string phase, string verdict) =>
        Assert.Equal(Verdicts[verdict], (await change.SummaryAsync(phase)).Results.Single(r => r.Metric == "weight").Verdict);
}
