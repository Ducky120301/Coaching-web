using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.ReviewFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class WeekReportCalculatorTests
{
    private static readonly Phase Phase = Phase2();

    private static SessionLog Done(DateOnly day, SessionLogStatus status = SessionLogStatus.Completed, params (decimal Kg, int Reps)[] sets)
    {
        var session = StudentSchedule.Of(Phase, [], day).SessionsOn(day).Single();
        var log = SessionLog.Start(Phase.StudentId, Phase.Id, day, session.Origin, session.Content, Vn(day, 18));
        var slot = 1;
        foreach (var (setNumber, set) in sets.Select((s, i) => (i + 1, s)))
            log.RecordSet(slot, setNumber, set.Kg, set.Reps, Vn(day, 18));
        if (sets.Length == 0)
            log.RecordSet(slot, 1, 10m, 10, Vn(day, 18));
        if (status == SessionLogStatus.Completed) log.Complete(Vn(day, 19));
        if (status == SessionLogStatus.Skipped) log.Skip(Vn(day, 19));
        return log;
    }

    private static CheckIn Weigh(DateOnly day, decimal kg, int? steps = null) =>
        CheckIn.Record(Phase.StudentId, day, new CheckInValues(kg, steps, null, null, null, null), Vn(day, 7));

    private static ReviewWeek Week(int n, DateOnly today) => ReviewWeeks.Find(Phase, n, today)!;

    private static WeekReport Report(IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns, int week = 2, int? stress = 4, int? previous = null) =>
        WeekReportCalculator.Calculate(Phase, [], logs, checkIns, Week(week, D(11, 23)), stress, previous);

    // @BR-f09-review-tuan-028: 4/5 + buổi chưa hoàn thành
    [Fact]
    public void BR028_Completed_over_planned_with_gaps()
    {
        var logs = new[] { Done(D(11, 17)), Done(D(11, 18)), Done(D(11, 19)), Done(D(11, 21)), Done(D(11, 22), SessionLogStatus.Draft) };

        var sessions = Report(logs, []).Sessions;

        Assert.Equal((4, 5), (sessions.Completed, sessions.Planned));
        Assert.Equal(new WeekSessionGap(D(11, 22), "Push 2", "Draft"), Assert.Single(sessions.NotCompleted));
    }

    // @BR-f09-review-tuan-028: buổi bỏ vẫn là buổi dự kiến
    [Fact]
    public void BR028_Skipped_session_still_planned()
    {
        var logs = new[] { Done(D(11, 17)), Done(D(11, 18)), Done(D(11, 19), SessionLogStatus.Skipped), Done(D(11, 21)), Done(D(11, 22)) };

        var sessions = Report(logs, []).Sessions;

        Assert.Equal((4, 5, "Posterior", "Skipped"), (sessions.Completed, sessions.Planned, sessions.NotCompleted[0].Name, sessions.NotCompleted[0].Status));
    }

    // @BR-f09-review-tuan-029: trung bình chỉ tính ngày có giá trị, mẫu = ngày tập của tuần
    [Fact]
    public void BR029_Average_over_days_with_values()
    {
        int[] steps = [11200, 10450, 12100, 9800, 10900, 10590];
        DateOnly[] days = [D(11, 17), D(11, 18), D(11, 19), D(11, 21), D(11, 22), D(11, 23)];
        var checkIns = days.Select((d, i) => Weigh(d, 72.4m, steps[i])).ToList();

        var metric = Report([], checkIns).Metrics.Single(m => m.Metric == TrackedMetric.Steps);

        Assert.Equal((10840m, 6, 7), (metric.Average, metric.Days, metric.DayCount));
    }

    // @BR-f09-review-tuan-029: không ngày nào có giá trị → không trung bình
    [Fact]
    public void BR029_No_values_no_average()
    {
        var metric = Report([], [Weigh(D(11, 17), 72.4m)]).Metrics.Single(m => m.Metric == TrackedMetric.Sleep);
        Assert.Equal(((decimal?)null, 0, 7), (metric.Average, metric.Days, metric.DayCount));
    }

    private static Phase PhaseWithTargets()
    {
        var plan = Schedule;
        var draft = PhaseFixtures.WithSessions(PhaseFixtures.Draft(D(11, 10), 4, plan.Length, "Phase 2"),
            plan.Select(s => (s.Name, (int?)s.Weekday, 2)).ToArray());
        draft.SetTargets(new ActivityTargets(new ActivityTarget(TargetKind.Range, 8000, 10000), null, null, null, "Giảm 0,2–0,4 kg/tuần"));
        draft.Publish(D(11, 10), programHasRunning: false, startToday: false, Vn(D(11, 9), 8), Guid.NewGuid());
        return draft;
    }

    // @BR-f09-review-tuan-031: chỉ tiêu theo phiên bản hiệu lực ngày cuối tuần — Bản 2 hiệu lực giữa tuần 2 (20/11) thay Bản 1
    [Fact]
    public void BR031_Targets_from_version_on_last_day()
    {
        var phase = PhaseWithTargets();
        phase.CreateVersion(phase.CaptureContent() with { Targets = phase.Targets with { Steps = new ActivityTarget(TargetKind.Range, 10000, 12000) } },
            D(11, 20), "Tăng bước", D(11, 18), Guid.NewGuid(), Vn(D(11, 18), 9));

        var week2 = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 2, D(11, 23))!, 4, null);
        var week1 = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 1, D(11, 23))!, 4, null);

        var steps = week2.Metrics.Single(m => m.Metric == TrackedMetric.Steps);
        Assert.Equal((10000m, 12000m), (steps.TargetFrom, steps.TargetTo));
        var stepsWeek1 = week1.Metrics.Single(m => m.Metric == TrackedMetric.Steps);
        Assert.Equal((8000m, 10000m), (stepsWeek1.TargetFrom, stepsWeek1.TargetTo));
    }

    // @BR-f09-review-tuan-031: chỉ tiêu cân nặng coach ghi được nêu nguyên văn
    [Fact]
    public void BR031_Weight_target_text_verbatim()
    {
        var report = WeekReportCalculator.Calculate(PhaseWithTargets(), [], [], [], ReviewWeeks.Find(PhaseWithTargets(), 2, D(11, 23))!, 4, null);

        var weight = report.Metrics.Single(m => m.Metric == TrackedMetric.Weight);
        Assert.Equal("Giảm 0,2–0,4 kg/tuần", weight.TargetText);
    }

    // @BR-f09-review-tuan-032: Push 2 dời từ CN 22/11 sang thứ Hai 23/11, chưa tập → vẫn là 1 trong 5 buổi dự kiến, chưa Hoàn thành
    [Fact]
    public void BR032_Moved_session_on_last_day_is_planned_not_logged()
    {
        var moves = new[] { SessionMove.Create(Phase.Id, D(11, 22), D(11, 23)) };
        var logs = new[] { Done(D(11, 17)), Done(D(11, 18)), Done(D(11, 19)), Done(D(11, 21)) };

        var sessions = WeekReportCalculator.Calculate(Phase, moves, logs, [], Week(2, D(11, 23)), 4, null).Sessions;

        Assert.Equal((4, 5), (sessions.Completed, sessions.Planned));
        Assert.Equal(new WeekSessionGap(D(11, 23), "Push 2", "NotLogged"), Assert.Single(sessions.NotCompleted));
    }

    // @BR-f09-review-tuan-032: nộp sáng ngày cuối — buổi ngày cuối vẫn là buổi dự kiến, ngày cuối vẫn trong mẫu
    [Fact]
    public void BR032_Whole_week_counted_even_on_last_day()
    {
        var phase = Phase2(("Pull", 1), ("Push", 2), ("Posterior", 3), ("Pull 2", 5), ("Push 2", 0)); // Push 2 thứ Hai = ngày cuối 23/11
        var report = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 2, D(11, 23))!, 4, null);

        Assert.Equal(5, report.Sessions.Planned);
        Assert.Equal(7, report.Metrics.First().DayCount);
    }

    // @BR-f09-review-tuan-033: so với tuần trước
    [Fact]
    public void BR033_Compared_with_previous_week()
    {
        var checkIns = new[] { Weigh(D(11, 12), 72.7m), Weigh(D(11, 20), 72.4m) };

        var report = Report([], checkIns);

        var weight = report.Metrics.Single(m => m.Metric == TrackedMetric.Weight);
        Assert.Equal((72.4m, 72.7m, -0.3m), (weight.Average, weight.Previous, weight.Change));
        Assert.True(report.HasPrevious);
    }

    // @BR-f09-review-tuan-033: tuần 1 không so sánh
    [Fact]
    public void BR033_Week_one_has_no_comparison()
    {
        var report = WeekReportCalculator.Calculate(Phase, [], [], [Weigh(D(11, 12), 72.7m)], Week(1, D(11, 23)), 4, 5);
        Assert.False(report.HasPrevious);
        Assert.All(report.Metrics, m => Assert.Null(m.Previous));
        Assert.Null(report.PreviousStress);
    }

    // @BR-f09-review-tuan-034
    [Fact]
    public void BR034_Previous_stress_passed_through()
    {
        var report = Report([], [], stress: 4, previous: 5);
        Assert.Equal((4, 5), (report.Stress, report.PreviousStress));
        Assert.Null(Report([], [], previous: null).PreviousStress);
    }

    // @ADR-f09-review-tuan-004: phase kết thúc giữa tuần → mẫu 3 ngày, không ném lỗi kiểm khớp tuần
    [Fact]
    public void ADR004_Ended_mid_week_cuts_week()
    {
        var phase = Phase2();
        phase.End(D(12, 3), "Kết thúc sớm.");
        var report = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 4, D(12, 3))!, 4, null);

        Assert.Equal(3, report.Metrics.First().DayCount);
    }

    // @ADR-f09-review-tuan-004: tuần có tạm dừng → mẫu vẫn 7 ngày tập
    [Fact]
    public void ADR004_Paused_week_still_seven_training_days()
    {
        var phase = Phase2();
        phase.Pause(D(11, 19));
        phase.Resume(D(11, 21));
        var report = WeekReportCalculator.Calculate(phase, [], [], [], ReviewWeeks.Find(phase, 2, D(11, 25))!, 4, null);

        Assert.Equal(7, report.Metrics.First().DayCount);
    }
}
