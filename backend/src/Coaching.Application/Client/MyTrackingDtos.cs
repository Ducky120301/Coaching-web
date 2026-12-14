namespace Coaching.Application.Client;

// @ADR-f12-nhat-ky-checkin-008: DTO RIÊNG phía học viên cho nhật ký / check-in — không có ghi chú hồ sơ, lý do / người sửa phiên bản, mục tiêu phase tiếp
// theo (NFR-f12-nhat-ky-checkin-002). Ngày nghiệp vụ là DateOnly (JSON "yyyy-MM-dd").

public sealed record MyLogSetDto(int Number, decimal? Kg, int Reps);

public sealed record MyPreviousSetDto(decimal? Kg, int? Reps);

public sealed record MyPreviousDto(DateOnly Date, IReadOnlyList<MyPreviousSetDto> Sets);

/// <summary>ActualRir: "0" | "1" | "2" | "3" | "4+" | null. CoachNote: ghi chú giáo án của bài; Note: ghi chú do học viên viết.</summary>
public sealed record MyLogExerciseDto(int Slot, Guid ExerciseId, string Name, string? VideoUrl, int PlannedSets, string PlannedReps,
    string PlannedRir, int RestSeconds, string? CoachNote, string? ActualRir, string? Note, IReadOnlyList<MyLogSetDto> Sets, decimal Volume,
    MyPreviousDto? Previous);

public sealed record MyLogProgressDto(int Logged, int Total);

/// <summary>Status: "NotStarted" | "Draft" | "Completed" | "Skipped". BlockedCode: mã lỗi khi CanEdit = false.</summary>
public sealed record MySessionLogDto(DateOnly Date, DateOnly Origin, Guid PhaseId, string PhaseName, int? WeekNumber, string SessionName,
    string Status, MyLogProgressDto Progress, DateTimeOffset? SavedAt, bool CanEdit, string? BlockedCode, IReadOnlyList<MyLogExerciseDto> Exercises);

/// <summary>Trả sau mỗi lệnh ghi nhật ký. ExerciseVolume: volume bài vừa sửa (null với lệnh trạng thái).</summary>
public sealed record MySessionLogSummaryDto(string Status, MyLogProgressDto Progress, DateTimeOffset SavedAt, decimal? ExerciseVolume);

// @BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044
public sealed record MyCheckInValuesDto(decimal? WeightKg, int? Steps, decimal? SleepHours, byte? TrainingAdherence, byte? DietAdherence,
    decimal? WaistCm);

/// <summary>@BR-f12-nhat-ky-checkin-036 @BR-f12-nhat-ky-checkin-044: Status "Completed" | "Draft" | "Skipped" | "NotLogged"; null ở MyCheckInDto = ngày nghỉ.</summary>
public sealed record MyActualSessionDto(string Name, string Status);

public sealed record MyCheckInDayDto(DateOnly Date, decimal? WeightKg, int? Steps, decimal? SleepHours);

/// <summary>
/// Metrics: chỉ số coach yêu cầu ("Weight", "Steps", "Sleep", "Adherence", "Waist"). Recent: 7 ngày tới Date. Note: ghi chú do học viên viết
/// (@ADR-f12-nhat-ky-checkin-008), không phải ghi chú nội bộ của coach.
/// </summary>
public sealed record MyCheckInDto(DateOnly Date, int? WeekNumber, MyCheckInValuesDto Values, string? Note, DateTimeOffset? SavedAt,
    IReadOnlyList<string> Metrics, MyActualSessionDto? ActualSession, IReadOnlyList<MyCheckInDayDto> Recent, bool CanEdit, string? BlockedCode);
