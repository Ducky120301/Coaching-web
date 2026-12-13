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
        var clash = FirstClash(phase, programPhases.Where(p => p.ProgramId == phase.ProgramId).ToList(), exceptIds ?? [], start);
        return clash is null ? null : PhaseErrors.Overlaps(clash.Name, clash.StartDate, clash.EndDate);
    }

    /// <summary>
    /// @ADR-f06a-phat-hanh-vong-doi-010 @BR-f06a-phat-hanh-vong-doi-026: như <see cref="FindAsync"/> nhưng so trên
    /// <paramref name="programPhases"/> đã nạp sau khoá (thấy thay đổi chưa lưu — phase vừa kết thúc không còn Running). Bỏ chính
    /// <paramref name="phase"/> và <paramref name="exceptIds"/>. <paramref name="start"/> != null → so khoảng thử
    /// [start, start + 7×Weeks − 1] (end: phase kế tiếp nếu bắt đầu hôm nay) thay cho khoảng hiện tại. Trả phase Đã lên lịch / Đang chạy đầu
    /// tiên (theo ngày bắt đầu) chung ngày, hoặc null.
    /// </summary>
    public static Phase? FirstClash(Phase phase, IReadOnlyList<Phase> programPhases, IReadOnlyCollection<Guid> exceptIds,
        DateOnly? start = null)
    {
        var from = start ?? phase.StartDate;
        // @ADR-f10-chuyen-phase-002: khoảng thử của phase chưa chạy (không có ngày dừng)
        var to = start is null ? phase.EndDate : PhaseTimeline.Of(from, phase.Weeks).EndDate;
        return programPhases
            .Where(p => p.Id != phase.Id && !exceptIds.Contains(p.Id)
                && (p.Status == PhaseStatus.Scheduled || p.Status.IsLive())) // @ADR-f10-chuyen-phase-001: phase Tạm dừng vẫn chiếm ngày
            .OrderBy(p => p.StartDate).ThenBy(p => p.Id)
            .FirstOrDefault(p => p.OverlapsWith(from, to)); // chồng ngày đối xứng
    }
}
