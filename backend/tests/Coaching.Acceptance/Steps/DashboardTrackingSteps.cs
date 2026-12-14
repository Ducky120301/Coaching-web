using System.Globalization;
using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 3 — thiếu check-in / nhật ký, review chờ xem, hoạt động gần nhất (dữ liệu học viên dựng bằng TrackingSeeder).</summary>
[Binding]
public sealed class DashboardTrackingSteps(DashboardApi dashboard, StudentApi students, PhaseApi phases, PhaseLifecycleApi lifecycle,
    TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";
    private const string RunningName = "Phase đang chạy";
    private static readonly CheckInValues WeightOnly = new(72.5m, null, null, null, null, null);

    private DateOnly Today => dashboard.Today;

    private DateOnly Yesterday => Today.AddDays(-1);

    private DateOnly DayBefore => Today.AddDays(-2);

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    /// <summary>"23/11/2026 07:30" → thời điểm giờ Việt Nam.</summary>
    private static DateTimeOffset At(string text)
    {
        var parts = text.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    /// <summary>"05/12" → ngày của năm hiện tại của scenario.</summary>
    private DateOnly DayOf(string ddMM) => DateOnly.ParseExact($"{ddMM}/{Today.Year}", "dd/MM/yyyy", CultureInfo.InvariantCulture);

    /// <summary>"cân nặng", "cân nặng, bước và ngủ" → tập chỉ số check-in.</summary>
    private static CheckInMetric Metrics(string text) =>
        text.Split([", ", " và "], StringSplitOptions.RemoveEmptyEntries)
            .Select(m => m.Trim() switch
            {
                "cân nặng" => CheckInMetric.Weight,
                "bước" => CheckInMetric.Steps,
                "ngủ" => CheckInMetric.Sleep,
                "tuân thủ" => CheckInMetric.Adherence,
                "vòng eo" => CheckInMetric.Waist,
                var other => throw new ArgumentException($"Chỉ số check-in lạ: {other}"),
            })
            .Aggregate(CheckInMetric.None, (all, m) => all | m);

    private async Task<Guid> RunningAsync(string student, DateOnly start, int weeks, CheckInMetric metrics,
        IReadOnlyList<(string Session, int Weekday)> sessions)
    {
        await dashboard.StudentAsync(student);
        return await dashboard.RunningAsync(student, RunningName, start, weeks, sessions, metrics);
    }

    /// <summary>Học viên (đã kích hoạt) + phase đang chạy để gắn review; chưa có thì dựng phase 4 tuần từ 14 ngày trước.</summary>
    private async Task<(Guid StudentId, Guid PhaseId)> ReviewOwnerAsync(string student)
    {
        var studentId = await dashboard.StudentAsync(student);
        if (!dashboard.RunningPhases.TryGetValue(student, out var phaseId))
            phaseId = await dashboard.RunningAsync(student, RunningName, Today.AddDays(-14), 4, DashboardApi.FullWeek, CheckInMetrics.Default);
        return (studentId, phaseId);
    }

    // ---------- BR-006 ----------

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần, theo dõi (.+) hằng ngày$")]
    public Task RunningTracking(string student, string start, int weeks, string metrics) =>
        RunningAsync(student, Date(start), weeks, Metrics(metrics), DashboardApi.FullWeek);

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + @", (\d+) tuần, theo dõi (.+) hằng ngày, không có buổi tập dự kiến trong hai ngày qua$")]
    public Task RunningTrackingQuiet(string student, string start, int weeks, string metrics) =>
        RunningAsync(student, Date(start), weeks, Metrics(metrics), dashboard.QuietSessions());

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + ", theo dõi (.+) hằng ngày$")]
    public Task RunningTrackingFourWeeks(string student, string start, string metrics) =>
        RunningAsync(student, Date(start), 4, Metrics(metrics), DashboardApi.FullWeek);

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " có phase đang chạy từ " + Q + ", chỉ theo dõi vòng eo, không có buổi tập dự kiến trong hai ngày qua$")]
    public Task RunningWaistOnly(string student, string start) =>
        RunningAsync(student, Date(start), 4, CheckInMetric.Waist, dashboard.QuietSessions());

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " đang tạm dừng coaching, có phase đang chạy từ " + Q + ", theo dõi (.+) hằng ngày$")]
    public async Task PausedRunning(string student, string start, string metrics)
    {
        await RunningAsync(student, Date(start), 4, Metrics(metrics), DashboardApi.FullWeek);
        Assert.Equal(HttpStatusCode.OK, (await students.TryChangeStatusAsync(student, "Paused", "Đi công tác")).StatusCode);
    }

    // @BR-f08-dashboard-tien-do-006: tiền đề — Chủ nhật không có buổi trong lịch tuần của phase
    [Given("^Chủ nhật " + Q + " là ngày nghỉ tập của phase đó$")]
    public async Task SundayRest(string date)
    {
        var day = Date(date);
        Assert.Equal(DayOfWeek.Sunday, day.DayOfWeek);
        var phase = await phases.GetAsync(phases.Phase);
        Assert.DoesNotContain(phase.Sessions, s => s.Weekday == PhaseSession.WeekdayOf(day));
    }

    // @BR-f08-dashboard-tien-do-006: tiền đề — DB không có check-in các ngày đó
    [Given("^học viên " + Q + " không có check-in ngày " + Q + " và " + Q + "$")]
    public async Task NoCheckIns(string student, string first, string second)
    {
        var id = await students.EnsureAsync(student);
        Assert.Equal(0, await tracking.CheckInCountAsync(id, Date(first)));
        Assert.Equal(0, await tracking.CheckInCountAsync(id, Date(second)));
    }

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " không có check-in ngày " + Q + "$")]
    public async Task NoCheckIn(string student, string date) =>
        Assert.Equal(0, await tracking.CheckInCountAsync(await students.EnsureAsync(student), Date(date)));

    // @BR-f08-dashboard-tien-do-006
    [Given("^học viên " + Q + " đã check-in ngày " + Q + " và " + Q + ", chưa check-in hôm nay$")]
    public async Task CheckedInTwoDays(string student, string first, string second)
    {
        var id = await students.EnsureAsync(student);
        await tracking.CheckInAsync(id, Date(first), WeightOnly);
        await tracking.CheckInAsync(id, Date(second), WeightOnly);
        Assert.Equal(0, await tracking.CheckInCountAsync(id, Today));
    }

    // @BR-f08-dashboard-tien-do-006: check-in chỉ có cân nặng vẫn là đã check-in
    [Given("^check-in ngày " + Q + " và " + Q + " của học viên " + Q + " chỉ có cân nặng$")]
    public async Task WeightOnlyCheckIns(string first, string second, string student)
    {
        var id = await students.EnsureAsync(student);
        await tracking.CheckInAsync(id, Date(first), WeightOnly);
        await tracking.CheckInAsync(id, Date(second), WeightOnly);
    }

    // ---------- BR-007 ----------

    // @BR-f08-dashboard-tien-do-007
    [Given("^học viên " + Q + " đã check-in đủ hai ngày qua$")]
    public async Task CheckedInBothDays(string student)
    {
        var id = await dashboard.StudentAsync(student);
        await tracking.CheckInAsync(id, DayBefore, WeightOnly);
        await tracking.CheckInAsync(id, Yesterday, WeightOnly);
    }

    // @BR-f08-dashboard-tien-do-007
    [Given("^học viên " + Q + " có buổi " + Q + " dự kiến Chủ nhật " + Q + " chưa có nhật ký$")]
    public async Task PlannedSundayWithoutLog(string student, string session, string date)
    {
        var day = Date(date);
        Assert.Equal(DayOfWeek.Sunday, day.DayOfWeek);
        await RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, [(session, PhaseSession.WeekdayOf(day))]);
    }

    // @BR-f08-dashboard-tien-do-007: nhật ký Lưu dở / Bỏ buổi là đã ghi
    [Given("^học viên " + Q + @" có buổi dự kiến (thứ Bảy|Chủ nhật) (\d\d/\d\d) có nhật ký (Lưu dở|Bỏ buổi)$")]
    public async Task PlannedWithLog(string student, string weekday, string dayMonth, string status)
    {
        var day = DayOf(dayMonth);
        var session = $"Buổi {weekday}";
        var phaseId = await RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, [(session, PhaseSession.WeekdayOf(day))]);
        await tracking.LogAsync(students.Ids[student], phaseId, day, session,
            status == "Lưu dở" ? SessionLogStatus.Draft : SessionLogStatus.Skipped);
    }

    // @BR-f08-dashboard-tien-do-007 @ADR-f08-dashboard-tien-do-002: buổi dời xét theo ngày mới
    [Given("^học viên " + Q + @" có buổi dự kiến thứ Bảy (\d\d/\d\d) đã dời sang hôm nay$")]
    public async Task MovedToToday(string student, string dayMonth)
    {
        var day = DayOf(dayMonth);
        var phaseId = await RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, [("Buổi thứ Bảy", PhaseSession.WeekdayOf(day))]);
        await tracking.MoveAsync(phaseId, day, Today);
    }

    // @BR-f08-dashboard-tien-do-007: buổi hôm nay không xét
    [Given("^học viên " + Q + " có buổi dự kiến hôm nay chưa có nhật ký$")]
    public Task PlannedToday(string student) =>
        RunningAsync(student, Today.AddDays(-14), 4, CheckInMetric.Weight, dashboard.QuietSessions());

    // ---------- BR-008 ----------

    // @BR-f08-dashboard-tien-do-008: Đã nộp / nộp trễ (chỉ khác thời điểm nộp) / nộp lại sau Cần bổ sung → Đã nộp
    [Given("^học viên " + Q + @" có review tuần (\d+) (đã nộp|đã nộp trễ hạn|nộp lại sau khi coach yêu cầu bổ sung)$")]
    public async Task Review(string student, int week, string how)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        var submitted = how == "đã nộp trễ hạn" ? TrackingSeeder.Vn(Today, 9) : TrackingSeeder.Vn(Yesterday, 21);
        var id = await tracking.ReviewAsync(studentId, phaseId, week, submitted);
        dashboard.Reviews[(student, week)] = id;
        if (how != "nộp lại sau khi coach yêu cầu bổ sung")
            return;
        await tracking.ChangeReviewAsync(id, r => r.LegacyTransition(WeeklyReviewStatus.NeedsMoreInfo, submitted.AddHours(1)));
        await tracking.ChangeReviewAsync(id, r => r.LegacyTransition(WeeklyReviewStatus.Submitted, submitted.AddHours(2)));
    }

    // @BR-f08-dashboard-tien-do-008
    [Given("^học viên " + Q + @" có review tuần (\d+) và tuần (\d+) đã nộp$")]
    public async Task TwoReviews(string student, int first, int second)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        dashboard.Reviews[(student, first)] = await tracking.ReviewAsync(studentId, phaseId, first, TrackingSeeder.Vn(DayBefore, 21));
        dashboard.Reviews[(student, second)] = await tracking.ReviewAsync(studentId, phaseId, second, TrackingSeeder.Vn(Yesterday, 21));
    }

    // @BR-f08-dashboard-tien-do-008: Đã xem / Đã phản hồi / Cần bổ sung không còn chờ xem
    [Given("^học viên " + Q + @" chỉ có review tuần (\d+) ở trạng thái " + Q + "$")]
    public async Task ReviewIn(string student, int week, string status)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        var at = TrackingSeeder.Vn(Yesterday, 21);
        var id = await tracking.ReviewAsync(studentId, phaseId, week, at);
        Action<WeeklyReview> change = status switch
        {
            "Đã xem" => r => r.LegacyTransition(WeeklyReviewStatus.Viewed, at.AddHours(1)),
            "Đã phản hồi" => r => r.LegacyTransition(WeeklyReviewStatus.Responded, at.AddHours(2)),
            "Cần bổ sung" => r => r.LegacyTransition(WeeklyReviewStatus.NeedsMoreInfo, at.AddHours(2)),
            _ => throw new ArgumentException($"Trạng thái review lạ: {status}"),
        };
        await tracking.ChangeReviewAsync(id, change);
    }

    // ---------- BR-010 ----------

    // @BR-f08-dashboard-tien-do-010: review tuần 3 + thiếu check-in hôm qua + phase kết thúc sau 4 ngày, không phase kế tiếp, tài khoản đã kích hoạt
    [Given("^học viên " + Q + @" có review tuần (\d+) đã nộp, thiếu check-in 1 ngày, phase đang chạy còn 4 ngày và chưa có phase kế tiếp$")]
    public async Task ManyTasks(string student, int week)
    {
        var studentId = await dashboard.StudentAsync(student);
        var end = Today.AddDays(4);
        var phaseId = await dashboard.RunningAsync(student, RunningName, end.AddDays(-27), 4, dashboard.QuietSessions(), CheckInMetric.Weight);
        await tracking.CheckInAsync(studentId, DayBefore, WeightOnly);
        await tracking.ReviewAsync(studentId, phaseId, week, TrackingSeeder.Vn(Yesterday, 21));
    }

    // @BR-f08-dashboard-tien-do-010: đủ check-in, đủ nhật ký cho mọi buổi dự kiến hai ngày qua, phase còn 20 ngày, có phase kế tiếp Nháp
    [Given("^học viên " + Q + " đang coaching, đủ check-in và nhật ký, phase đang chạy còn 20 ngày và đã có phase kế tiếp$")]
    public async Task NoTasks(string student)
    {
        var studentId = await dashboard.StudentAsync(student);
        var end = Today.AddDays(20);
        var phaseId = await dashboard.RunningAsync(student, RunningName, end.AddDays(-27), 4, DashboardApi.FullWeek, CheckInMetric.Weight);
        foreach (var day in new[] { DayBefore, Yesterday })
        {
            await tracking.CheckInAsync(studentId, day, WeightOnly);
            if (DashboardApi.FullWeek.FirstOrDefault(s => s.Weekday == PhaseSession.WeekdayOf(day)) is { Session: { } session })
                await tracking.LogAsync(studentId, phaseId, day, session, SessionLogStatus.Completed);
        }
        await lifecycle.CreateDraftAsync(student, "Phase kế tiếp", end.AddDays(1), 4);
    }

    // ---------- BR-016 ----------

    // @BR-f08-dashboard-tien-do-016
    [Given("^học viên " + Q + " check-in lúc " + Q + @" và nộp review tuần (\d+) lúc " + Q + "$")]
    public async Task CheckInThenReview(string student, string checkInAt, int week, string reviewAt)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        var at = At(checkInAt);
        await tracking.CheckInAsync(studentId, StepText.VietnamDate(at), WeightOnly, at);
        dashboard.Reviews[(student, week)] = await tracking.ReviewAsync(studentId, phaseId, week, At(reviewAt));
    }

    // @BR-f08-dashboard-tien-do-016
    [Given("^học viên " + Q + @" nộp review tuần (\d+) lúc " + Q + "$")]
    public async Task SubmitReviewAt(string student, int week, string at)
    {
        var (studentId, phaseId) = await ReviewOwnerAsync(student);
        dashboard.Reviews[(student, week)] = await tracking.ReviewAsync(studentId, phaseId, week, At(at));
    }

    // @BR-f08-dashboard-tien-do-016: sửa check-in ngày cũ là hoạt động mới (theo thời điểm sửa)
    [Given("^học viên " + Q + " sửa check-in ngày " + Q + " lúc " + Q + "$")]
    public async Task CorrectCheckIn(string student, string date, string at)
    {
        var studentId = await dashboard.StudentAsync(student);
        await tracking.CheckInAsync(studentId, Date(date), WeightOnly);
        await tracking.CorrectCheckInAsync(studentId, Date(date), WeightOnly with { WeightKg = 72.1m }, At(at));
    }

    // @BR-f08-dashboard-tien-do-016
    [Given("^học viên " + Q + " chưa kích hoạt tài khoản, được gửi thông tin đăng nhập lần gần nhất lúc " + Q + "$")]
    public async Task CredentialsSentAt(string student, string at) =>
        await tracking.CredentialsSentAsync(await dashboard.StudentAsync(student, activated: false), At(at));

    // @BR-f08-dashboard-tien-do-016: hành động của coach không phải hoạt động của học viên
    [Given(@"^coach phản hồi review tuần (\d+) đó lúc " + Q + "$")]
    public Task CoachRespondedToThat(int week, string at) =>
        tracking.ChangeReviewAsync(dashboard.Reviews[(dashboard.ThatStudent, week)], r => r.LegacyTransition(WeeklyReviewStatus.Responded, At(at)));

    // ---------- BR-029 (qua dashboard) ----------

    // @BR-f08-dashboard-tien-do-029
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, theo dõi cân nặng hằng ngày, chưa kết thúc$")]
    public async Task OverdueTracking(string student, string phase, string start, int weeks)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Date(start), weeks, DashboardApi.FullWeek, CheckInMetric.Weight);
    }

    // @BR-f08-dashboard-tien-do-029
    [Given("^học viên đó không có check-in ngày " + Q + " và " + Q + "$")]
    public Task ThatHasNoCheckIns(string first, string second) => NoCheckIns(dashboard.ThatStudent, first, second);

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-016
    [Then("^hoạt động gần nhất của học viên " + Q + " là " + Q + " lúc " + Q + "$")]
    public void LastActivityIs(string student, string text, string at)
    {
        var activity = dashboard.Row(student).LastActivity;
        Assert.NotNull(activity);
        Assert.Equal(text, DashboardText.Activity(activity));
        Assert.Equal(At(at), activity.At);
    }
}
