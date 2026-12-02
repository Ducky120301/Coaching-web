namespace Coaching.Application.Exercises;

/// <summary>
/// @ADR-f03-thu-vien-bai-tap-004: điểm cắm "bài đang được dùng trong giáo án". Cài đặt: Plans/PhaseExerciseUsage
/// (@ADR-f05a-phase-buoi-tap-006); luồng xoá không phải sửa.
/// </summary>
public interface IExerciseUsage
{
    Task<bool> IsUsedAsync(Guid exerciseId, CancellationToken ct = default);
}
