using System.Net;
using Coaching.Acceptance.Support;
using Coaching.Application.Client;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F11 Task 5 — lịch tuần và giáo án phía học viên (@ADR-f11-hom-nay-lich-dinh-duong-005). Then theo ngày ("thứ Tư "02/12/2026" có buổi …") luôn đọc lại lịch
/// của "phase đó" (PhaseApi.CurrentPhase) nên dùng được sau lệnh dời của Task 6. "Lịch tuần … giữ nguyên" so các lần dời trong DB với ảnh chụp
/// MyPlanApi.SnapshotMovesAsync lấy NGAY TRƯỚC lệnh dời (Task 6).
/// </summary>
[Binding]
public sealed class StudentWeekSteps(MyPlanApi myPlan, PhaseApi phases, StudentApi students)
{
    private const string Q = @"""([^""]*)""";
    private const string W = PhaseSessionApi.WeekdayPattern;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private Guid ThatPhase => phases.IdOf(phases.Phase);

    private async Task<MyDayDto> DayAsync(string weekday, string date)
    {
        var day = Date(date);
        Assert.Equal(PhaseSessionApi.Weekday(weekday), PhaseSession.WeekdayOf(day));
        return await myPlan.DayAsync(ThatPhase, day);
    }

    // ---------- When ----------

    // @BR-f14-chinh-hanh-vi-nho-004: không assert 200 — tuần ngoài tuần xem được thì Then đọc LastWeekStatus
    [When(@"^học viên xem lịch tuần (\d+) của phase " + Q + "$")]
    public Task ViewWeek(int week, string phase) => myPlan.TryWeekAsync(phases.IdOf(phase), week);

    [When("^học viên xem lịch phase " + Q + " từ " + Q + " tới " + Q + "$")]
    public Task ViewRange(string phase, string from, string to) => myPlan.RangeAsync(phases.IdOf(phase), Date(from), Date(to));

    // @BR-f11-hom-nay-lich-dinh-duong-001 @BR-f11-hom-nay-lich-dinh-duong-002
    [When("^học viên xem giáo án phase " + Q + "$")]
    public Task ViewPlan(string phase) => myPlan.ViewPlanAsync(phases.IdOf(phase));

    // NFR-f11-hom-nay-lich-dinh-duong-001: học viên đã đăng nhập xem phase (theo Id) của học viên khác
    [When("^học viên " + Q + " xem giáo án phase " + Q + " của học viên " + Q + "$")]
    public Task ViewOthersPlan(string viewer, string phase, string owner)
    {
        Assert.True(students.Ids.ContainsKey(owner));
        return myPlan.TryWeekAsync(phases.IdOf(phase), 1, viewer);
    }

    // ---------- Then: giáo án ----------

    // @BR-f11-hom-nay-lich-dinh-duong-001
    [Then("^học viên thấy buổi " + Q + " có bài " + Q + "$")]
    public void SeesSessionWithExercise(string session, string exercise)
    {
        Assert.Equal(HttpStatusCode.OK, myPlan.LastWeekStatus);
        Assert.Contains(myPlan.LastWeek!.Days.SelectMany(d => d.Sessions), s => s.Name == session && s.Exercises.Any(e => e.Name == exercise));
    }

    // @BR-f11-hom-nay-lich-dinh-duong-002: chỉ tên + ngày hẹn; lịch của phase Đã lên lịch không xem được
    [Then("^học viên chỉ biết tên " + Q + " và ngày bắt đầu " + Q + ", không thấy buổi, bài hay thực đơn$")]
    public void OnlyNameAndStart(string phase, string start)
    {
        var today = myPlan.LastToday!;
        Assert.Equal((phase, Date(start)), (today.Upcoming!.Name, today.Upcoming.StartDate));
        Assert.Null(today.Phase);
        Assert.Null(today.Session);
        Assert.Null(today.Menu);
        Assert.Equal(HttpStatusCode.NotFound, myPlan.LastWeekStatus);
    }

    // ---------- Then: tuần xem được ----------

    // @BR-f14-chinh-hanh-vi-nho-004
    [Then(@"^tuần (\d+) của phase " + Q + " từ " + Q + " tới " + Q + "$")]
    public void WeekRange(int week, string phase, string from, string to)
    {
        var shown = myPlan.LastWeek ?? throw new InvalidOperationException("Chưa xem lịch tuần.");
        Assert.Equal((week, Date(from), Date(to)), (shown.Number, shown.Start, shown.End));
    }

