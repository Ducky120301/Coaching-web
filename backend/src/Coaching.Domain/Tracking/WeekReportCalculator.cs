using Coaching.Domain.Plans;

namespace Coaching.Domain.Tracking;

/// <summary>
/// @ADR-f09-review-tuan-004: số liệu tuần của review = WeekProgress của PhaseProgressCalculator (F08) tính với today = LastDay + 1 (trọn tuần —
/// @BR-f09-review-tuan-032) — một cách tính cho tiến độ phase và review.
/// </summary>
public static class WeekReportCalculator
{
    public const int SchemaVersion = 1;

    public static WeekReport Calculate(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs, IReadOnlyList<CheckIn> checkIns,
        ReviewWeek week, int? stress, int? previousStress)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(week);
        var progress = PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, week.LastDay.AddDays(1));
        var current = progress.Weeks.Single(w => w.Number == week.Number);
        // @ADR-f09-review-tuan-004: WeekProgress.To không cắt theo ngày kết thúc phase → so From và ngày cuối đã tính
        if (current.From != week.Start || current.From.AddDays(current.DaysPassed - 1) != week.LastDay)
            throw new InvalidOperationException($"Tuần {week.Number} của tiến độ không khớp tuần review.");
        // @BR-f09-review-tuan-033: so với tuần n−1 cùng phase; tuần 1 không so
        var previous = week.Number > 1 ? progress.Weeks.SingleOrDefault(w => w.Number == week.Number - 1) : null;

        var metrics = current.Metrics.Select(m =>
        {
            var before = previous?.Metrics.SingleOrDefault(p => p.Metric == m.Metric)?.Average;
            // @BR-f09-review-tuan-029 @BR-f09-review-tuan-031
            return new WeekMetric(m.Metric, m.Average, m.Days, week.TrainingDays, m.Target.Range?.From, m.Target.Range?.To, m.Target.Text,
                before, ProgressMath.Difference(before, m.Average));
        }).ToList();

        return new WeekReport(SchemaVersion, week.Number, Sessions(phase, moves, logs, week), metrics, stress,
            week.Number > 1 ? previousStress : null, previous is not null, [], []);
    }

    /// <summary>@BR-f09-review-tuan-028: buổi Hoàn thành / buổi dự kiến của tuần + buổi chưa Hoàn thành (Lưu dở, Bỏ buổi, chưa ghi).</summary>
    private static WeekSessionCount Sessions(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs, ReviewWeek week)
    {
        var schedule = StudentSchedule.Of(phase, moves, week.LastDay.AddDays(1));
        var planned = schedule.Sessions(week.Start, week.LastDay);
        var byDay = logs.Where(l => l.PhaseId == phase.Id).ToDictionary(l => l.Date);
        var gaps = new List<WeekSessionGap>();
        var completed = 0;
        foreach (var session in planned)
        {
            var status = byDay.TryGetValue(session.Date, out var log) ? log.Status : (SessionLogStatus?)null;
            if (status == SessionLogStatus.Completed)
                completed++;
            else
                gaps.Add(new WeekSessionGap(session.Date, session.Content.Name, status?.ToString() ?? "NotLogged"));
        }
        return new WeekSessionCount(completed, planned.Count, gaps);
    }
}
