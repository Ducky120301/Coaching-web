namespace Coaching.Domain.Tracking;

/// <summary>@ADR-f09-review-tuan-004 NFR-f09-review-tuan-003: bản chụp số liệu một tuần — đủ để hiển thị lại không cần dữ liệu gốc.</summary>
public sealed record WeekReport(int SchemaVersion, int Week, WeekSessionCount Sessions, IReadOnlyList<WeekMetric> Metrics, int? Stress,
    int? PreviousStress, bool HasPrevious, IReadOnlyList<WeekDay> Days, IReadOnlyList<WeekExerciseRow> Exercises);

public sealed record WeekSessionCount(int Completed, int Planned, IReadOnlyList<WeekSessionGap> NotCompleted);

/// <summary>Buổi dự kiến chưa Hoàn thành: Status "Draft" | "Skipped" | "NotLogged".</summary>
public sealed record WeekSessionGap(DateOnly Date, string Name, string Status);

public sealed record WeekMetric(TrackedMetric Metric, decimal? Average, int Days, int DayCount, decimal? TargetFrom, decimal? TargetTo,
    string? TargetText, decimal? Previous, decimal? Change);

public sealed record WeekDay(DateOnly Date, string? SessionName, string? SessionStatus, int? Logged, int? Total, decimal? WeightKg, int? Steps,
    decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence);

public sealed record WeekSet(decimal? Kg, int? Reps);

public sealed record WeekExerciseRow(Guid ExerciseId, string Name, IReadOnlyList<WeekSet>? PreviousSets, IReadOnlyList<WeekSet>? Sets,
    decimal? PreviousVolume, decimal? Volume, decimal? ChangePercent);
