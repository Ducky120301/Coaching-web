using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-003: đề xuất lùi tính lại dưới khoá chương trình rồi so với danh sách coach đã xác nhận — khớp mới
/// được ghi; chưa xác nhận → phase.shift_confirmation_required, đã đổi → phase.shift_stale (cả hai kèm đề xuất mới trong extension "shifts").
/// </summary>
internal static class ShiftConfirmation
{
    public static Error? Verify(IReadOnlyList<PlannedShift> planned, IReadOnlyList<ConfirmedShiftDto>? confirmed, IReadOnlyList<Phase> programPhases)
    {
        ArgumentNullException.ThrowIfNull(planned);
        var sent = (confirmed ?? []).Where(s => s is not null).Select(s => (s.PhaseId, s.NewStart)).ToHashSet();
        var expected = planned.Select(s => (s.PhaseId, s.NewStart)).ToHashSet();
        if (sent.SetEquals(expected))
            return null;
        var proposal = PhaseChangeViews.Shifts(planned, programPhases);
        // @BR-f10-chuyen-phase-012 @BR-f10-chuyen-phase-024: chưa xác nhận → không thực hiện, trả đề xuất; NFR-f10-chuyen-phase-003: đề xuất đã cũ
        return sent.Count == 0 ? PhaseErrors.ShiftConfirmationRequired(proposal) : PhaseErrors.ShiftStale(proposal);
    }

    /// <summary>
    /// @ADR-f10-chuyen-phase-003 NFR-f10-chuyen-phase-002: lùi từ phase xa nhất về gần để không chồng ở bước trung gian; cùng unit of work với lệnh gọi.
    /// @BR-f10-chuyen-phase-030: mỗi phase bị lùi một dòng phase.shifted (ngày bắt đầu cũ → mới, người xác nhận = coach, thời điểm = IClock).
    /// </summary>
    public static void Apply(IAuditLog audit, IReadOnlyList<PlannedShift> shifts, IReadOnlyList<Phase> programPhases)
    {
        ArgumentNullException.ThrowIfNull(shifts);
        foreach (var shift in shifts.OrderByDescending(s => s.PreviousStart))
        {
            var phase = programPhases.Single(p => p.Id == shift.PhaseId);
            var previous = phase.ShiftStart(shift.NewStart);
            PhaseAudit.RecordChange(audit, PhaseAudit.Shifted, phase.Id,
                new PhaseChange(StartDate: shift.NewStart, PreviousStart: previous, NewStart: shift.NewStart));
        }
    }
}
