using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

public sealed record SessionCount(int Planned, int Completed);

/// <summary>@BR-f08-dashboard-tien-do-024: bước / ngủ → chỉ tiêu cấu trúc; cân nặng → chữ coach ghi; tuân thủ, vòng eo → không có. Không có cờ đạt / không đạt.</summary>
public sealed record MetricTarget(ActivityTarget? Range, string? Text)
{
    public static readonly MetricTarget None = new(null, null);
}

/// <summary>Trung bình một chỉ số + số ngày có giá trị. Không có trường đánh giá (spec §5).</summary>
public sealed record MetricProgress(TrackedMetric Metric, MetricTarget Target, decimal? Average, int Days);

public sealed record ExerciseVolume(Guid ExerciseId, string Name, decimal Kg);

/// <summary>
/// Một tuần đã bắt đầu: From/To là 7 ngày của tuần; Partial = tuần chưa trọn (đang chạy hoặc phase kết thúc giữa tuần).
/// SessionsTarget (BUG-07, @BR-f08-dashboard-tien-do-023) = chỉ tiêu buổi tập = số buổi dự kiến của cả tuần (không cắt tới hôm qua như Sessions.Planned).
/// </summary>
public sealed record WeekProgress(int Number, DateOnly From, DateOnly To, bool Partial, int DaysPassed, SessionCount Sessions,
    IReadOnlyList<MetricProgress> Metrics, IReadOnlyList<ExerciseVolume> Volume, int SessionsTarget = 0);

/// <summary>Cả phase: số tuần đã bắt đầu, số ngày đã qua, buổi, trung bình trên mọi ngày có giá trị thuộc các tuần theo dõi chỉ số (@BR-f14-chinh-hanh-vi-nho-020), volume mỗi tuần theo bài.</summary>
public sealed record PhaseSummary(int StartedWeeks, int DaysPassed, SessionCount Sessions, IReadOnlyList<MetricProgress> Averages,
    IReadOnlyList<ExerciseVolume> VolumePerWeek);

public sealed record PhaseProgress(IReadOnlyList<WeekProgress> Weeks, PhaseSummary Summary);

/// <summary>@BR-f08-dashboard-tien-do-027: chênh lệch tuyệt đối (sau − trước); null = một bên không có trung bình.</summary>
public sealed record MetricChange(TrackedMetric Metric, decimal? Previous, decimal? Current, decimal? Change);

/// <summary>@BR-f08-dashboard-tien-do-022 @BR-f08-dashboard-tien-do-027: volume mỗi tuần hai bên; % thay đổi chỉ khi cùng bài, cả hai &gt; 0.</summary>
public sealed record VolumeChange(Guid ExerciseId, string Name, decimal? Previous, decimal? Current, decimal? ChangePercent);

/// <summary>Thay đổi giữa phase liền trước và phase đang xem — không nhãn đánh giá (spec §5).</summary>
public sealed record PhaseComparison(IReadOnlyList<MetricChange> Metrics, IReadOnlyList<VolumeChange> Volume);

