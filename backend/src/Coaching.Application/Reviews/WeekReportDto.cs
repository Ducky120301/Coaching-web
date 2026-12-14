using Coaching.Domain.Tracking;

namespace Coaching.Application.Reviews;

public sealed record WeekSessionsDto(int Completed, int Planned, IReadOnlyList<WeekSessionGapDto> NotCompleted);
public sealed record WeekSessionGapDto(DateOnly Date, string Name, string Status);
public sealed record WeekMetricDto(string Metric, decimal? Average, int Days, int DayCount, decimal? TargetFrom, decimal? TargetTo, string? TargetText,
    decimal? Previous, decimal? Change);
public sealed record WeekDayDto(DateOnly Date, WeekDaySessionDto? Session, decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence,
    byte? DietAdherence);
public sealed record WeekDaySessionDto(string Name, string Status, int? Logged, int? Total);
public sealed record WeekSetDto(decimal? Kg, int? Reps);
public sealed record WeekExerciseDto(Guid ExerciseId, string Name, IReadOnlyList<WeekSetDto>? PreviousSets, IReadOnlyList<WeekSetDto>? Sets,
    decimal? PreviousVolume, decimal? Volume, decimal? ChangePercent);

/// <summary>@ADR-f09-review-tuan-004: bản chụp / xem trước dùng chung hai phía.</summary>
public sealed record WeekReportDto(int SchemaVersion, WeekSessionsDto Sessions, IReadOnlyList<WeekMetricDto> Metrics, int? Stress, int? PreviousStress,
    bool HasPrevious, IReadOnlyList<WeekDayDto> Days, IReadOnlyList<WeekExerciseDto> Exercises)
{
    public static WeekReportDto From(WeekReport r)
    {
        ArgumentNullException.ThrowIfNull(r);
        return new WeekReportDto(r.SchemaVersion,
            new WeekSessionsDto(r.Sessions.Completed, r.Sessions.Planned, r.Sessions.NotCompleted.Select(g => new WeekSessionGapDto(g.Date, g.Name, g.Status)).ToList()),
            r.Metrics.Select(m => new WeekMetricDto(m.Metric.ToString(), m.Average, m.Days, m.DayCount, m.TargetFrom, m.TargetTo, m.TargetText, m.Previous, m.Change)).ToList(),
            r.Stress, r.PreviousStress, r.HasPrevious,
            r.Days.Select(d => new WeekDayDto(d.Date, d.SessionName is null ? null : new WeekDaySessionDto(d.SessionName, d.SessionStatus!, d.Logged, d.Total),
                d.WeightKg, d.Steps, d.SleepHours, d.TrainingAdherence, d.DietAdherence)).ToList(),
            r.Exercises.Select(e => new WeekExerciseDto(e.ExerciseId, e.Name, e.PreviousSets?.Select(s => new WeekSetDto(s.Kg, s.Reps)).ToList(),
                e.Sets?.Select(s => new WeekSetDto(s.Kg, s.Reps)).ToList(), e.PreviousVolume, e.Volume, e.ChangePercent)).ToList());
    }
}
