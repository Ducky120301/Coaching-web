namespace Coaching.Domain.Plans;

/// <summary>@ADR-f10-chuyen-phase-003: một phase Đã lên lịch bị lùi — ngày bắt đầu cũ → mới (số tuần giữ nguyên).</summary>
public sealed record PlannedShift(Guid PhaseId, DateOnly PreviousStart, DateOnly NewStart);

/// <summary>
/// @ADR-f10-chuyen-phase-003 @BR-f10-chuyen-phase-013: đề xuất lùi khi phase sống kéo dài tới <c>newEnd</c> — lần lượt theo ngày bắt đầu, phase Đã lên
/// lịch nào có ngày bắt đầu ≤ ngày kết thúc của phase đứng trước thì lùi tới ngày kế tiếp, giữ số tuần (dây chuyền). Không lưu: lệnh ghi tính lại dưới
/// khoá chương trình (NFR-f10-chuyen-phase-003).
/// </summary>
public static class ScheduleShift
{
    public static IReadOnlyList<PlannedShift> Plan(IReadOnlyList<Phase> programPhases, Guid livePhaseId, DateOnly newEnd)
    {
        ArgumentNullException.ThrowIfNull(programPhases);
        var live = programPhases.Single(p => p.Id == livePhaseId);
        var shifts = new List<PlannedShift>();
        var previousEnd = newEnd;
        // @BR-f10-chuyen-phase-012: phase Nháp không tính chồng; chỉ phase Đã lên lịch phía sau phase sống
        foreach (var phase in programPhases
                     .Where(p => p.Id != livePhaseId && p.Status == PhaseStatus.Scheduled && p.StartDate > live.StartDate)
                     .OrderBy(p => p.StartDate).ThenBy(p => p.Id))
        {
            if (phase.StartDate > previousEnd)
            {
                previousEnd = phase.EndDate;
                continue;
            }
            var newStart = previousEnd.AddDays(1);
            shifts.Add(new PlannedShift(phase.Id, phase.StartDate, newStart));
            previousEnd = PhaseTimeline.Of(newStart, phase.Weeks).EndDate;
        }
        return shifts;
    }
}
