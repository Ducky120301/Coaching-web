using Coaching.Application.Exercises;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-033 @ADR-f05a-phase-buoi-tap-006 @ADR-f03-thu-vien-bai-tap-004: bài đang dùng = có ít nhất một dòng bài
/// trong phase bất kỳ (kể cả Nháp). Bài chỉ thuộc một coach nên không cần lọc thêm theo coach.
/// </summary>
public sealed class PhaseExerciseUsage(IPhaseRepository phases) : IExerciseUsage
{
    public Task<bool> IsUsedAsync(Guid exerciseId, CancellationToken ct = default) => phases.UsesExerciseAsync(exerciseId, ct);
}
