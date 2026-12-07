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

/// <summary>Một tuần đã bắt đầu: From/To là 7 ngày của tuần; Partial = tuần chưa trọn (đang chạy hoặc phase kết thúc giữa tuần).</summary>
public sealed record WeekProgress(int Number, DateOnly From, DateOnly To, bool Partial, int DaysPassed, SessionCount Sessions,
    IReadOnlyList<MetricProgress> Metrics, IReadOnlyList<ExerciseVolume> Volume);

/// <summary>Cả phase: số tuần đã bắt đầu, số ngày đã qua, buổi, trung bình trên mọi ngày có giá trị, volume mỗi tuần theo bài.</summary>
public sealed record PhaseSummary(int StartedWeeks, int DaysPassed, SessionCount Sessions, IReadOnlyList<MetricProgress> Averages,
    IReadOnlyList<ExerciseVolume> VolumePerWeek);

public sealed record PhaseProgress(IReadOnlyList<WeekProgress> Weeks, PhaseSummary Summary);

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
        if (phase.Status is PhaseStatus.Running or PhaseStatus.Ended)
        {
            for (var number = 1; ; number++)
            {
                var from = phase.StartDate.AddDays(7 * (number - 1));
                // @BR-f08-dashboard-tien-do-023: chỉ tuần đã bắt đầu (phase quá hạn sang tuần 5 vẫn có tuần 5 — BR-f08-dashboard-tien-do-029)
                if (from > lastCounted)
                    break;
                var to = from.AddDays(6);
                var countedTo = Min(to, lastCounted);
                var planned = from <= sessionCutoff ? schedule.Sessions(from, Min(to, sessionCutoff)).Count : 0;
                var weekLogs = phaseLogs.Where(l => l.Date >= from && l.Date <= countedTo).ToList();
                // @BR-f08-dashboard-tien-do-023: chỉ tiêu theo phiên bản có hiệu lực vào ngày cuối được tính của tuần
                // (quyết định PO 07/12: phiên bản đổi giữa tuần thì cả tuần theo phiên bản mới)
                var content = schedule.ContentOn(countedTo);
                weeks.Add(new WeekProgress(number, from, to, to > lastCounted, countedTo.DayNumber - from.DayNumber + 1,
                    new SessionCount(planned, ProgressMath.Completed(weekLogs)),
                    Metrics(content, checkIns, from, countedTo),
                    Volumes(weekLogs)));
            }
        }

        return new PhaseProgress(weeks, Summarize(phase, schedule, weeks, phaseLogs, checkIns, lastCounted));
    }

    private static PhaseSummary Summarize(Phase phase, PlannedSchedule schedule, IReadOnlyList<WeekProgress> weeks, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, DateOnly lastCounted)
    {
        var sessions = new SessionCount(weeks.Sum(w => w.Sessions.Planned), weeks.Sum(w => w.Sessions.Completed));
        if (weeks.Count == 0)
            return new PhaseSummary(0, 0, sessions, [], []);
        // @BR-f08-dashboard-tien-do-026: trung bình phase trên mọi ngày có giá trị trong phase (không phải trung bình của các tuần)
        var averages = Metrics(schedule.ContentOn(lastCounted), checkIns, phase.StartDate, lastCounted);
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

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
