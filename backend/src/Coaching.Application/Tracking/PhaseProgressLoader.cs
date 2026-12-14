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

    /// <summary>
    /// NFR-f13-tien-do-hoc-vien-004: như <see cref="LoadAsync"/> cho nhiều phase của MỘT học viên — nhật ký, lần dời, check-in nạp gộp (ba truy vấn cho mọi
    /// phase). Calculator lọc nhật ký / lần dời theo phase và check-in theo khoảng ngày của từng tuần nên kết quả trùng từng lần <see cref="LoadAsync"/>.
    /// </summary>
    public static async Task<IReadOnlyList<PhaseProgress>> LoadManyAsync(ITrackingRepository tracking, IReadOnlyList<Phase> phases, DateOnly today,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tracking);
        ArgumentNullException.ThrowIfNull(phases);
        var live = phases.Where(IsTracked).ToList();
        if (live.Select(p => p.StudentId).Distinct().Count() > 1)
            throw new ArgumentException("Các phase phải cùng một học viên.", nameof(phases));
        if (live.Count == 0)
            return phases.Select(p => PhaseProgressCalculator.Calculate(p, [], [], [], today)).ToList();

        var ids = live.Select(p => p.Id).ToList();
        var logs = await tracking.ListLogsAsync(ids, ct);
        var moves = await tracking.ListMovesAsync(ids, ct);
        var from = live.Min(p => p.StartDate);
        var to = live.Max(p => PlannedSchedule.LastDayOf(p.Status, p.TimelineOn(today), p.EndedOn, today));
        var checkIns = await tracking.ListCheckInsAsync(live[0].StudentId, from, to, ct);
        return phases
            .Select(p => IsTracked(p)
                ? PhaseProgressCalculator.Calculate(p, moves, logs, checkIns, today)
                : PhaseProgressCalculator.Calculate(p, [], [], [], today))
            .ToList();
    }

    /// <summary>Số tuần đã bắt đầu của phase — chỉ phụ thuộc trạng thái, khoảng dừng và ngày kết thúc, không cần dữ liệu theo dõi hay nội dung giáo án.</summary>
    public static int WeekCount(Phase phase, DateOnly today) => PhaseProgressCalculator.Calculate(phase, [], [], [], today).Weeks.Count;

    private static bool IsTracked(Phase phase) => phase.Status is PhaseStatus.Running or PhaseStatus.Paused or PhaseStatus.Ended;
}
