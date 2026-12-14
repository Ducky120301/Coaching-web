using Coaching.Domain.Tracking;

namespace Coaching.Domain.Tests.Tracking;

/// <summary>F13 Task 2: xu hướng tuần dựng từ PhaseProgress của F08 (tuần đã bắt đầu, trung bình trên ngày có giá trị đã tính sẵn).</summary>
public sealed class WeeklyTrendTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static readonly PhaseSummary NoSummary = new(0, 0, new SessionCount(0, 0), [], []);

    /// <summary>Một tuần: số tuần, ngày đầu, và trung bình các chỉ số phase theo dõi (null = theo dõi nhưng không có ngày nào có giá trị).</summary>
    private static WeekProgress Week(int number, DateOnly from, params (TrackedMetric Metric, decimal? Average)[] metrics) =>
        new(number, from, from.AddDays(6), false, 7, new SessionCount(0, 0),
            metrics.Select(m => new MetricProgress(m.Metric, MetricTarget.None, m.Average, m.Average is null ? 0 : 1)).ToList(), []);

    private static PhaseProgress Phase(params WeekProgress[] weeks) => new(weeks, NoSummary);

    private static (int, PhaseProgress) P(int number, params WeekProgress[] weeks) => (number, Phase(weeks));

    // @BR-f13-tien-do-hoc-vien-010: 6 tuần gần nhất qua hai phase, theo thứ tự thời gian
    [Fact]
    public void BR010_Keeps_the_six_latest_weeks_across_phases()
    {
        var phase1 = P(1, Week(1, D(10, 6)), Week(2, D(10, 13)), Week(3, D(10, 20)), Week(4, D(10, 27)));
        var phase2 = P(2, Week(1, D(11, 10)), Week(2, D(11, 17)), Week(3, D(11, 24)));

        var trend = WeeklyTrend.Of([phase2, phase1]);

        Assert.Equal(["1/2", "1/3", "1/4", "2/1", "2/2", "2/3"], trend.Weeks.Select(w => $"{w.PhaseNumber}/{w.Week}"));
    }

    // @BR-f13-tien-do-hoc-vien-010: ít hơn 6 tuần → không thêm tuần trống; không có tuần → rỗng
    [Fact]
    public void BR010_Fewer_weeks_are_not_padded()
    {
        Assert.Equal(2, WeeklyTrend.Of([P(1, Week(1, D(11, 16)), Week(2, D(11, 23)))]).Weeks.Count);
        Assert.Empty(WeeklyTrend.Of([]).Weeks);
    }

    // @BR-f13-tien-do-hoc-vien-011: giá trị tuần = trung bình tuần của F08 (không tính lại)
    [Fact]
    public void BR011_Week_value_is_the_progress_average()
    {
        var trend = WeeklyTrend.Of([P(1, Week(2, D(11, 17), (TrackedMetric.Weight, 72.4m), (TrackedMetric.Steps, 9300m), (TrackedMetric.Sleep, 6.9m)))]);

        Assert.Equal(((decimal?)72.4m, (decimal?)9300m, (decimal?)6.9m), (trend.Weeks[0].Weight, trend.Weeks[0].Steps, trend.Weeks[0].Sleep));
    }

    // @BR-f13-tien-do-hoc-vien-012: phase không theo dõi chỉ số, hoặc tuần không có giá trị → tuần vẫn có, giá trị null
    [Fact]
    public void BR012_Untracked_or_empty_metric_keeps_the_week_without_value()
    {
        var trend = WeeklyTrend.Of([P(1, Week(1, D(11, 10), (TrackedMetric.Weight, null)))]);

        Assert.Equal(((decimal?)null, (decimal?)null), (trend.Weeks[0].Weight, trend.Weeks[0].Sleep));
    }

    // @BR-f13-tien-do-hoc-vien-013: tuần mang số phase và số tuần (kể cả tuần quá hạn T5)
    [Fact]
    public void BR013_Week_carries_phase_number_and_week_number()
    {
        var week = WeeklyTrend.Of([P(2, Week(5, D(12, 8)))]).Weeks.Single();

        Assert.Equal((2, 5), (week.PhaseNumber, week.Week));
    }

    // @BR-f13-tien-do-hoc-vien-014: chênh lệch tuần có giá trị đầu–cuối, số tuần cách nhau, không đánh giá
    [Theory]
    [InlineData(TrackedMetric.Weight, 73.8, 72.4, "Giảm 1,4 kg so với 5 tuần trước.")]
    [InlineData(TrackedMetric.Steps, 8900.0, 10840.0, "Tăng 1.940 bước so với 5 tuần trước.")]
    [InlineData(TrackedMetric.Sleep, 7.0, 7.0, "Không đổi so với 5 tuần trước.")]
    public void BR014_Remark_states_the_change_between_first_and_last_valued_weeks(TrackedMetric metric, double first, double last, string remark)
    {
        var weeks = new List<WeekProgress> { Week(1, D(10, 13), (metric, (decimal)first)) };
        weeks.AddRange(Enumerable.Range(2, 4).Select(n => Week(n, D(10, 13).AddDays(7 * (n - 1)), (metric, null))));
        weeks.Add(Week(6, D(11, 17), (metric, (decimal)last)));

        Assert.Equal(remark, WeeklyTrend.Of([P(1, [.. weeks])]).Remark(metric));
    }

    // @BR-f13-tien-do-hoc-vien-014: ít hơn hai tuần có giá trị → không có nhận xét
    [Fact]
    public void BR014_No_remark_with_fewer_than_two_valued_weeks()
    {
        var trend = WeeklyTrend.Of([P(1, Week(1, D(11, 10), (TrackedMetric.Weight, null)), Week(2, D(11, 17), (TrackedMetric.Weight, 72.4m)))]);

        Assert.Null(trend.Remark(TrackedMetric.Weight));
    }

    // @BR-f13-tien-do-hoc-vien-015: cân / ngủ 1 số lẻ, bước số nguyên, số 5 làm tròn ra xa 0
    [Fact]
    public void BR015_Values_are_rounded_away_from_zero()
    {
        var week = WeeklyTrend.Of([P(1, Week(2, D(11, 17), (TrackedMetric.Weight, 73.84m), (TrackedMetric.Steps, 9296.6m), (TrackedMetric.Sleep, 6.95m)))])
            .Weeks.Single();

        Assert.Equal(((decimal?)73.8m, (decimal?)9297m, (decimal?)7.0m), (week.Weight, week.Steps, week.Sleep));
    }

    // @BR-f13-tien-do-hoc-vien-015: đúng điểm giữa → làm tròn ra xa 0 (ToEven sẽ cho 72,4 và 9.296)
    [Fact]
    public void BR015_Midpoints_round_up_not_to_even()
    {
        var week = WeeklyTrend.Of([P(1, Week(2, D(11, 17), (TrackedMetric.Weight, 72.45m), (TrackedMetric.Steps, 9296.5m), (TrackedMetric.Sleep, 6.85m)))])
            .Weeks.Single();

        Assert.Equal(((decimal?)72.5m, (decimal?)9297m, (decimal?)6.9m), (week.Weight, week.Steps, week.Sleep));
    }
}
