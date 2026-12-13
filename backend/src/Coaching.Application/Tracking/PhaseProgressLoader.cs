using Coaching.Domain.Plans;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Tracking;

/// <summary>
/// @ADR-f08-dashboard-tien-do-005 @ADR-f10-chuyen-phase-006: nạp dữ liệu theo dõi và tính tiến độ một phase — MỘT chỗ cho tab tiến độ (F08) và màn tổng kết
/// (F10) nên số liệu hai màn khớp nhau (@BR-f10-chuyen-phase-027). Phase chưa chạy: không đọc dữ liệu theo dõi.
/// </summary>
internal static class PhaseProgressLoader
{
    public static async Task<PhaseProgress> LoadAsync(ITrackingRepository tracking, Phase phase, DateOnly today, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tracking);
        ArgumentNullException.ThrowIfNull(phase);
        // @BR-f10-chuyen-phase-023: phase Tạm dừng vẫn có tiến độ (ngày dừng không có buổi dự kiến)
        if (phase.Status is not (PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended))
            return PhaseProgressCalculator.Calculate(phase, [], [], [], today);
        var lastDay = PlannedSchedule.LastDayOf(phase.Status, phase.TimelineOn(today), phase.EndedOn, today);
        var logs = await tracking.ListLogsAsync([phase.Id], ct);
        var moves = await tracking.ListMovesAsync([phase.Id], ct);
        var checkIns = await tracking.ListCheckInsAsync(phase.StudentId, phase.StartDate, lastDay, ct);
        return PhaseProgressCalculator.Calculate(phase, moves, logs, checkIns, today);
    }
}
