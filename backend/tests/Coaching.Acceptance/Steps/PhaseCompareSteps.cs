using System.Globalization;
using System.Text.Json;
using Coaching.Acceptance.Support;
using Coaching.Application.Plans;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Tracking;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using Reqnroll;

namespace Coaching.Acceptance.Steps;

/// <summary>F08 Task 6 — so sánh với phase liền trước (trung bình phase, chênh lệch, % volume, hai tỉ lệ buổi) và hoạt động gần đây.</summary>
[Binding]
public sealed class PhaseCompareSteps(ProgressApi progress, DashboardApi dashboard, StudentApi students, PlanExerciseApi planExercises,
    TrackingSeeder tracking, MyPlanApi myPlan, PhaseStateSeeder seeder)
{
    private const string Q = @"""([^""]*)""";
    private const int Reps = 10;

    private static DateTimeOffset At(string text)
    {
        var parts = text.Split(' ');
        var time = TimeOnly.ParseExact(parts[1], "HH:mm", CultureInfo.InvariantCulture);
        return StepText.VietnamTime(parts[0], time.Hour, time.Minute);
    }

    private Guid StudentId(string name) => students.Ids[name];

    /// <summary>Một nhật ký Hoàn thành với một set kg × 10 reps sao cho volume mỗi tuần (tổng / số tuần đã bắt đầu) = <paramref name="perWeek"/>.</summary>
    private async Task VolumeAsync(string student, Guid phaseId, DateOnly day, string exercise, decimal perWeek, int startedWeeks)
    {
        var id = await planExercises.EnsureExerciseAsync(exercise);
        await tracking.LogAsync(StudentId(student), phaseId, day, exercise, SessionLogStatus.Completed,
            [new SetEntry(id, exercise, perWeek * startedWeeks / Reps, Reps)]);
    }

    // ---------- Given: volume ----------

    // @BR-f08-dashboard-tien-do-022: học viên mặc định (bước When nêu tên); phase 1 đủ 4 tuần, phase 2 đã bắt đầu 3 tuần
    [Given("^bài " + Q + @" có volume mỗi tuần (\d+) kg ở phase " + Q + @" và (\d+) kg ở phase " + Q + "$")]
    public async Task VolumePerWeek(string exercise, int first, string firstPhase, int second, string secondPhase)
    {
        Assert.Equal(("Phase 1", "Phase 2"), (firstPhase, secondPhase));
        var student = DashboardApi.DefaultStudent;
        var (firstId, secondId) = await progress.TwoPhasesAsync(student);
        await VolumeAsync(student, firstId, ProgressApi.FirstStart, exercise, first, 4);
        await VolumeAsync(student, secondId, ProgressApi.SecondStart, exercise, second, 3);
    }

    // @BR-f08-dashboard-tien-do-022: hai bài khác nhau trong thư viện
    [Given("^phase 1 tập " + Q + ", phase 2 tập " + Q + @" \(bài khác\)$")]
    public async Task DifferentExercises(string first, string second)
    {
        var (firstId, secondId) = await progress.TwoPhasesAsync(DashboardApi.DefaultStudent);
        await VolumeAsync(DashboardApi.DefaultStudent, firstId, ProgressApi.FirstStart, first, 1000m, 4);
        await VolumeAsync(DashboardApi.DefaultStudent, secondId, ProgressApi.SecondStart, second, 1000m, 3);
    }

    // @BR-f08-dashboard-tien-do-022
    [Given("^bài " + Q + " chỉ có ở phase 2$")]
    public async Task OnlyInSecond(string exercise)
    {
        var (_, secondId) = await progress.TwoPhasesAsync(DashboardApi.DefaultStudent);
        await VolumeAsync(DashboardApi.DefaultStudent, secondId, ProgressApi.SecondStart, exercise, 500m, 3);
    }

    // @BR-f08-dashboard-tien-do-022: phase 1 chỉ có set 0 kg (volume 0), phase 2 có volume
    [Given("^bài " + Q + " ở phase 1 chỉ có set 0 kg$")]
    public async Task ZeroKgInFirst(string exercise)
    {
        var (firstId, secondId) = await progress.TwoPhasesAsync(DashboardApi.DefaultStudent);
        var id = await planExercises.EnsureExerciseAsync(exercise);
        await tracking.LogAsync(StudentId(DashboardApi.DefaultStudent), firstId, ProgressApi.FirstStart, exercise, SessionLogStatus.Completed,
            [new SetEntry(id, exercise, 0m, 12)]);
        await VolumeAsync(DashboardApi.DefaultStudent, secondId, ProgressApi.SecondStart, exercise, 300m, 3);
    }

    // ---------- Given: phase liền trước, trung bình phase ----------

    // @BR-f08-dashboard-tien-do-026: Phase 1 05/10–01/11, Phase 2 02/11–29/11 (đã kết thúc), Phase 3 đang chạy từ 30/11
    [Given("^học viên " + Q + " có " + Q + " và " + Q + " đã kết thúc, " + Q + " đang chạy$")]
    public async Task TwoEndedOneRunning(string student, string first, string second, string third)
    {
        await dashboard.StudentAsync(student);
        await dashboard.EndedAsync(student, first, ProgressApi.FirstStart, 4, ProgressApi.FirstStart.AddDays(27), ProgressApi.MonWedToSat,
            CheckInMetrics.Default);
        await dashboard.EndedAsync(student, second, ProgressApi.SecondStart, 4, ProgressApi.SecondStart.AddDays(27), ProgressApi.MonWedToSat,
            CheckInMetrics.Default);
        var thirdStart = ProgressApi.SecondStart.AddDays(28);
        await dashboard.RunningAsync(student, third, thirdStart, 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        await progress.EnsureTodayAsync(thirdStart.AddDays(1));
    }

    // @BR-f08-dashboard-tien-do-026
    [Given("^phase " + Q + " của học viên " + Q + @" có tuần 1 nhập cân 7 ngày đều (\d+) kg và tuần 2 nhập 1 ngày (\d+) kg$")]
    public async Task FirstPhaseWeights(string phase, string student, int week1, int week2)
    {
        Assert.Equal("Phase 1", phase);
        await progress.TwoPhasesAsync(student);
        for (var i = 0; i < 7; i++)
            await tracking.CheckInAsync(StudentId(student), ProgressApi.FirstStart.AddDays(i), new CheckInValues(week1, null, null, null, null, null));
        await tracking.CheckInAsync(StudentId(student), ProgressApi.FirstStart.AddDays(7), new CheckInValues(week2, null, null, null, null, null));
    }

    // @BR-f08-dashboard-tien-do-026: phase đầu tiên
    [Given("^học viên " + Q + " chỉ có phase " + Q + " đang chạy$")]
    public async Task OnlyRunning(string student, string phase)
    {
        await dashboard.StudentAsync(student);
        await dashboard.RunningAsync(student, phase, dashboard.Today.AddDays(-7), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
    }

    // @BR-f08-dashboard-tien-do-027: dựng đúng số liệu của bảng — một check-in mỗi phase (cân nặng + bước), volume Lat pulldown mỗi tuần, buổi hoàn thành
    [Given("^phase " + Q + " và " + Q + " của học viên " + Q + " có số liệu:$")]
    public async Task TwoPhaseFigures(string first, string second, string student, DataTable table)
    {
        Assert.Equal(("Phase 1", "Phase 2"), (first, second));
        var (firstId, secondId) = await progress.TwoPhasesAsync(student);
        var rows = table.Rows.ToDictionary(r => r["chi_so"]);
        decimal Kg(string text) => ProgressApi.Number(text.Replace(" kg", "", StringComparison.Ordinal));

        foreach (var (phaseId, column, start, startedWeeks, plannedTo) in new[]
                 {
                     (firstId, "phase_1", ProgressApi.FirstStart, 4, ProgressApi.FirstStart.AddDays(27)),
                     (secondId, "phase_2", ProgressApi.SecondStart, 3, ProgressApi.SecondStart.AddDays(13)),
                 })
        {
            await tracking.CheckInAsync(StudentId(student), start.AddDays(1),
                new CheckInValues(Kg(rows["Cân nặng TB"][column]), (int)ProgressApi.Number(rows["Bước TB"][column]), null, null, null, null));
            var ratio = rows["Buổi hoàn thành"][column].Split('/');
            var planned = ProgressApi.PlannedDays(ProgressApi.MonWedToSat, start, plannedTo);
            Assert.Equal(int.Parse(ratio[1], CultureInfo.InvariantCulture), planned.Count);
            var exercise = await planExercises.EnsureExerciseAsync("Lat pulldown");
            var total = Kg(rows["Volume Lat pulldown / tuần"][column]) * startedWeeks;
            for (var i = 0; i < int.Parse(ratio[0], CultureInfo.InvariantCulture); i++)
            {
                await tracking.LogAsync(StudentId(student), phaseId, planned[i], "Buổi tập", SessionLogStatus.Completed,
                    i == 0 ? [new SetEntry(exercise, "Lat pulldown", total / Reps, Reps)] : null);
            }
        }
    }

    // @BR-f08-dashboard-tien-do-027
    [Given("^phase " + Q + " của học viên " + Q + " không có ngày nào nhập ngủ, phase " + Q + @" có ngủ trung bình ([\d,]+) giờ$")]
    public async Task SleepOnlyInSecond(string first, string student, string second, string hours)
    {
        Assert.Equal(("Phase 1", "Phase 2"), (first, second));
        await progress.TwoPhasesAsync(student);
        await tracking.CheckInAsync(StudentId(student), ProgressApi.SecondStart.AddDays(1),
            new CheckInValues(null, null, ProgressApi.Number(hours), null, null, null));
    }

    // ---------- Given: chỉ số bị bỏ giữa phase (F14) ----------

    /// <summary>
    /// Phase 1 (05/10–01/11, theo dõi mọi chỉ số, chỉ tiêu ngủ nếu có) Đang chạy → phiên bản <paramref name="change"/> hiệu lực
    /// <paramref name="effective"/> → Đã kết thúc 01/11; Phase 2 Đang chạy từ 02/11, hôm nay ≥ 16/11.
    /// </summary>
    private async Task SeedFirstPhaseWithVersionAsync(string student, DateOnly effective, Func<PhaseContent, PhaseContent> change,
        string? sleepTarget = null)
    {
        await dashboard.StudentAsync(student);
        var targets = sleepTarget is null ? null : new TargetsCommand(null, TargetText.Parse("ngủ", sleepTarget), null, null, null);
        var first = await dashboard.RunningAsync(student, "Phase 1", ProgressApi.FirstStart, 4, ProgressApi.MonWedToSat, CheckInMetrics.All, targets);
        // Tạo đúng ngày hiệu lực → áp dụng ngay: phase Đã kết thúc bỏ qua bản còn chờ (Phase.VersionOn), mà seeder kết thúc phase không đi qua bước áp dụng bản tới hạn
        await myPlan.CreateVersionAsync(first, effective, change, createdOn: effective);
        await seeder.EndedAsync(first, ProgressApi.FirstStart, ProgressApi.FirstStart.AddDays(27));
        await dashboard.RunningAsync(student, "Phase 2", ProgressApi.SecondStart, 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        await progress.EnsureTodayAsync(ProgressApi.SecondStart.AddDays(14));
    }

    /// <summary>Check-in vòng eo <paramref name="cm"/> cho <paramref name="days"/> ngày liên tiếp từ <paramref name="from"/> (học viên đó).</summary>
    private async Task WaistDaysAsync(DateOnly from, int days, int cm)
    {
        for (var i = 0; i < days; i++)
            await tracking.CheckInAsync(StudentId(dashboard.ThatStudent), from.AddDays(i), new CheckInValues(null, null, null, null, null, cm));
    }

    // @BR-f14-chinh-hanh-vi-nho-019
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi vòng eo ở tuần 1 và 2, phiên bản từ tuần 3 không theo dõi vòng eo$")]
    public Task WaistWeeks1And2(string phase, string student)
    {
        Assert.Equal("Phase 1", phase);
        return SeedFirstPhaseWithVersionAsync(student, ProgressApi.FirstStart.AddDays(14), c => c with { CheckInMetrics = CheckInMetrics.Default });
    }

    // @BR-f14-chinh-hanh-vi-nho-020: FirstStart là thứ Hai → thứ Tư tuần 2 = +9
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi vòng eo, phiên bản bỏ vòng eo có hiệu lực thứ Tư của tuần 2$")]
    public Task WaistDroppedMidWeek2(string phase, string student)
    {
        Assert.Equal("Phase 1", phase);
        return SeedFirstPhaseWithVersionAsync(student, ProgressApi.FirstStart.AddDays(9), c => c with { CheckInMetrics = CheckInMetrics.Default });
    }

    // @BR-f14-chinh-hanh-vi-nho-019
    [Given("^phase " + Q + " của học viên " + Q + " không tuần nào theo dõi vòng eo$")]
    public Task NeverWaist(string phase, string student)
    {
        Assert.Equal("Phase 1", phase);
        return progress.TwoPhasesAsync(student);
    }

    // @BR-f14-chinh-hanh-vi-nho-021
    [Given("^phase " + Q + " của học viên " + Q + " theo dõi ngủ với chỉ tiêu " + Q + " ở tuần 1 đến 3, phiên bản từ tuần 4 không theo dõi ngủ$")]
    public Task SleepDroppedWeek4(string phase, string student, string target)
    {
        Assert.Equal("Phase 1", phase);
        return SeedFirstPhaseWithVersionAsync(student, ProgressApi.FirstStart.AddDays(21),
            // Targets.Sleep = null: phiên bản từ tuần 4 không còn chỉ tiêu ngủ → "tuần cuối có theo dõi ngủ" (tuần 3) khác "tuần cuối" (tuần 4)
            c => c with
            {
                CheckInMetrics = CheckInMetric.Weight | CheckInMetric.Steps | CheckInMetric.Adherence | CheckInMetric.Waist,
                Targets = c.Targets with { Sleep = null },
            },
            sleepTarget: target);
    }

    // @BR-f14-chinh-hanh-vi-nho-020
    [Given(@"^học viên đó check-in vòng eo đều (\d+) cm ở tuần 1, đều (\d+) cm ở tuần 2 và đều (\d+) cm ở tuần 3$")]
    public async Task WaistThreeWeeks(int w1, int w2, int w3)
    {
        await WaistDaysAsync(ProgressApi.FirstStart, 7, w1);
        await WaistDaysAsync(ProgressApi.FirstStart.AddDays(7), 7, w2);
        await WaistDaysAsync(ProgressApi.FirstStart.AddDays(14), 7, w3);
    }

    // @BR-f14-chinh-hanh-vi-nho-020
    [Given(@"^học viên đó check-in vòng eo đều (\d+) cm ở tuần 1 và (\d+) cm ở thứ Hai, thứ Ba tuần 2$")]
    public async Task WaistWeek1AndStartOfWeek2(int w1, int w2)
    {
        await WaistDaysAsync(ProgressApi.FirstStart, 7, w1);
        await WaistDaysAsync(ProgressApi.FirstStart.AddDays(7), 2, w2);
    }

    // ---------- Given: hoạt động gần đây ----------

    // @BR-f08-dashboard-tien-do-028: phase đang chạy từ ngày đó + dòng lịch sử "bắt đầu chạy" của Hệ thống
    [Given("^phase " + Q + " của học viên " + Q + " bắt đầu chạy lúc " + Q + "$")]
    public async Task PhaseStartedAt(string phase, string student, string at)
    {
        var start = At(at);
        await dashboard.StudentAsync(student);
        var phaseId = await dashboard.RunningAsync(student, phase, StepText.VietnamDate(start), 4, ProgressApi.MonWedToSat, CheckInMetrics.Default);
        await tracking.PhaseAuditAsync(phaseId, PhaseAudit.Activated,
            new PhaseTransition(PhaseStatus.Scheduled, PhaseStatus.Running, StepText.VietnamDate(start), null), start, null);
    }

    // @BR-f08-dashboard-tien-do-028: review tuần N nộp trước đó, coach phản hồi lúc đã nêu
    [Given(@"^coach phản hồi review tuần (\d+) lúc " + Q + "$")]
    public async Task CoachResponded(int week, string at)
    {
        var student = dashboard.ThatStudent;
        var id = await tracking.ReviewAsync(StudentId(student), dashboard.RunningPhases[student], week, At(at).AddHours(-20));
        await tracking.ChangeReviewAsync(id, r => r.LegacyTransition(WeeklyReviewStatus.Responded, At(at)));
    }

    // @BR-f08-dashboard-tien-do-028
    [Given(@"^học viên đó nộp review tuần (\d+) lúc " + Q + "$")]
    public async Task ThatSubmits(int week, string at)
    {
        var student = dashboard.ThatStudent;
        await tracking.ReviewAsync(StudentId(student), dashboard.RunningPhases[student], week, At(at));
    }

    // ---------- When ----------

    [When("^coach xem hoạt động gần đây của học viên " + Q + "$")]
    public Task ViewActivities(string student) => progress.ActivitiesAsync(student);

    // ---------- Then ----------

    // @BR-f08-dashboard-tien-do-022 @BR-f08-dashboard-tien-do-027
    [Then("^thay đổi volume bài " + Q + " là " + Q + "$")]
    public void VolumeChange(string exercise, string change)
    {
        var row = progress.Last!.Comparison.Single(c => c.Code == "volume" && c.Name == exercise);
        Assert.Equal(change, ProgressText.Change(row.Change, row.Unit));
    }

    // @BR-f08-dashboard-tien-do-022
    [Then("^bài " + Q + " không có thay đổi volume$")]
    public void NoVolumeChange(string exercise) =>
        Assert.All(progress.Last!.Comparison.Where(c => c.Code == "volume" && c.Name == exercise), c => Assert.Null(c.Change));

    // @BR-f08-dashboard-tien-do-026
    [Then("^phase " + Q + " được so sánh với phase " + Q + "$")]
    public void ComparedWith(string current, string previous)
    {
        Assert.Equal(current, progress.Last!.Phase.Name);
        Assert.Equal(previous, progress.Last.Previous?.Name);
    }

    // @BR-f08-dashboard-tien-do-026: phase đang xem → Summary; phase liền trước → Previous
    [Then("^cân nặng trung bình của phase " + Q + " là " + Q + "$")]
    public void PhaseWeightAverage(string phase, string value)
    {
        var summary = progress.Last!.Summary.Name == phase ? progress.Last.Summary : progress.Last.Previous!;
        Assert.Equal(phase, summary.Name);
        Assert.Equal(value, ProgressText.Value("weight", summary.Averages.Single(m => m.Code == "weight").Average));
    }

    // @BR-f14-chinh-hanh-vi-nho-019
    [Then("^trung bình của phase " + Q + " (có|không có) vòng eo$")]
    public void SummaryHasWaist(string phase, string has) =>
        Assert.Equal(has == "có", SummaryOf(phase).Averages.Any(m => m.Code == "waist"));

    // @BR-f14-chinh-hanh-vi-nho-020
    [Then("^vòng eo trung bình của phase " + Q + " là " + Q + "$")]
    public void WaistAverage(string phase, string text) =>
        Assert.Equal(text, ProgressText.OneDecimal("waist", SummaryOf(phase).Averages.Single(m => m.Code == "waist").Average));

    // @BR-f14-chinh-hanh-vi-nho-021
    [Then("^ngủ trung bình của phase " + Q + " đi kèm chỉ tiêu " + Q + "$")]
    public void SleepTarget(string phase, string text) =>
        Assert.Equal(text, ProgressText.SleepTarget(SummaryOf(phase).Averages.Single(m => m.Code == "sleep")));

    /// <summary>Phase đang xem → Summary; phase liền trước → Previous.</summary>
    private Coaching.Application.Tracking.PhaseSummaryDto SummaryOf(string phase)
    {
        var last = progress.Last ?? throw new InvalidOperationException("Chưa xem tiến độ phase.");
        var summary = last.Summary.Name == phase ? last.Summary : last.Previous!;
        Assert.Equal(phase, summary.Name);
        return summary;
    }

    // @BR-f08-dashboard-tien-do-026
    [Then("^phase " + Q + " không có phase để so sánh$")]
    public void NothingToCompare(string phase)
    {
        Assert.Equal(phase, progress.Last!.Phase.Name);
        Assert.Null(progress.Last.Previous);
        Assert.Empty(progress.Last.Comparison);
    }

    // @BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối kèm đơn vị, % volume, hai tỉ lệ buổi hoàn thành
    [Then("^thay đổi giữa hai phase là:$")]
    public void ChangesTable(DataTable table)
    {
        var last = progress.Last!;
        foreach (var row in table.Rows)
        {
            var label = row["chi_so"];
            string actual;
            if (label == "Buổi hoàn thành")
            {
                actual = $"{ProgressText.Ratio(last.Previous!.Sessions)} → {ProgressText.Ratio(last.Summary.Sessions)}";
            }
            else if (label.StartsWith("Volume ", StringComparison.Ordinal))
            {
                var exercise = label["Volume ".Length..label.IndexOf(" / tuần", StringComparison.Ordinal)];
                var volume = last.Comparison.Single(c => c.Code == "volume" && c.Name == exercise);
                actual = ProgressText.Change(volume.Change, volume.Unit);
            }
            else
            {
                var metric = last.Comparison.Single(c => c.Code == ProgressText.Codes[label]);
                actual = ProgressText.Change(metric.Change, metric.Unit);
            }
            Assert.Equal(row["thay_doi"], actual);
        }
    }

    // @BR-f08-dashboard-tien-do-027: mỗi dòng so sánh chỉ có số liệu — không trường nhãn / đánh giá nào
    [Then("^các thay đổi không kèm nhãn đánh giá$")]
    public void NoLabels()
    {
        string[] allowed = ["code", "exerciseId", "name", "previous", "current", "change", "unit"];
        using var json = JsonDocument.Parse(progress.LastJson!);
        foreach (var row in json.RootElement.GetProperty("comparison").EnumerateArray())
            Assert.All(row.EnumerateObject(), p => Assert.Contains(p.Name, allowed));
    }

    // @BR-f08-dashboard-tien-do-027
    [Then("^ngủ trung bình không có thay đổi giữa hai phase$")]
    public void NoSleepChange() => Assert.Null(progress.Last!.Comparison.Single(c => c.Code == "sleep").Change);

    // @BR-f08-dashboard-tien-do-028: các hoạt động đã nêu xuất hiện đúng thứ tự (mới nhất trước) trong danh sách — tìm lần lượt sau hoạt động trước
    // (@BR-f09-review-tuan-059: cùng một câu có thể lặp, vd. hai lần "Nộp review tuần 2")
    [Then("^hoạt động gần đây lần lượt là (.+)$")]
    public void ActivitiesInOrder(string list)
    {
        var texts = progress.LastActivities!.Select(ProgressText.Activity).ToList();
        var from = 0;
        foreach (var expected in StepText.Quoted(list))
        {
            var at = texts.IndexOf(expected, from);
            Assert.True(at >= 0, $"Không thấy \"{expected}\" từ vị trí {from}: {string.Join(" | ", texts)}");
            from = at + 1;
        }
    }
}