    // @BR-f14-chinh-hanh-vi-nho-004
    [Then(@"^phase " + Q + @" vẫn có (\d+) tuần dự kiến$")]
    public void PlannedWeeks(string phase, int weeks) => Assert.Equal(weeks, myPlan.LastWeek!.Phase.Weeks);

    // @BR-f14-chinh-hanh-vi-nho-004
    [Then("^việc xem lịch bị từ chối vì tuần không thuộc phase$")]
    public void WeekRejected() => Assert.Equal(HttpStatusCode.BadRequest, myPlan.LastWeekStatus);

    // ---------- Then: theo ngày (đọc lại lịch) ----------

    [Then("^" + W + " " + Q + " có buổi " + Q + "$")]
    public async Task DayHas(string weekday, string date, string session) =>
        Assert.Contains((await DayAsync(weekday, date)).Sessions, s => s.Name == session);

    // @BR-f11-hom-nay-lich-dinh-duong-005
    [Then("^" + W + " " + Q + " có buổi " + Q + " và " + W + " " + Q + " có buổi " + Q + "$")]
    public async Task TwoDaysHave(string firstDay, string firstDate, string first, string secondDay, string secondDate, string second)
    {
        Assert.Contains((await DayAsync(firstDay, firstDate)).Sessions, s => s.Name == first);
        Assert.Contains((await DayAsync(secondDay, secondDate)).Sessions, s => s.Name == second);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-006
    [Then("^" + W + " " + Q + " có buổi " + Q + " với bài " + Q + "$")]
    public async Task DayHasWithExercise(string weekday, string date, string session, string exercise)
    {
        var found = Assert.Single((await DayAsync(weekday, date)).Sessions, s => s.Name == session);
        Assert.Contains(found.Exercises, e => e.Name == exercise);
    }

    // @BR-f11-hom-nay-lich-dinh-duong-007
    [Then("^các ngày từ " + Q + " tới " + Q + " không có buổi$")]
    public async Task NoSessionsBetween(string from, string to)
    {
        for (var day = Date(from); day <= Date(to); day = day.AddDays(1))
            Assert.Empty((await myPlan.DayAsync(ThatPhase, day)).Sessions);
    }

    [Then("^" + W + " " + Q + " là ngày nghỉ$")]
    public async Task IsRestDay(string weekday, string date) => Assert.Empty((await DayAsync(weekday, date)).Sessions);

    // @BR-f11-hom-nay-lich-dinh-duong-017
    [Then(@"^tuần (\d+) của phase " + Q + @" vẫn có (\d+) buổi$")]
    public async Task WeekStillHas(int week, string phase, int count) =>
        Assert.Equal(count, (await myPlan.WeekAsync(phases.IdOf(phase), week)).Days.Sum(d => d.Sessions.Count));

    // @BR-f11-hom-nay-lich-dinh-duong-017
    [Then(@"^tuần (\d+) của phase " + Q + " có đúng một buổi " + Q + ", vào " + W + " " + Q + "$")]
    public async Task WeekHasExactlyOne(int week, string phase, string session, string weekday, string date)
    {
        var day = Date(date);
        Assert.Equal(PhaseSessionApi.Weekday(weekday), PhaseSession.WeekdayOf(day));
        var placed = (await myPlan.WeekAsync(phases.IdOf(phase), week)).Days
            .SelectMany(d => d.Sessions.Select(s => (d.Date, s.Name))).Where(p => p.Name == session).ToList();
        Assert.Equal((day, session), Assert.Single(placed));
    }

    // lệnh dời bị từ chối thì các lần dời của phase y như ngay trước lệnh (ảnh chụp do When của Task 6 lấy)
    [Then("^lịch tuần của phase " + Q + " giữ nguyên$")]
    public async Task ScheduleUnchanged(string phase) =>
        Assert.Equal(myPlan.MovesSnapshot ?? throw new InvalidOperationException("When dời buổi phải gọi MyPlanApi.SnapshotMovesAsync trước lệnh."),
            await myPlan.MovesAsync(phases.IdOf(phase)));
}
