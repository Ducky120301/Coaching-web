using Coaching.Application.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009 @ADR-f05a-phase-buoi-tap-007: chồng ngày là bất biến liên aggregate
/// (ADR-f05a-phase-buoi-tap-001) — kiểm ở handler khi tạo và khi lưu nháp.
/// </summary>
internal static class PhaseOverlap
{
    /// <summary>Lỗi phase.overlaps nếu <paramref name="phase"/> chung ngày với phase Đã lên lịch / Đang chạy cùng chương trình.</summary>
    public static async Task<Error?> FindAsync(IPhaseRepository phases, Phase phase, CancellationToken ct)
    {
        var published = await phases.ListPublishedInProgramAsync(phase.ProgramId, phase.Id, ct);
        var clash = published.FirstOrDefault(p => phase.OverlapsWith(p.StartDate, p.EndDate)); // đã theo ngày bắt đầu
        return clash is null ? null : PhaseErrors.Overlaps(clash.Name, clash.StartDate, clash.EndDate);
    }
}
