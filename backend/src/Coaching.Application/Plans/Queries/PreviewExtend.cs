using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012 @ADR-f10-chuyen-phase-003: GET …/extend-preview?weeks= — ngày kết thúc mới và đề xuất lùi; không ghi gì.
/// NFR-f10-chuyen-phase-001: phase của coach khác → 404.
/// </summary>
public sealed class PreviewExtendHandler(CurrentCoach currentCoach, IPhaseRepository phases, IClock clock)
{
    public async Task<Result<ShiftPreviewDto>> HandleAsync(Guid id, int? weeks, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (weeks is not { } count || count is < Phase.MinWeeks or > Phase.MaxWeeks)
            return PhaseErrors.ExtendWeeksInvalid;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        var newEnd = ExtendPhaseHandler.NewEnd(phase, count, clock.Today);
        if (!newEnd.IsSuccess)
            return newEnd.Error!;
        var programPhases = await phases.ListByStudentAsync(phase.StudentId, coach.Id, ct);
        return new ShiftPreviewDto(newEnd.Value,
            PhaseChangeViews.Shifts(ScheduleShift.Plan(programPhases, phase.Id, newEnd.Value), programPhases));
    }
}
