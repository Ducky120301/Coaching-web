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
            week.Number > 1 ? previousStress : null, previous is not null, Days(phase, moves, logs, checkIns, week), Exercises(phase, logs, week));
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

    /// <summary>@BR-f09-review-tuan-036: mỗi ngày của tuần — buổi thực tế (tên, trạng thái nhật ký, tiến độ ghi) + chỉ số check-in.</summary>
    private static IReadOnlyList<WeekDay> Days(Phase phase, IReadOnlyList<SessionMove> moves, IReadOnlyList<SessionLog> logs,
        IReadOnlyList<CheckIn> checkIns, ReviewWeek week)
    {
        var schedule = StudentSchedule.Of(phase, moves, week.LastDay.AddDays(1));
        var byDay = logs.Where(l => l.PhaseId == phase.Id).ToDictionary(l => l.Date);
        var checkInOf = checkIns.ToDictionary(c => c.Date);
        var rows = new List<WeekDay>();
        for (var day = week.Start; day <= week.LastDay; day = day.AddDays(1))
        {
            var planned = schedule.SessionsOn(day).FirstOrDefault();
            byDay.TryGetValue(day, out var log);
            checkInOf.TryGetValue(day, out var c);
            var name = log?.SessionName ?? planned?.Content.Name;
            var status = log?.Status.ToString() ?? (planned is null ? null : "NotLogged");
            (int Logged, int Total)? progress = log is null ? null : log.Progress;
            rows.Add(new WeekDay(day, name, status, progress?.Logged, progress?.Total, c?.WeightKg, c?.Steps, c?.SleepHours, c?.TrainingAdherence,
                c?.DietAdherence));
        }
        return rows;
    }

    /// <summary>@BR-f09-review-tuan-037: mỗi bài có set ở tuần n hoặc n−1 — set của nhật ký muộn nhất trong mỗi tuần, volume mỗi tuần, % thay đổi (F08 BR-022).</summary>
    private static IReadOnlyList<WeekExerciseRow> Exercises(Phase phase, IReadOnlyList<SessionLog> logs, ReviewWeek week)
    {
        var timeline = phase.TimelineOn(week.LastDay.AddDays(1));
        var previousRange = week.Number > 1 ? timeline.WeekRange(week.Number - 1) : null;
        var current = logs.Where(l => l.PhaseId == phase.Id && l.Date >= week.Start && l.Date <= week.LastDay).ToList();
        var before = previousRange is null ? [] : logs.Where(l => l.PhaseId == phase.Id && l.Date >= previousRange.Start && l.Date <= previousRange.End).ToList();
        // Thứ tự dòng cố định: theo lần xuất hiện đầu của bài — ngày nhật ký, rồi vị trí set trong nhật ký — không phụ thuộc thứ tự logs của caller
        var orderedSets = current.Concat(before).OrderBy(l => l.Date).SelectMany(l => l.Sets).ToList();
        var exerciseIds = orderedSets.Select(s => s.ExerciseId).Distinct();
        var rows = new List<WeekExerciseRow>();
        foreach (var id in exerciseIds)
        {
            var name = orderedSets.First(s => s.ExerciseId == id).ExerciseName;
            var (sets, volume) = Latest(current, id);
            var (previousSets, previousVolume) = Latest(before, id);
            var change = previousVolume is > 0 && volume is > 0 ? ProgressMath.VolumeChangePercent(previousVolume.Value, volume.Value) : null;
            rows.Add(new WeekExerciseRow(id, name, previousSets, sets, previousVolume, volume, change));
        }
        return rows;
    }

    private static (IReadOnlyList<WeekSet>? Sets, decimal? Volume) Latest(IReadOnlyList<SessionLog> logs, Guid exerciseId)
    {
        var withExercise = logs.Where(l => l.Sets.Any(s => s.ExerciseId == exerciseId)).ToList();
        if (withExercise.Count == 0)
            return (null, null);
        var latest = withExercise.MaxBy(l => l.Date)!;
        var sets = latest.Sets.Where(s => s.ExerciseId == exerciseId).OrderBy(s => s.Position).Select(s => new WeekSet(s.Kg, s.Reps)).ToList();
        // @BR-f09-review-tuan-030: volume tuần = tổng kg × reps (set đủ kg và reps) của mọi nhật ký trong tuần
        var volume = ProgressMath.Volume(withExercise.SelectMany(l => l.Sets).Where(s => s.ExerciseId == exerciseId));
        return (sets, volume);
    }
}
