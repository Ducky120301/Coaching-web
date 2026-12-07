using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 5 — tiến độ phase: buổi, trung bình check-in, volume, chỉ tiêu theo phiên bản, ngày quá hạn.</summary>
[Binding]
public sealed class PhaseProgressSteps(AcceptanceContext ctx, ProgressApi progress, DashboardApi dashboard, StudentApi students, PhaseApi phases,
    PlanExerciseApi planExercises, PhaseLifecycleApi lifecycle, TrackingSeeder tracking)
{
    private const string Q = @"""([^""]*)""";

    private DateOnly Today => progress.Today;

    private static DateOnly Date(string ddMMyyyy) => StepText.ParseDate(ddMMyyyy);

    private static CheckInValues Weight(decimal kg) => new(kg, null, null, null, null, null);

    private Guid StudentId(string name) => students.Ids[name];

    private static IReadOnlyList<(string Session, int Weekday)> First(int count) => ProgressApi.MonWedToSat.Take(count).ToList();

    private async Task LogAsync(string student, Guid phaseId, DateOnly day, SessionLogStatus status, IReadOnlyList<SetEntry>? sets = null) =>
        await tracking.LogAsync(StudentId(student), phaseId, day, "Buổi tập", status, sets);

    private static TargetsCommand StepsRange(string from, string to, string? weight = null) =>
        new(new TargetCommand("Range", ProgressApi.Number(from), ProgressApi.Number(to)), null, null, null, weight);

    private ProgressMetricDto MetricOf(int week, string name) =>
        progress.Week(week).Metrics.Single(m => m.Code == ProgressText.Codes[name]);

    // ---------- Given: buổi ----------

    // @BR-f08-dashboard-tien-do-018
    [Given("^học viên " + Q + @" có tuần 1 của phase " + Q + @" đã xong với (\d+) buổi Hoàn thành, (\d+) buổi Lưu dở và (\d+) buổi Bỏ buổi$")]
    public async Task FirstWeekLogs(string student, string phase, int completed, int draft, int skipped)
    {
        var phaseId = await progress.EnsurePhaseAsync(student, phase);
        var start = await progress.StartOfAsync(phase);
        var days = ProgressApi.PlannedDays(ProgressApi.MonWedToSat, start, start.AddDays(6));
        Assert.Equal(completed + draft + skipped, days.Count);
        for (var i = 0; i < days.Count; i++)
            await LogAsync(student, phaseId, days[i], i < completed ? SessionLogStatus.Completed : i < completed + draft ? SessionLogStatus.Draft : SessionLogStatus.Skipped);
    }

    // @BR-f08-dashboard-tien-do-019: lịch T3 → T7 (có buổi hôm nay khi hôm nay là thứ Ba)
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) buổi mỗi tuần, đã hoàn thành (\d+) buổi trong (\d+) tuần đầu$")]
    public async Task RunningWithCompleted(string student, string phase, string start, int perWeek, int completed, int weeks)
    {
        await dashboard.StudentAsync(student);
        var sessions = ProgressApi.TueToSat.Take(perWeek).ToList();
        var phaseId = await dashboard.RunningAsync(student, phase, Date(start), 4, sessions, CheckInMetrics.Default);
        foreach (var day in ProgressApi.PlannedDays(sessions, Date(start), Date(start).AddDays(7 * weeks - 1)).Take(completed))
            await LogAsync(student, phaseId, day, SessionLogStatus.Completed);
    }

    // @BR-f08-dashboard-tien-do-019: tiền đề — hôm nay có buổi dự kiến (chưa vào số buổi dự kiến)
    [Given("^phase đó có buổi dự kiến hôm nay$")]
    public async Task PlannedToday()
    {
        var phase = await phases.GetAsync(phases.Phase);
        Assert.Contains(phase.Sessions, s => s.Weekday == PhaseSession.WeekdayOf(Today));
    }

    // @BR-f08-dashboard-tien-do-019: lịch có buổi thứ Sáu; hôm nay ≥ ngày đầu tuần 3 để tuần 2 đã qua
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) buổi mỗi tuần, có buổi thứ Sáu$")]
    public async Task RunningWithFriday(string student, string phase, string start, int perWeek)
    {
        await progress.EnsureTodayAsync(Date(start).AddDays(14));
        await dashboard.StudentAsync(student);
        var sessions = First(perWeek);
        Assert.Contains(sessions, s => s.Weekday == 4);
        await dashboard.RunningAsync(student, phase, Date(start), 4, sessions, CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-003: Bản 2 (qua Phase.CreateVersion) bỏ buổi thứ Sáu từ thứ Tư
    [Given("^Bản 2 của phase đó hiệu lực từ thứ Tư " + Q + " bỏ buổi thứ Sáu$")]
    public async Task VersionDropsFriday(string date)
    {
        Assert.Equal(DayOfWeek.Wednesday, Date(date).DayOfWeek);
        await tracking.VersionAsync(phases.IdOf(phases.Phase), Date(date),
            c => c with { Sessions = c.Sessions.Where(s => s.Weekday != 4).ToList(), SessionsPerWeek = c.SessionsPerWeek - 1 });
    }

    // @BR-f08-dashboard-tien-do-019: phase bắt đầu thứ Hai 09/11/2026 (tuần 1 = 09–15/11), hôm nay ≥ 23/11
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) buổi mỗi tuần$")]
    public async Task RunningPerWeek(string student, string phase, int perWeek)
    {
        var start = new DateOnly(2026, 11, 9);
        await progress.EnsureTodayAsync(start.AddDays(14));
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, start, 4, First(perWeek), CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-019 @ADR-f08-dashboard-tien-do-002
    [Given(@"^buổi thứ Hai của tuần (\d+) được dời sang thứ Ba$")]
    public async Task MondayMovedToTuesday(int week)
    {
        var start = await progress.StartOfAsync(phases.Phase);
        var monday = start.AddDays(7 * (week - 1));
        while (monday.DayOfWeek != DayOfWeek.Monday)
            monday = monday.AddDays(1);
        await tracking.MoveAsync(phases.IdOf(phases.Phase), monday, monday.AddDays(1));
    }

    // @BR-f08-dashboard-tien-do-019: phase kết thúc hôm nay, đủ N tuần
    [Given("^học viên " + Q + " có phase " + Q + @" đã kết thúc, (\d+) tuần, (\d+) buổi mỗi tuần, đã hoàn thành (\d+) buổi$")]
    public async Task EndedWithCompleted(string student, string phase, int weeks, int perWeek, int completed)
    {
        await dashboard.StudentAsync(student);
        var start = Today.AddDays(-(7 * weeks - 1));
        var sessions = First(perWeek);
        var phaseId = await dashboard.EndedAsync(student, phase, start, weeks, Today, sessions, CheckInMetrics.Default);
        foreach (var day in ProgressApi.PlannedDays(sessions, start, Today).Take(completed))
            await LogAsync(student, phaseId, day, SessionLogStatus.Completed);
    }

    // ---------- Given: check-in, volume ----------

    // @BR-f08-dashboard-tien-do-020: "72,5 / 72,8 / …" ở N ngày đầu tuần 1
    [Given("^học viên " + Q + " có tuần 1 đã xong, nhập cân nặng (.+) kg ở " + @"(\d+) ngày, (\d+) ngày không nhập$")]
    public async Task FirstWeekWeights(string student, string values, int days, int empty)
    {
        await progress.EnsurePhaseAsync(student);
        var start = await progress.StartOfAsync("Phase 2");
        var weights = values.Split(" / ").Select(ProgressApi.Number).ToList();
        Assert.Equal((days, 7), (weights.Count, days + empty));
        for (var i = 0; i < weights.Count; i++)
            await tracking.CheckInAsync(StudentId(student), start.AddDays(i), Weight(weights[i]));
    }

    // @BR-f08-dashboard-tien-do-020
    [Given(@"^hôm nay là ngày thứ (\d+) của tuần (\d+)$")]
    public void TodayIsDayOfWeek(int day, int week) => progress.DayInPhase = 7 * (week - 1) + day - 1;

    // @BR-f08-dashboard-tien-do-020: N ngày đầu của tuần W (không quá hôm nay)
    [Given("^học viên " + Q + @" đã nhập cân nặng (\d+) ngày trong tuần (\d+)$")]
    public async Task WeightDaysInWeek(string student, int days, int week)
    {
        await progress.EnsurePhaseAsync(student);
        var weekStart = (await progress.StartOfAsync("Phase 2")).AddDays(7 * (week - 1));
        for (var i = 0; i < days; i++)
        {
            Assert.True(weekStart.AddDays(i) <= Today);
            await tracking.CheckInAsync(StudentId(student), weekStart.AddDays(i), Weight(72.5m + i * 0.1m));
        }
    }

    // @BR-f08-dashboard-tien-do-020: 0 là giá trị hợp lệ
    [Given("^học viên " + Q + @" có tuần 1 đã xong, nhập bước ([\d.]+) ở (\d+) ngày và (\d+) ở (\d+) ngày$")]
    public async Task FirstWeekSteps(string student, string steps, int days, int other, int otherDays)
    {
        await progress.EnsurePhaseAsync(student);
        var start = await progress.StartOfAsync("Phase 2");
        var values = Enumerable.Repeat((int)ProgressApi.Number(steps), days).Concat(Enumerable.Repeat(other, otherDays)).ToList();
        for (var i = 0; i < values.Count; i++)
            await tracking.CheckInAsync(StudentId(student), start.AddDays(i), new CheckInValues(null, values[i], null, null, null, null));
    }

    // @BR-f08-dashboard-tien-do-020
    [Given("^học viên " + Q + " có tuần 1 đã xong, không nhập ngủ ngày nào$")]
    public async Task FirstWeekNoSleep(string student)
    {
        await progress.EnsurePhaseAsync(student);
        var start = await progress.StartOfAsync("Phase 2");
        await tracking.CheckInAsync(StudentId(student), start, Weight(72.5m));
    }

    // @BR-f08-dashboard-tien-do-021: một nhật ký Hoàn thành ngày đầu tuần 1
    [Given("^học viên " + Q + " ghi bài " + Q + @" trong tuần 1 gồm (\d+) set (\d+) kg × (\d+) reps, (\d+) set (\d+) kg × (\d+) reps và (\d+) set (\d+) kg chưa có reps$")]
    public async Task LoggedSets(string student, string exercise, int n1, int kg1, int reps1, int n2, int kg2, int reps2, int n3, int kg3)
    {
        var phaseId = await progress.EnsurePhaseAsync(student);
        var id = await planExercises.EnsureExerciseAsync(exercise);
        var sets = Enumerable.Repeat(new SetEntry(id, exercise, kg1, reps1), n1)
            .Concat(Enumerable.Repeat(new SetEntry(id, exercise, kg2, reps2), n2))
            .Concat(Enumerable.Repeat(new SetEntry(id, exercise, kg3, null), n3))
            .ToList();
        await LogAsync(student, phaseId, await progress.StartOfAsync("Phase 2"), SessionLogStatus.Completed, sets);
    }

    // @BR-f08-dashboard-tien-do-021: buổi Lưu dở vẫn góp vào volume
    [Given("^học viên " + Q + " có buổi Lưu dở trong tuần 1 ghi bài " + Q + @" (\d+) set (\d+) kg × (\d+) reps$")]
    public async Task DraftLogSets(string student, string exercise, int count, int kg, int reps)
    {
        var phaseId = await progress.EnsurePhaseAsync(student);
        var id = await planExercises.EnsureExerciseAsync(exercise);
        await LogAsync(student, phaseId, await progress.StartOfAsync("Phase 2"), SessionLogStatus.Draft,
            Enumerable.Repeat(new SetEntry(id, exercise, kg, reps), count).ToList());
    }

    // ---------- Given: chỉ tiêu và thực tế ----------

    // @BR-f08-dashboard-tien-do-023
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) tuần, đang ở ngày thứ (\d+) của tuần (\d+), đã nhập cân nặng (\d+) ngày trong tuần (\d+)$")]
    public async Task MidPhaseWeights(string student, string phase, int weeks, int day, int week, int days, int inWeek)
    {
        var start = Today.AddDays(-(7 * (week - 1) + day - 1));
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, start, weeks, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        var weekStart = start.AddDays(7 * (inWeek - 1));
        for (var i = 0; i < days; i++)
            await tracking.CheckInAsync(StudentId(student), weekStart.AddDays(i), Weight(72.5m));
    }

    // @BR-f08-dashboard-tien-do-023: chỉ tiêu buổi tập = số buổi dự kiến của tuần
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) buổi mỗi tuần, tuần 1 đã xong$")]
    public async Task FirstWeekDone(string student, string phase, int perWeek)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today.AddDays(-7), 4, First(perWeek), CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-023: phase N tuần kết thúc hôm qua
    [Given("^học viên " + Q + " có phase " + Q + @" (\d+) tuần đã kết thúc$")]
    public async Task EndedWeeks(string student, string phase, int weeks)
    {
        await dashboard.StudentAsync(student);
        await dashboard.EndedAsync(student, phase, Today.AddDays(-7 * weeks), weeks, Today.AddDays(-1), ProgressApi.MonWedToSat,
            CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-023: phase đang chạy từ 7 ngày trước (tuần 2 bắt đầu hôm nay) với chỉ tiêu bước
    [Given("^phase " + Q + " của học viên " + Q + @" có chỉ tiêu bước ([\d.]+)–([\d.]+)$")]
    public async Task StepsTarget(string phase, string student, string from, string to)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today.AddDays(-7), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default, StepsRange(from, to));
    }

    // @BR-f08-dashboard-tien-do-023: Bản 2 hiệu lực ngày đầu tuần 2
    [Given(@"^Bản 2 đổi chỉ tiêu bước thành ([\d.]+)–([\d.]+) từ ngày đầu tuần 2$")]
    public async Task VersionStepsTarget(string from, string to)
    {
        var start = await progress.StartOfAsync(phases.Phase);
        await tracking.VersionAsync(phases.IdOf(phases.Phase), start.AddDays(7), c => c with
        {
            Targets = c.Targets with { Steps = new ActivityTarget(TargetKind.Range, ProgressApi.Number(from), ProgressApi.Number(to)) },
        });
    }

    // @BR-f08-dashboard-tien-do-024: học viên mặc định "Hoàng Minh Đức" (bước When nêu tên)
    [Given("^phase " + Q + " có chỉ tiêu cân nặng " + Q + @" và chỉ tiêu bước ([\d.]+)–([\d.]+)$")]
    public async Task WeightAndStepsTargets(string phase, string weight, string from, string to)
    {
        var student = dashboard.ThatStudent;
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today.AddDays(-7), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default,
            StepsRange(from, to, weight));
    }

    // @BR-f08-dashboard-tien-do-024: 5 ngày đầu tuần cùng cân nặng và bước; tuân thủ ăn là số nguyên mỗi ngày, trung bình đúng giá trị nêu
    [Given(@"^tuần (\d+) học viên " + Q + @" có cân nặng trung bình ([\d,]+) kg, bước trung bình ([\d.]+), tuân thủ ăn trung bình ([\d,]+)$")]
    public async Task WeekAverages(int week, string student, string weight, string steps, string diet)
    {
        var weekStart = (await progress.StartOfAsync(phases.Phase)).AddDays(7 * (week - 1));
        const int days = 5;
        var total = (int)(ProgressApi.Number(diet) * days);
        for (var i = 0; i < days; i++)
        {
            var adherence = (byte)(total / days + (i < total % days ? 1 : 0));
            await tracking.CheckInAsync(StudentId(student), weekStart.AddDays(i),
                new CheckInValues(ProgressApi.Number(weight), (int)ProgressApi.Number(steps), null, null, adherence, null));
        }
    }

    // @BR-f08-dashboard-tien-do-025: chỉ số mặc định (không vòng eo), tuần 1 bắt đầu hôm nay
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi cân nặng, bước, ngủ, tuân thủ, không theo dõi vòng eo$")]
    public async Task DefaultMetrics(string phase, string student)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Today, 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
    }

    // ---------- Given: ngày quá hạn ----------

    // @BR-f08-dashboard-tien-do-029
    [Given("^học viên " + Q + " có phase " + Q + " đang chạy từ " + Q + @", (\d+) tuần, chưa kết thúc, cân nặng ngày " + Q + @" là (\d+) kg$")]
    public async Task OverdueWithWeight(string student, string phase, string start, int weeks, string day, int kg)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, Date(start), weeks, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        await tracking.CheckInAsync(StudentId(student), Date(day), Weight(kg));
    }

    // @BR-f08-dashboard-tien-do-029
    [Given(@"^học viên đó check-in cân nặng (\d+) kg ngày " + Q + "$")]
    public Task ThatChecksInWeight(int kg, string day) =>
        tracking.CheckInAsync(StudentId(dashboard.ThatStudent), Date(day), Weight(kg));

    // ---------- When ----------

    [When("^coach xem tiến độ phase " + Q + " của học viên " + Q + "$")]
    public Task ViewProgress(string phase, string student) => progress.ViewAsync(phase, student);

    // NFR-f08-dashboard-tien-do-002
    [When("^học viên đó đăng nhập web học viên và yêu cầu xem tiến độ phase " + Q + " trong khu vực coach$")]
    public async Task StudentRequestsProgress(string phase)
    {
        await lifecycle.LoginStudentAsync();
        await ctx.GetAsync(ProgressApi.Url(StudentId(dashboard.ThatStudent), phases.IdOf(phase)), lifecycle.StudentToken);
    }

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-018
    [Then(@"^tuần (\d+) có (\d+) buổi hoàn thành$")]
    public void WeekCompleted(int week, int count) => Assert.Equal(count, progress.Week(week).Sessions.Completed);

    // @BR-f08-dashboard-tien-do-019
    [Then("^buổi hoàn thành của phase là " + Q + "$")]
    public void PhaseCompleted(string ratio) => Assert.Equal(ratio, ProgressText.Ratio(progress.Last!.Summary.Sessions));

    // @BR-f08-dashboard-tien-do-019
    [Then(@"^tuần (\d+) có (\d+) buổi dự kiến$")]
    public void WeekPlanned(int week, int count) => Assert.Equal(count, progress.Week(week).Sessions.Planned);

    // @BR-f08-dashboard-tien-do-020
    [Then(@"^(cân nặng|bước|ngủ) trung bình tuần (\d+) là " + Q + " trên " + Q + "$")]
    public void WeekAverageOn(string metric, int week, string value, string days)
    {
        WeekAverage(metric, week, value);
        WeekAverageDays(metric, week, days);
    }

    // @BR-f08-dashboard-tien-do-020
    [Then(@"^(cân nặng|bước|ngủ) trung bình tuần (\d+) tính trên " + Q + "$")]
    public void WeekAverageDays(string metric, int week, string days) =>
        Assert.Equal(days, ProgressText.Days(MetricOf(week, metric), progress.Week(week)));

    // @BR-f08-dashboard-tien-do-020
    [Then(@"^(cân nặng|bước|ngủ) trung bình tuần (\d+) là " + Q + "$")]
    public void WeekAverage(string metric, int week, string value)
    {
        var m = MetricOf(week, metric);
        Assert.Equal(value, ProgressText.Value(m.Code, m.Average));
    }

    // @BR-f08-dashboard-tien-do-021
    [Then("^volume bài " + Q + @" tuần (\d+) là " + Q + "$")]
    public void WeekVolume(string exercise, int week, string kg) =>
        Assert.Equal(kg, ProgressText.Kg(progress.Week(week).Volume.Single(v => v.Name == exercise).Kg));

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^chỉ tiêu và thực tế có tuần (\d+(?:, \d+)*), chưa có tuần (\d+) trở đi$")]
    public void WeeksUpTo(string list, int notFrom)
    {
        Assert.Equal(list.Split(", ").Select(int.Parse), progress.Last!.Weeks.Select(w => w.Number));
        Assert.DoesNotContain(progress.Last.Weeks, w => w.Number >= notFrom);
    }

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^cân nặng tuần (\d+) tính trên " + Q + "$")]
    public void WeightDays(int week, string days) => WeekAverageDays("cân nặng", week, days);

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^chỉ tiêu buổi tập của tuần (\d+) là (\d+) buổi$")]
    public void SessionTarget(int week, int count) => Assert.Equal(count, progress.Week(week).Sessions.Planned);

    // @BR-f08-dashboard-tien-do-023 @BR-f08-dashboard-tien-do-029: có (ít nhất) các tuần đã nêu
    [Then(@"^chỉ tiêu và thực tế có tuần (\d+(?:, \d+)*)$")]
    public void HasWeeks(string list)
    {
        foreach (var number in list.Split(", ").Select(int.Parse))
            Assert.Contains(number, progress.Last!.Weeks.Select(w => w.Number));
    }

    // @BR-f08-dashboard-tien-do-025
    [Then("^chỉ tiêu và thực tế có cân nặng, bước, ngủ, tuân thủ$")]
    public void HasDefaultMetrics() =>
        Assert.Equal(new[] { "weight", "steps", "sleep", "trainingAdherence", "dietAdherence" }, progress.Week(1).Metrics.Select(m => m.Code));

    // @BR-f08-dashboard-tien-do-025
    [Then("^chỉ tiêu và thực tế không có vòng eo$")]
    public void NoWaist() => Assert.All(progress.Last!.Weeks, w => Assert.DoesNotContain(w.Metrics, m => m.Code == "waist"));

    // @BR-f08-dashboard-tien-do-029
    [Then(@"^chỉ tiêu và thực tế không có tuần (\d+)$")]
    public void NoWeek(int week) => Assert.DoesNotContain(week, progress.Last!.Weeks.Select(w => w.Number));

    // @BR-f08-dashboard-tien-do-023
    [Then(@"^chỉ tiêu bước tuần (\d+) là " + Q + @" và tuần (\d+) là " + Q + "$")]
    public void StepsTargets(int first, string firstTarget, int second, string secondTarget)
    {
        Assert.Equal(firstTarget, ProgressText.Target(MetricOf(first, "bước")));
        Assert.Equal(secondTarget, ProgressText.Target(MetricOf(second, "bước")));
    }

    // @BR-f08-dashboard-tien-do-024
    [Then(@"^chỉ tiêu và thực tế tuần (\d+) là:$")]
    public void WeekTable(int week, DataTable table)
    {
        foreach (var row in table.Rows)
        {
            var metric = MetricOf(week, row["chi_so"]);
            Assert.Equal(row["chi_tieu"], ProgressText.Target(metric));
            Assert.Equal(row["thuc_te"], ProgressText.Value(metric.Code, metric.Average));
        }
    }

    // @BR-f08-dashboard-tien-do-024: JSON chỉ số không có trường đánh giá nào (chỉ code, target, targetText, average, days)
    [Then("^cân nặng và tuân thủ ăn không có đánh giá đạt hay không đạt$")]
    public void NoEvaluation()
    {
        string[] allowed = ["code", "target", "targetText", "average", "days"];
        using var json = JsonDocument.Parse(progress.LastJson!);
        foreach (var week in json.RootElement.GetProperty("weeks").EnumerateArray())
        foreach (var metric in week.GetProperty("metrics").EnumerateArray())
        {
            if (metric.GetProperty("code").GetString() is "weight" or "dietAdherence")
                Assert.All(metric.EnumerateObject(), p => Assert.Contains(p.Name, allowed));
        }
    }

    // @BR-f08-dashboard-tien-do-029
    [Then(@"^cân nặng tuần (\d+) có " + Q + "$")]
    public void WeightValue(int week, string value) => WeekAverage("cân nặng", week, value);

    // @BR-f08-dashboard-tien-do-029: trung bình phase gồm ngày đã nêu — đếm lại từ DB các ngày có cân nặng trong khoảng của phase
    [Then("^cân nặng trung bình của phase " + Q + " có tính ngày " + Q + "$")]
    public async Task PhaseAverageIncludes(string phase, string day)
    {
        Assert.Equal(phase, progress.Last!.Phase.Name);
        var last = progress.Last.Weeks[^1];
        var lastCounted = last.From.AddDays(last.DaysPassed - 1);
        var counted = (await tracking.WeightsAsync(StudentId(dashboard.ThatStudent)))
            .Where(w => w.WeightKg is not null && w.Date >= progress.Last.Phase.StartDate && w.Date <= lastCounted)
            .Select(w => w.Date)
            .ToList();
        Assert.Contains(Date(day), counted);
        Assert.Equal(counted.Count, progress.Last.Summary.Averages.Single(m => m.Code == "weight").Days);
    }
}
