
using Coaching.Application.Plans;
using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>@ADR-f08-dashboard-tien-do-005: kết quả PhaseProgressCalculator → DTO (mã chỉ số, chỉ tiêu cấu trúc / chữ, không đánh giá).</summary>
public static class PhaseProgressViews
{
    public static PhaseProgressDto ToDto(Phase phase, PhaseProgress progress)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(progress);
        return new PhaseProgressDto(PhaseOf(phase), progress.Weeks.Select(Week).ToList(), Summary(phase, progress.Summary), null, []);
    }

    internal static ProgressPhaseDto PhaseOf(Phase p) => new(p.Id, p.Name, p.Status.ToString(), p.StartDate, p.EndDate, p.EndedOn, p.Weeks);

    internal static PhaseSummaryDto Summary(Phase p, PhaseSummary s) =>
        new(p.Id, p.Name, p.Weeks, s.StartedWeeks, s.DaysPassed, Sessions(s.Sessions), s.Averages.Select(Metric).ToList(),
            s.VolumePerWeek.Select(Volume).ToList());

    private static ProgressWeekDto Week(WeekProgress w) =>
        new(w.Number, w.From, w.To, w.Partial, w.DaysPassed, Sessions(w.Sessions), w.Metrics.Select(Metric).ToList(), w.Volume.Select(Volume).ToList());

    private static SessionCountDto Sessions(SessionCount c) => new(c.Planned, c.Completed);

    private static ProgressMetricDto Metric(MetricProgress m) =>
        new(TrackedMetrics.Code(m.Metric), TargetDto.Of(m.Target.Range), m.Target.Text, m.Average, m.Days);

    private static ExerciseVolumeDto Volume(ExerciseVolume v) => new(v.ExerciseId, v.Name, v.Kg);
}
