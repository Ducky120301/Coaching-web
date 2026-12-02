using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-005: thư viện bài tập của coach cho một lần soạn — bản chụp + liều mặc định (PlanDose.FromLibrary)
/// chỉ cho bài đang không ẩn (@BR-f05a-phase-buoi-tap-020). Bài ẩn / không có / của coach khác → không có bản chụp.
/// </summary>
public sealed class PlanExerciseLibrary
{
    private readonly Dictionary<Guid, (ExerciseSnapshot Snapshot, PlanDose Dose)> _visible;

    private PlanExerciseLibrary(Dictionary<Guid, (ExerciseSnapshot Snapshot, PlanDose Dose)> visible) => _visible = visible;

    public static IEnumerable<Guid> ExerciseIdsOf(IEnumerable<SessionDraft> sessions) =>
        sessions.SelectMany(s => s.Exercises ?? []).Select(e => e.ExerciseId);

    // NFR-f05a-phase-buoi-tap-001: một truy vấn bài + một truy vấn danh mục
    public static async Task<PlanExerciseLibrary> LoadAsync(IExerciseRepository exercises, IExerciseCategoryRepository categories,
        Guid coachId, IEnumerable<Guid> exerciseIds, CancellationToken ct)
    {
        var visible = new Dictionary<Guid, (ExerciseSnapshot Snapshot, PlanDose Dose)>();
        var ids = exerciseIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
            return new PlanExerciseLibrary(visible);

        var shown = (await exercises.ListByIdsAsync(coachId, ids, ct)).Where(e => !e.IsHidden).ToList();
        if (shown.Count == 0)
            return new PlanExerciseLibrary(visible);

        // @BR-f05a-phase-buoi-tap-032: tên nhóm cơ/dụng cụ chụp lại lúc thêm (mục danh mục không xoá được nên luôn có)
        var names = (await categories.ListAsync(coachId, ct)).ToDictionary(c => c.Id, c => c.Name);
        foreach (var exercise in shown)
            visible[exercise.Id] = (
                new ExerciseSnapshot(exercise.Name, names[exercise.MuscleGroupId], names[exercise.EquipmentId], exercise.VideoUrl),
                PlanDose.FromLibrary(exercise.Dose));
        return new PlanExerciseLibrary(visible);
    }

    public ExerciseSnapshot? SnapshotFor(Guid exerciseId) =>
        _visible.TryGetValue(exerciseId, out var entry) ? entry.Snapshot : null;

    // @BR-f05a-phase-buoi-tap-034
    public PlanDose DefaultDoseFor(Guid exerciseId) =>
        _visible.TryGetValue(exerciseId, out var entry) ? entry.Dose : PlanDose.Default;
}
