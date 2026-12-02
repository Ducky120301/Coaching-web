using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

internal static class SessionExerciseMapping
{
    /// <summary>
    /// @BR-f05a-phase-buoi-tap-022: theo Position. @BR-f05a-phase-buoi-tap-026: RPE luôn suy ra từ RIR.
    /// @BR-f05a-phase-buoi-tap-032: tên/nhóm cơ/dụng cụ/video lấy từ bản chụp. Mã reps/RIR/RPE dùng "-" (web hiển thị "–").
    /// </summary>
    public static IReadOnlyList<SessionExerciseDto> ToDtos(IEnumerable<SessionExercise> rows) => rows
        .OrderBy(r => r.Position)
        .Select(r => new SessionExerciseDto(r.Id, r.Position, r.ExerciseId, r.Snapshot.Name, r.Snapshot.MuscleGroup,
            r.Snapshot.Equipment, r.Snapshot.VideoUrl, r.Dose.Sets, r.Dose.Reps, r.Dose.Rir, r.Dose.Rpe, r.Dose.RestSeconds, r.Note))
        .ToList();
}
