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

    // @BR-f09-review-tuan-031: chỉ tiêu theo phiên bản hiệu lực ngày cuối tuần (Bản 1 phát hành 10/11)
    [Fact]
    public void BR031_Targets_from_version_on_last_day()
    {
        var steps = Report([], []).Metrics.Single(m => m.Metric == TrackedMetric.Steps);
        var expected = Phase.ContentOn(D(11, 23)).Targets.Steps;
        Assert.Equal((expected?.From, expected?.To), (steps.TargetFrom, steps.TargetTo));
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

    // @BR-f09-review-tuan-030 @BR-f09-review-tuan-033: volume + so với tuần trước
    [Fact]
    public void BR033_Compared_with_previous_week()
    {
        var logs = new[] { Done(D(11, 15), sets: [(24m, 27)]), Done(D(11, 22), sets: [(26m, 25)]) };
        var checkIns = new[] { Weigh(D(11, 12), 72.7m), Weigh(D(11, 20), 72.4m) };

        var report = Report(logs, checkIns);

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
        Assert.Equal((4, 5), (Report([], [], stress: 4, previous: 5).Stress, Report([], [], stress: 4, previous: 5).PreviousStress));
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
