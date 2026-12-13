using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhaseResultEvaluatorTests
{
    private static readonly MetricTarget SleepFrom7 = new(new ActivityTarget(TargetKind.AtLeast, 7, null), null);

    private static WeekProgress Week(int number, SessionCount sessions, params MetricProgress[] metrics)
    {
        var from = new DateOnly(2026, 11, 10).AddDays(7 * (number - 1));
        return new WeekProgress(number, from, from.AddDays(6), false, 7, sessions, metrics, []);
    }

    private static PhaseProgress Progress(SessionCount sessions, MetricProgress[] averages, params WeekProgress[] weeks) =>
        new(weeks, new PhaseSummary(weeks.Length, 7 * weeks.Length, sessions, averages, []));

    // @BR-f10-chuyen-phase-027 @ADR-f10-chuyen-phase-006: ngủ chỉ tiêu từ 7 giờ — đầu phase = TB tuần 1 (6,5), cuối phase = TB tuần cuối có số liệu (6,7),
    // TB cả phase 6,56 không đạt → Chưa đạt
    [Fact]
    public void BR027_Sleep_below_target_is_not_met()
    {
        var progress = Progress(new SessionCount(15, 15),
            [new MetricProgress(TrackedMetric.Sleep, SleepFrom7, 6.56m, 10)],
            Week(1, new SessionCount(5, 5), new MetricProgress(TrackedMetric.Sleep, SleepFrom7, 6.5m, 7)),
            Week(2, new SessionCount(5, 5), new MetricProgress(TrackedMetric.Sleep, SleepFrom7, null, 0)),
            Week(3, new SessionCount(5, 5), new MetricProgress(TrackedMetric.Sleep, SleepFrom7, 6.7m, 3)));

        var sleep = Assert.Single(PhaseResultEvaluator.Evaluate(progress), r => r.Metric == TrackedMetric.Sleep);

        Assert.Equal((6.5m, 6.7m, PhaseVerdict.NotMet), (sleep.Start, sleep.End, sleep.Verdict));
    }

    // @BR-f10-chuyen-phase-027: buổi hoàn thành theo cùng số liệu tiến độ — hoàn thành ≥ dự kiến → Đạt; 19/20 → Chưa đạt
    [Theory]
    [InlineData(20, 20, PhaseVerdict.Met)]
    [InlineData(20, 21, PhaseVerdict.Met)]
    [InlineData(20, 19, PhaseVerdict.NotMet)]
    public void BR027_Completed_sessions_follow_the_progress_counts(int planned, int completed, PhaseVerdict verdict)
    {
        var row = Assert.Single(PhaseResultEvaluator.Evaluate(Progress(new SessionCount(planned, completed), [])), r => r.Metric is null);

        Assert.Equal((new SessionCount(planned, completed), verdict), (row.Sessions, row.Verdict));
    }

    // @BR-f10-chuyen-phase-028 @ADR-f10-chuyen-phase-006: chưa có số liệu → Chưa có số liệu; cân nặng / vòng eo / tuân thủ có số liệu → không tự chấm
    [Fact]
    public void BR028_Metrics_without_data_and_coach_judged_metrics()
    {
        var weight = new MetricTarget(null, "Giảm 0,5–1 kg");
        var progress = Progress(new SessionCount(0, 0),
            [
                new MetricProgress(TrackedMetric.Weight, weight, null, 0),
                new MetricProgress(TrackedMetric.Waist, MetricTarget.None, 70m, 2),
                new MetricProgress(TrackedMetric.Steps, new MetricTarget(new ActivityTarget(TargetKind.Range, 8000, 10000), null), 9200m, 10),
            ],
            Week(1, new SessionCount(0, 0)));

        var results = PhaseResultEvaluator.Evaluate(progress);

        Assert.Equal(new[] { TrackedMetric.Weight, TrackedMetric.Waist, TrackedMetric.Steps, (TrackedMetric?)null },
            results.Select(r => r.Metric)); // thứ tự prototype: Cân nặng, Vòng eo, Bước, Buổi hoàn thành, Ngủ
        Assert.Equal(new[] { PhaseVerdict.NoData, PhaseVerdict.NotEvaluated, PhaseVerdict.Met, PhaseVerdict.NoData },
            results.Select(r => r.Verdict));
    }

    // @ADR-f10-chuyen-phase-006: trung bình thoả chỉ tiêu — một số / "từ": từ giá trị đó trở lên; khoảng: trong khoảng
    [Theory]
    [InlineData(TargetKind.Exact, 10000, null, 10400, true)]
    [InlineData(TargetKind.Exact, 10000, null, 9999, false)]
    [InlineData(TargetKind.AtLeast, 7, null, 7, true)]
    [InlineData(TargetKind.AtLeast, 7, null, 6.9, false)]
    [InlineData(TargetKind.Range, 7, 9.0, 8, true)]
    [InlineData(TargetKind.Range, 7, 9.0, 9.1, false)]
    [InlineData(TargetKind.Range, 7, 9.0, 6.9, false)]
    public void ADR006_Activity_target_is_met_by_an_average(TargetKind kind, double from, double? to, double value, bool met) =>
        Assert.Equal(met, new ActivityTarget(kind, (decimal)from, (decimal?)to).IsMetBy((decimal)value));
}
