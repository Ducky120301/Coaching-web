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

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-003 @ADR-f06a-phat-hanh-vong-doi-010: như <see cref="FindAsync"/> nhưng so trên danh sách phase của chương
    /// trình đã nạp SAU khoá (thấy cả thay đổi chưa lưu): bỏ chính <paramref name="phase"/> và các Id trong <paramref name="exceptIds"/>; chỉ
    /// phase Đã lên lịch / Đang chạy; theo ngày bắt đầu rồi Id. <paramref name="start"/> != null → so khoảng thử [start, start + 7×Weeks − 1]
    /// thay cho khoảng hiện tại (publish kiểm chồng ngày TRƯỚC Phase.Publish khi xét BR-f06a-phat-hanh-vong-doi-013).
    /// </summary>
    public static Error? Find(Phase phase, IReadOnlyList<Phase> programPhases, IReadOnlyCollection<Guid>? exceptIds = null,
        DateOnly? start = null)
    {
        ArgumentNullException.ThrowIfNull(phase);
        ArgumentNullException.ThrowIfNull(programPhases);
        var from = start ?? phase.StartDate;
        var to = start is null ? phase.EndDate : PhaseCalendar.EndDate(from, phase.Weeks);
        var clash = programPhases
            .Where(p => p.Id != phase.Id
                && p.ProgramId == phase.ProgramId
                && (exceptIds is null || !exceptIds.Contains(p.Id))
                && (p.Status == PhaseStatus.Scheduled || p.Status == PhaseStatus.Running))
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .FirstOrDefault(p => p.OverlapsWith(from, to)); // chồng ngày đối xứng
        return clash is null ? null : PhaseErrors.Overlaps(clash.Name, clash.StartDate, clash.EndDate);
    }
}
