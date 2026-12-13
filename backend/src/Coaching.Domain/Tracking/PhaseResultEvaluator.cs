using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>@BR-f10-chuyen-phase-027 @BR-f10-chuyen-phase-028: đánh giá một chỉ tiêu trên màn tổng kết.</summary>
public enum PhaseVerdict
{
    Met,
    NotMet,
    NotEvaluated,
    NoData,
}

/// <summary>
/// Một dòng "Kết quả so với chỉ tiêu": <see cref="Metric"/> null = dòng "Buổi hoàn thành" (<see cref="Sessions"/> = dự kiến / hoàn thành); chỉ số
/// check-in có đầu phase (TB tuần 1) và cuối phase (TB tuần cuối có số liệu).
/// </summary>
public sealed record PhaseResult(TrackedMetric? Metric, MetricTarget Target, decimal? Start, decimal? End, SessionCount? Sessions, PhaseVerdict Verdict);

/// <summary>
/// @ADR-f10-chuyen-phase-006 @BR-f10-chuyen-phase-027: Đạt / Chưa đạt tính từ CÙNG kết quả PhaseProgressCalculator của tiến độ F08 (số liệu khớp tab tiến
/// độ): bước, ngủ → trung bình cả phase thoả chỉ tiêu; buổi → hoàn thành ≥ dự kiến; cân nặng, vòng eo, tuân thủ → không tự chấm; không số liệu → "Chưa có
/// số liệu" (@BR-f10-chuyen-phase-028, không chặn kết thúc). Chỉ dùng cho màn tổng kết — tab tiến độ F08 vẫn không có nhãn đánh giá.
/// </summary>
public static class PhaseResultEvaluator
{
    // thứ tự dòng theo prototype AdChuyenPhase: Cân nặng, Vòng eo, Bước, Buổi hoàn thành, Ngủ (tuân thủ suy ra ở cuối)
    private static readonly TrackedMetric?[] Order =
    [
        TrackedMetric.Weight, TrackedMetric.Waist, TrackedMetric.Steps, null, TrackedMetric.Sleep, TrackedMetric.TrainingAdherence,
        TrackedMetric.DietAdherence,
    ];

    public static IReadOnlyList<PhaseResult> Evaluate(PhaseProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var rows = progress.Summary.Averages
            .Select(average => new PhaseResult(average.Metric, average.Target,
                FirstWithData(progress.Weeks.Take(1), average.Metric),
                FirstWithData(progress.Weeks.Reverse(), average.Metric),
                null, VerdictOf(average)))
            .ToList();
        var sessions = progress.Summary.Sessions;
        rows.Add(new PhaseResult(null, MetricTarget.None, null, null, sessions,
            sessions.Planned == 0 ? PhaseVerdict.NoData
            : sessions.Completed >= sessions.Planned ? PhaseVerdict.Met
            : PhaseVerdict.NotMet));
        return rows.OrderBy(r => Array.IndexOf(Order, r.Metric)).ToList();
    }

    // OQ-01 tech-design (PO 13/12): đầu phase = TB tuần 1; cuối phase = TB tuần cuối có số liệu
    private static decimal? FirstWithData(IEnumerable<WeekProgress> weeks, TrackedMetric metric) =>
        weeks.Select(w => w.Metrics.FirstOrDefault(m => m.Metric == metric)).FirstOrDefault(m => m is { Days: > 0 })?.Average;

    private static PhaseVerdict VerdictOf(MetricProgress average)
    {
        if (average.Average is not { } value || average.Days == 0)
            return PhaseVerdict.NoData;
        return average.Metric is TrackedMetric.Steps or TrackedMetric.Sleep && average.Target.Range is { } target
            ? target.IsMetBy(value) ? PhaseVerdict.Met : PhaseVerdict.NotMet
            : PhaseVerdict.NotEvaluated;
    }
}