/// <summary>
/// @ADR-f08-dashboard-tien-do-005: chỉ tiêu và thực tế của một phase tính khi đọc (không lưu sẵn) — lịch dự kiến từ PlannedSchedule, mọi phép đếm /
/// trung bình / volume từ ProgressMath (NFR-f08-dashboard-tien-do-004). "Hôm nay" là ngày giờ Việt Nam do handler truyền.
/// </summary>
public static class PhaseProgressCalculator
{
    public static PhaseProgress Calculate(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(moves);
        ArgumentNullException.ThrowIfNull(logs);
        ArgumentNullException.ThrowIfNull(checkIns);

        var schedule = PlannedSchedule.Of(phase, moves, today);
        var ended = phase.Status == PhaseStatus.Ended;
        // @BR-f08-dashboard-tien-do-020: ngày đã qua tính tới hôm nay; @BR-f08-dashboard-tien-do-029: phase đang chạy giữ ngày quá hạn, đã kết thúc dừng ở EndedOn
        var lastCounted = Min(schedule.LastDay, today);
        // @BR-f08-dashboard-tien-do-019: buổi dự kiến tới hôm qua; khoảng đã qua (phase kết thúc) → tới hết khoảng
        var sessionCutoff = ended ? schedule.LastDay : Min(schedule.LastDay, today.AddDays(-1));
        // Quyết định PO 07/12: buổi hoàn thành đếm tới hết hôm nay còn buổi dự kiến chỉ đếm tới hôm qua — nên tử số có thể vượt mẫu số (6/5); không phải lỗi.
        var phaseLogs = logs.Where(l => l.PhaseId == phase.Id && schedule.Contains(l.Date)).ToList();

        var weeks = new List<WeekProgress>();
        var tracked = new List<(DateOnly From, DateOnly To, PlanContent Content)>(); // @ADR-f14-chinh-hanh-vi-nho-007
        if (phase.Status is PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended) // @BR-f10-chuyen-phase-023
        {
            var timeline = phase.TimelineOn(today); // @ADR-f10-chuyen-phase-002 @BR-f10-chuyen-phase-021: tuần có ngày dừng vẫn đủ 7 ngày tập
            for (var number = 1; ; number++)
            {
                var range = timeline.WeekRange(number);
                var from = range.Start;
                // @BR-f08-dashboard-tien-do-023: chỉ tuần đã bắt đầu (phase quá hạn sang tuần 5 vẫn có tuần 5 — BR-f08-dashboard-tien-do-029)
                if (from > lastCounted)
                    break;
                var to = range.End;
                var countedTo = Min(to, lastCounted);
                var planned = from <= sessionCutoff ? schedule.Sessions(from, Min(to, sessionCutoff)).Count : 0;
                var weekLogs = phaseLogs.Where(l => l.Date >= from && l.Date <= countedTo).ToList();
                // @BR-f08-dashboard-tien-do-023: chỉ tiêu theo phiên bản có hiệu lực vào ngày cuối được tính của tuần
                // (quyết định PO 07/12: phiên bản đổi giữa tuần thì cả tuần theo phiên bản mới)
                var content = schedule.ContentOn(countedTo);
                tracked.Add((from, countedTo, content));
                weeks.Add(new WeekProgress(number, from, to, to > lastCounted, countedTo.DayNumber - from.DayNumber + 1,
                    new SessionCount(planned, ProgressMath.Completed(weekLogs)),
                    Metrics(content, checkIns, from, countedTo),
                    Volumes(weekLogs),
                    // BUG-07 @BR-f08-dashboard-tien-do-023: chỉ tiêu = buổi dự kiến của cả tuần (như review tuần — BR-f09-review-tuan-028)
                    schedule.Sessions(from, Min(to, schedule.LastDay)).Count));
            }
        }

        return new PhaseProgress(weeks, Summarize(phase, weeks, tracked, phaseLogs, checkIns, lastCounted));
    }

    private static PhaseSummary Summarize(Phase phase, IReadOnlyList<WeekProgress> weeks,
        IReadOnlyList<(DateOnly From, DateOnly To, PlanContent Content)> tracked, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, DateOnly lastCounted)
    {
        var sessions = new SessionCount(weeks.Sum(w => w.Sessions.Planned), weeks.Sum(w => w.Sessions.Completed));
        if (weeks.Count == 0)
            return new PhaseSummary(0, 0, sessions, [], []);
        // @BR-f08-dashboard-tien-do-026: trung bình phase trên mọi ngày có giá trị thuộc các tuần theo dõi chỉ số (@BR-f14-chinh-hanh-vi-nho-020; không phải trung bình của các tuần)
        // @BR-f14-chinh-hanh-vi-nho-019 @BR-f14-chinh-hanh-vi-nho-020 @BR-f14-chinh-hanh-vi-nho-021 @ADR-f14-chinh-hanh-vi-nho-007: chỉ số có khi ít nhất một
        // tuần theo dõi; trung bình trên ngày có giá trị của các tuần theo dõi; chỉ tiêu của tuần cuối theo dõi
        var union = tracked.Aggregate(default(CheckInMetric), (all, w) => all | w.Content.Metrics);
        var averages = TrackedMetrics.Of(union)
            .Select(metric =>
            {
                var weeksTracking = tracked.Where(w => TrackedMetrics.Of(w.Content.Metrics).Contains(metric)).ToList();
                var values = checkIns
                    .Where(c => weeksTracking.Any(w => c.Date >= w.From && c.Date <= w.To))
                    .Select(c => TrackedMetrics.ValueOf(c, metric)).OfType<decimal>().ToList();
                return new MetricProgress(metric, TargetOf(weeksTracking[^1].Content.Targets, metric), ProgressMath.Average(values), values.Count);
            })
            .ToList();
        // Quyết định PO 07/12: volume mỗi tuần để so sánh = tổng volume / số tuần đã bắt đầu (không phải / số tuần của phase)
        var perWeek = Volumes(logs.Where(l => l.Date <= lastCounted).ToList())
            .Select(v => v with { Kg = Math.Round(v.Kg / weeks.Count, 2, MidpointRounding.AwayFromZero) })
            .ToList();
        return new PhaseSummary(weeks.Count, lastCounted.DayNumber - phase.StartDate.DayNumber + 1, sessions, averages, perWeek);
    }

