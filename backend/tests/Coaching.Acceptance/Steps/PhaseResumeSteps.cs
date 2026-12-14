using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 3 — tiếp tục phase, lịch lùi theo ngày dừng, bản giáo án chờ (BR-f10-chuyen-phase-018…022, BR-025 tiếp tục, BR-029 dòng tiếp tục).
/// Khoảng dừng đã đóng dựng bằng PhaseStateSeeder bắt đầu từ ngày đầu tuần 2 của phase.
/// </summary>
[Binding]
public sealed class PhaseResumeSteps(AcceptanceContext ctx, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle, PhaseStateSeeder seeder, PhaseChangeApi change,
    PhaseVersionApi versions, PlanExerciseApi planExercises)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given ----------

    // @BR-f14-chinh-hanh-vi-nho-023
    [When("^coach xem trước tiếp tục phase " + Q + "$")]
    public Task PreviewResume(string phase) =>
        ctx.GetAsync($"{PhaseApi.Url}/{phases.IdOf(phase)}/resume-preview", students.AdminToken);

    // @BR-f10-chuyen-phase-020 (tiền đề BR-010, 016, 020): một khoảng dừng đã đóng N ngày từ ngày đầu tuần 2
    [Given("^phase " + Q + @" đã từng tạm dừng (\d+) ngày$")]
    public async Task PausedBefore(string phase, int days)
    {
        var detail = await phases.GetAsync(phase);
        await seeder.PastPauseAsync(detail.Id, detail.StartDate.AddDays(7), days);
    }

    [Given("^phase " + Q + @" đã từng tạm dừng (\d+) ngày, ngày kết thúc dự kiến " + Q + "$")]
    public async Task PausedBeforeWithEnd(string phase, int days, string end)
    {
        await PausedBefore(phase, days);
        Assert.Equal(Date(end), (await phases.GetAsync(phase)).EndDate);
    }

    // @BR-f10-chuyen-phase-021 (tiền đề BR-023): một buổi "Full body" thứ Sáu mỗi tuần
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, có buổi tập thứ Sáu$")]
    public async Task RunningWithFriday(string student, string phase, string start, int weeks)
    {
        var draft = await lifecycle.CreateDraftAsync(student, phase, Date(start), weeks, full: false, sessionsPerWeek: 1);
        await lifecycle.SaveSessionsAsync(phase,
            [PhaseSessionApi.NewSession("Full body", 4, exercises: [PlanExerciseApi.NewRow(await planExercises.EnsureExerciseAsync("Back squat"))])]);
        await seeder.RunningAsync(draft.Id, Date(start));
    }

    // @BR-f10-chuyen-phase-022: bản chờ tạo hôm trước ngày hiệu lực
    [Given("^phase " + Q + " có bản giáo án chờ áp dụng từ " + Q + "$")]
    public Task PendingVersion(string phase, string from) => seeder.VersionAsync(phases.IdOf(phase), Date(from), Date(from).AddDays(-1));

    // @BR-f10-chuyen-phase-022: bản tạo đúng ngày hiệu lực → áp dụng ngay
    [Given("^phase " + Q + " có bản giáo án đã áp dụng từ " + Q + "$")]
    public Task AppliedVersion(string phase, string from) => seeder.VersionAsync(phases.IdOf(phase), Date(from), Date(from));

    // ---------- When ----------

    // @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-019
    [When("^coach tiếp tục phase " + Q + " và xác nhận lịch$")]
    public Task Resume(string phase) => change.ResumeAsync(phase, scheduleConfirmed: true);

    [When("^coach tiếp tục phase " + Q + " mà chưa xác nhận lịch$")]
    public Task ResumeUnconfirmed(string phase) => change.ResumeAsync(phase, scheduleConfirmed: false);

    // ---------- Then ----------

    // @BR-f10-chuyen-phase-019: 400 và coach đã nhận lịch đã lùi (xem trước)
    [Then("^coach nhận lịch đã lùi với ngày kết thúc dự kiến " + Q + "$")]
    public async Task GotShiftedSchedule(string end)
    {
        await phases.AssertErrorAsync(HttpStatusCode.BadRequest, "phase.resume_schedule_unconfirmed");
        Assert.Equal(Date(end), change.LastResumePreview!.NewEndDate);
    }

    // @BR-f10-chuyen-phase-018
    [Then("^phase " + Q + " đang chạy, tiếp tục từ " + Q + "$")]
    public async Task RunningResumedOn(string phase, string on)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal("Running", detail.Status);
        Assert.Equal((DateOnly?)Date(on), detail.Pauses!.Last().ResumedOn);
    }

    [Then("^việc tiếp tục bị từ chối vì phase không tạm dừng$")]
    public Task RejectedNotPaused() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.resume_not_paused");

    // @BR-f10-chuyen-phase-025
    [Then("^việc tiếp tục bị từ chối vì học viên đã kết thúc coaching$")]
    public Task RejectedStudentEnded() => phases.AssertErrorAsync(HttpStatusCode.Conflict, "phase.student_ended");

    // @BR-f10-chuyen-phase-020 (dùng lại ở BR-010, 011, 012, NFR-002, NFR-003)
    [Then("^phase " + Q + " có ngày kết thúc dự kiến " + Q + "$")]
    [Then("^phase " + Q + " vẫn có ngày kết thúc dự kiến " + Q + "$")]
    public async Task EndDateIs(string phase, string end) => Assert.Equal(Date(end), (await phases.GetAsync(phase)).EndDate);

    // @BR-f10-chuyen-phase-024 (kịch bản không chồng)
    [Then("^phase " + Q + " đang chạy, ngày kết thúc dự kiến " + Q + "$")]
    public async Task RunningUntil(string phase, string end)
    {
        var detail = await phases.GetAsync(phase);
        Assert.Equal(("Running", Date(end)), (detail.Status, detail.EndDate));
    }

    // @BR-f10-chuyen-phase-021
    [Then("^buổi tập hẹn " + Q + " của phase " + Q + " chuyển sang " + Q + "$")]
    public async Task SessionMoved(string from, string phase, string to)
    {
        var days = await change.SessionDatesAsync(phase);
        Assert.DoesNotContain(Date(from), days);
        Assert.Contains(Date(to), days);
    }

    // @BR-f10-chuyen-phase-021: buổi theo lịch gốc từ ngày tạm dừng trở đi lùi đúng N ngày; buổi trước ngày dừng giữ nguyên
    [Then("^các buổi tập sau đó của phase " + Q + @" lùi (\d+) ngày$")]
    public async Task LaterSessionsMoved(string phase, int days)
    {
        var detail = await phases.GetAsync(phase);
        var pause = Assert.Single(detail.Pauses!);
        Assert.Equal(days, pause.ResumedOn!.Value.DayNumber - pause.PausedOn.DayNumber);
        var weekdays = detail.Sessions.Where(s => s.Weekday is not null).Select(s => s.Weekday!.Value).ToHashSet();
        var original = new List<DateOnly>();
        for (var day = detail.StartDate; day <= detail.StartDate.AddDays(7 * detail.Weeks - 1); day = day.AddDays(1))
        {
            if (weekdays.Contains(PhaseSession.WeekdayOf(day)))
                original.Add(day);
        }
        var expected = original.Select(d => d < pause.PausedOn ? d : d.AddDays(days)).ToList();
        Assert.Equal(expected, await change.SessionDatesAsync(phase));
    }

    // @BR-f10-chuyen-phase-021
    [Then("^tuần " + @"(\d+)" + " của phase " + Q + " gồm 7 ngày tập, kết thúc " + Q + "$")]
    public async Task WeekHasSevenTrainingDays(int number, string phase, string end)
    {
        var week = (await phases.GetAsync(phase)).WeekRanges.Single(w => w.Number == number);
        Assert.Equal((7, Date(end)), (week.End.DayNumber - week.Start.DayNumber + 1 - week.PausedDays, week.End));
    }

    [Then("^tuần " + @"(\d+)" + " của phase " + Q + " bắt đầu " + Q + "$")]
    public async Task WeekStarts(int number, string phase, string start) =>
        Assert.Equal(Date(start), (await phases.GetAsync(phase)).WeekRanges.Single(w => w.Number == number).Start);

    // @BR-f10-chuyen-phase-022
    [Then("^bản giáo án chờ của phase " + Q + " có hiệu lực từ " + Q + "$")]
    public async Task PendingFrom(string phase, string from) =>
        Assert.Equal(Date(from), Assert.Single(await versions.ListAsync(phase), v => v.Status == "pending").EffectiveDate);

    [Then("^bản giáo án đó của phase " + Q + " vẫn có hiệu lực từ " + Q + "$")]
    public async Task AppliedStill(string phase, string from) =>
        Assert.Contains(await versions.ListAsync(phase), v => v.Number == 2 && v.EffectiveDate == Date(from) && v.Status != "pending");

    // @BR-f10-chuyen-phase-029: đúng một dòng mới sau lệnh
    [Then("^lịch sử phase " + Q + @" có thêm đúng một dòng ""Tạm dừng → Đang chạy"", dừng (\d+) ngày, kết thúc mới " + Q + "$")]
    public async Task ResumedRow(string phase, int days, string end)
    {
        var row = Assert.Single((await lifecycle.HistoryAsync(phase)).Skip(change.HistoryBefore));
        Assert.Equal(("phase.resumed", "Paused", "Running", (int?)days, (DateOnly?)Date(end)),
            (row.Action, row.From, row.To, row.PausedDays, row.NewEnd));
    }
}
