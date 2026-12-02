namespace Coaching.Application.Plans;

/// <summary>@ADR-f05a-phase-buoi-tap-005: bản chụp + liều mặc định của bài nếu thêm vào buổi ngay bây giờ (mã reps/RIR/RPE dùng "-").</summary>
public sealed record PhaseExerciseDefaultsDto(
    Guid ExerciseId,
    string Name,
    string MuscleGroup,
    string Equipment,
    string? VideoUrl,
    int Sets,
    string Reps,
    string Rir,
    string Rpe,
    int RestSeconds);
