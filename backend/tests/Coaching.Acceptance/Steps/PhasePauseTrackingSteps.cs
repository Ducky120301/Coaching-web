using Coaching.Acceptance.Support;
using Coaching.Domain.Plans;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>
/// F10 Task 7 — phase Tạm dừng / đã lùi trong việc cần xử lý (BR-f10-chuyen-phase-031, 032) và tiến độ (BR-023). "Phase đó" = phase dựng bởi
/// `học viên "…" có phase đang chạy từ "…", N tuần` của F08 (PhaseApi.CurrentPhase).
/// </summary>
[Binding]
public sealed class PhasePauseTrackingSteps(PhaseApi phases, PhaseStateSeeder seeder, DashboardApi dashboard, ProgressApi progress)
{
    private const string Q = @"""([^""]*)""";

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    // ---------- Given (dashboard) ----------

    // @BR-f10-chuyen-phase-031
    [Given("^phase đó đã tạm dừng từ " + Q + "$")]
    public Task ThatPausedFrom(string from) => seeder.PausedAsync(phases.IdOf(phases.Phase), Date(from));

    // @BR-f10-chuyen-phase-032: khoảng dừng đã đóng N ngày từ ngày đầu tuần 2
    [Given("^phase đó đã từng tạm dừng " + @"(\d+)" + " ngày, ngày kết thúc dự kiến " + Q + "$")]
    public async Task ThatPausedBefore(int days, string end)
    {
        var detail = await phases.GetAsync(phases.Phase);
        await seeder.PastPauseAsync(detail.Id, detail.StartDate.AddDays(7), days);
        Assert.Equal(Date(end), (await phases.GetAsync(phases.Phase)).EndDate);
    }

    // @BR-f10-chuyen-phase-032
    [Given("^phase đó đã được gia hạn " + @"(\d+)" + " tuần, ngày kết thúc dự kiến " + Q + "$")]
    public async Task ThatExtended(int weeks, string end)
    {
        await seeder.WeeksAsync(phases.IdOf(phases.Phase), weeks);
        Assert.Equal(Date(end), (await phases.GetAsync(phases.Phase)).EndDate);
    }

    // ---------- tiến độ ----------

    // @BR-f10-chuyen-phase-023
    [When("^coach xem tiến độ phase " + Q + "$")]
    public Task ViewProgress(string phase) => progress.ViewAsync(phase, phases.Student);

    // @BR-f10-chuyen-phase-023: với mọi tuần chạm khoảng [từ, đến], số buổi dự kiến (tới hôm qua) = số ngày có buổi theo lịch tuần NGOÀI khoảng đó → không
    // buổi nào trong khoảng bị coi là dự kiến (nên không thể bị tính bỏ lỡ)
    [Then("^tiến độ phase " + Q + " không có buổi bỏ lỡ nào trong " + Q + " đến " + Q + "$")]
    public async Task NoMissedSessionsIn(string phase, string from, string to)
    {
        var detail = await phases.GetAsync(phase);
        var weekdays = detail.Sessions.Where(s => s.Weekday is not null).Select(s => s.Weekday!.Value).ToHashSet();
        var yesterday = progress.Today.AddDays(-1);
        var (lo, hi) = (Date(from), Date(to));
        var touched = progress.Last!.Weeks.Where(w => w.From <= hi && w.To >= lo).ToList();
        Assert.NotEmpty(touched);
        foreach (var week in touched)
        {
            var expected = 0;
            for (var day = week.From; day <= (week.To < yesterday ? week.To : yesterday); day = day.AddDays(1))
            {
                if ((day < lo || day > hi) && weekdays.Contains(PhaseSession.WeekdayOf(day)))
                    expected++;
            }
            Assert.Equal(expected, week.Sessions.Planned);
        }
    }

    // ---------- Then (dashboard) ----------

    // @BR-f10-chuyen-phase-032
    [Then("^việc sắp hết phase của học viên " + Q + " nêu còn " + Q + " ngày$")]
    public void EndingDays(string student, string days) =>
        Assert.Equal(int.Parse(days, System.Globalization.CultureInfo.InvariantCulture),
            Assert.Single(dashboard.Row(student).Tasks, t => t.Kind == "ending").Days);
}