    /// <summary>@BR-f08-dashboard-tien-do-020 @BR-f08-dashboard-tien-do-025: mỗi chỉ số phase theo dõi (theo phiên bản), trung bình trên ngày có giá trị.</summary>
    private static IReadOnlyList<MetricProgress> Metrics(PlanContent content, IReadOnlyList<CheckIn> checkIns, DateOnly from, DateOnly to)
    {
        var inRange = checkIns.Where(c => c.Date >= from && c.Date <= to).ToList();
        return TrackedMetrics.Of(content.Metrics)
            .Select(metric =>
            {
                var values = inRange.Select(c => TrackedMetrics.ValueOf(c, metric)).OfType<decimal>().ToList();
                return new MetricProgress(metric, TargetOf(content.Targets, metric), ProgressMath.Average(values), values.Count);
            })
            .ToList();
    }

    /// <summary>@BR-f08-dashboard-tien-do-024: cân nặng nguyên văn; tuân thủ / vòng eo không có chỉ tiêu; không đánh giá đạt hay không đạt.</summary>
    private static MetricTarget TargetOf(ActivityTargets targets, TrackedMetric metric) => metric switch
    {
        TrackedMetric.Steps => new MetricTarget(targets.Steps, null),
        TrackedMetric.Sleep => new MetricTarget(targets.Sleep, null),
        TrackedMetric.Weight => new MetricTarget(null, targets.Weight),
        _ => MetricTarget.None,
    };

    /// <summary>@BR-f08-dashboard-tien-do-021: volume theo bài thư viện ở mọi buổi đã có nhật ký (mọi trạng thái).</summary>
    private static IReadOnlyList<ExerciseVolume> Volumes(IReadOnlyList<SessionLog> logs) =>
        logs.SelectMany(l => l.Sets)
            .GroupBy(s => s.ExerciseId)
            .Select(g => new ExerciseVolume(g.Key, g.First().ExerciseName, ProgressMath.Volume(g)))
            .OrderBy(v => v.Name, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// @BR-f08-dashboard-tien-do-027: chỉ số check-in → chênh lệch tuyệt đối của trung bình phase (BR-f08-dashboard-tien-do-026); volume theo bài → % thay
    /// đổi volume mỗi tuần, chỉ giữa cùng bài thư viện khi cả hai bên &gt; 0 (BR-f08-dashboard-tien-do-022). Buổi hoàn thành: hai tỉ lệ đọc thẳng từ hai
    /// PhaseSummary, không tính thay đổi. Không nhãn đánh giá.
    /// </summary>
    public static PhaseComparison Compare(PhaseSummary previous, PhaseSummary current)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(current);
        var metrics = Enum.GetValues<TrackedMetric>()
            .Where(m => previous.Averages.Any(a => a.Metric == m) || current.Averages.Any(a => a.Metric == m))
            .Select(m =>
            {
                var before = previous.Averages.FirstOrDefault(a => a.Metric == m)?.Average;
                var after = current.Averages.FirstOrDefault(a => a.Metric == m)?.Average;
                return new MetricChange(m, before, after, ProgressMath.Difference(before, after));
            })
            .ToList();
        var volume = previous.VolumePerWeek.Select(v => v.ExerciseId)
            .Union(current.VolumePerWeek.Select(v => v.ExerciseId))
            .Select(id =>
            {
                var before = previous.VolumePerWeek.FirstOrDefault(v => v.ExerciseId == id);
                var after = current.VolumePerWeek.FirstOrDefault(v => v.ExerciseId == id);
                return new VolumeChange(id, (after ?? before)!.Name, before?.Kg, after?.Kg,
                    ProgressMath.VolumeChangePercent(before?.Kg ?? 0m, after?.Kg ?? 0m));
            })
            .OrderBy(v => v.Name, StringComparer.Ordinal)
            .ToList();
        return new PhaseComparison(metrics, volume);
    }

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
