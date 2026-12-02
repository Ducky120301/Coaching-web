using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Exercises;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;

namespace Coaching.Application.Plans.Queries;

public sealed class GetPhaseExerciseDefaultsHandler(
    CurrentCoach currentCoach,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories)
{
    // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005: cùng hàm với lúc lưu;
    // bài ẩn / của coach khác / không có → 404 exercise.not_found (NFR-f05a-phase-buoi-tap-002)
    public async Task<Result<PhaseExerciseDefaultsDto>> HandleAsync(Guid exerciseId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coach.Id, [exerciseId], ct);
        if (library.SnapshotFor(exerciseId) is not { } snapshot)
            return ExerciseErrors.NotFound;

        var dose = library.DefaultDoseFor(exerciseId);
        return new PhaseExerciseDefaultsDto(exerciseId, snapshot.Name, snapshot.MuscleGroup, snapshot.Equipment, snapshot.VideoUrl,
            dose.Sets, dose.Reps, dose.Rir, dose.Rpe, dose.RestSeconds);
    }
}
