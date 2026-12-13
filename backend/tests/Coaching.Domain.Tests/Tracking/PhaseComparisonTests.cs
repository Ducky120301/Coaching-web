using Coaching.Domain.Plans;
using Coaching.Domain.Tests.Plans;
using Coaching.Domain.Tracking;
using static Coaching.Domain.Tests.Tracking.TrackingFixtures;

namespace Coaching.Domain.Tests.Tracking;

public sealed class PhaseComparisonTests
{
    private static readonly Guid Lat = Guid.NewGuid();

    private static PhaseSummary Summary(SessionCount sessions, IReadOnlyList<MetricProgress> averages, IReadOnlyList<ExerciseVolume> volume) =>
        new(4, 28, sessions, averages, volume);

    private static MetricProgress Avg(TrackedMetric metric, decimal? value) => new(metric, MetricTarget.None, value, value is null ? 0 : 5);

    // @BR-f08-dashboard-tien-do-026: trung bình phase trên mọi ngày có giá trị — 7 ngày 74 kg + 1 ngày 70 kg → 73,5 (không phải (74 + 70) / 2)
    [Fact]
    public void BR026_Phase_average_uses_every_day_with_a_value()
    {
        var phase = PhaseFixtures.Publishable(D(10, 5), name: "Phase 1");
        phase.Publish(D(10, 5), programHasRunning: false, startToday: false);
        phase.End(D(11, 1), "Hoàn thành phase");
        var checkIns = Enumerable.Range(0, 7)
            .Select(i => CheckIn.Record(phase.StudentId, D(10, 5).AddDays(i), new CheckInValues(74m, null, null, null, null, null), DateTimeOffset.UnixEpoch))
            .Append(CheckIn.Record(phase.StudentId, D(10, 12), new CheckInValues(70m, null, null, null, null, null), DateTimeOffset.UnixEpoch))
            .ToList();

        var weight = PhaseProgressCalculator.Calculate(phase, [], [], checkIns, D(12, 1)).Summary.Averages.Single(m => m.Metric == TrackedMetric.Weight);

        Assert.Equal((73.5m, 8), (weight.Average!.Value, weight.Days));
    }

    // @BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối cho chỉ số check-in, % cho volume theo bài
    [Fact]
    public void BR027_Change_is_absolute_for_metrics_and_a_percent_for_volume()
    {
        var previous = Summary(new SessionCount(20, 19), [Avg(TrackedMetric.Weight, 73.4m), Avg(TrackedMetric.Steps, 9400m)],
            [new ExerciseVolume(Lat, "Lat pulldown", 1480m)]);
        var current = Summary(new SessionCount(10, 9), [Avg(TrackedMetric.Weight, 72.6m), Avg(TrackedMetric.Steps, 10230m)],
            [new ExerciseVolume(Lat, "Lat pulldown", 1638m)]);

        var comparison = PhaseProgressCalculator.Compare(previous, current);

        Assert.Equal(new MetricChange(TrackedMetric.Weight, 73.4m, 72.6m, -0.8m), comparison.Metrics[0]);
        Assert.Equal(new MetricChange(TrackedMetric.Steps, 9400m, 10230m, 830m), comparison.Metrics[1]);
        Assert.Equal(new VolumeChange(Lat, "Lat pulldown", 1480m, 1638m, 10.7m), Assert.Single(comparison.Volume));
    }

    // @BR-f08-dashboard-tien-do-027: một bên không có trung bình → không có thay đổi
    [Fact]
    public void BR027_No_change_when_one_side_has_no_average()
    {
        var comparison = PhaseProgressCalculator.Compare(
            Summary(new SessionCount(20, 19), [Avg(TrackedMetric.Sleep, null)], []),
            Summary(new SessionCount(10, 9), [Avg(TrackedMetric.Sleep, 7m)], []));

        Assert.Null(Assert.Single(comparison.Metrics).Change);
    }

    // @BR-f08-dashboard-tien-do-022: chỉ cùng bài thư viện, cả hai bên volume > 0
    [Fact]
    public void BR022_Volume_change_needs_the_same_exercise_with_volume_on_both_sides()
    {
        Guid incline = Guid.NewGuid(), smith = Guid.NewGuid(), cable = Guid.NewGuid(), pushUp = Guid.NewGuid();
        var comparison = PhaseProgressCalculator.Compare(
            Summary(new SessionCount(0, 0), [], [new(incline, "Incline DB press", 620m), new(pushUp, "Push up", 0m)]),
            Summary(new SessionCount(0, 0), [],
                [new(incline, "Incline DB press", 649m), new(smith, "Smith incline", 600m), new(cable, "Cable fly", 50m), new(pushUp, "Push up", 100m)]));

        var change = comparison.Volume.ToDictionary(v => v.Name, v => v.ChangePercent);
        Assert.Equal(4.7m, change["Incline DB press"]);
        Assert.Null(change["Smith incline"]);
        Assert.Null(change["Cable fly"]);
        Assert.Null(change["Push up"]);
    }
}
