using Coaching.Domain.Plans;

namespace Coaching.Application.Plans;

/// <summary>@ADR-f10-chuyen-phase-003: Domain → DTO của đề xuất lùi (kèm tên phase để coach đọc).</summary>
internal static class PhaseChangeViews
{
    public static IReadOnlyList<ShiftItemDto> Shifts(IReadOnlyList<PlannedShift> shifts, IReadOnlyList<Phase> programPhases) =>
        shifts.Select(s => new ShiftItemDto(s.PhaseId, programPhases.Single(p => p.Id == s.PhaseId).Name, s.PreviousStart, s.NewStart)).ToList();
}
