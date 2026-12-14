using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @BR-f10-chuyen-phase-010 @BR-f10-chuyen-phase-012 @ADR-f10-chuyen-phase-003: GET …/extend-preview?weeks= — ngày kết thúc mới và đề xuất lùi; không ghi gì.
/// NFR-f10-chuyen-phase-001: phase của coach khác → 404.
/// </summary>
public sealed class PreviewExtendHandler(CurrentCoach currentCoach, IPhaseRepository phases, IStudentRepository students, IClock clock)
{
    public async Task<Result<ShiftPreviewDto>> HandleAsync(Guid id, int? weeks, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (weeks is not { } count || count is < Phase.MinWeeks or > Phase.MaxWeeks)
            return PhaseErrors.ExtendWeeksInvalid;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        // @BR-f14-chinh-hanh-vi-nho-023 @ADR-f14-chinh-hanh-vi-nho-008: từ chối như lệnh gia hạn
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return PhaseErrors.NotFound;
        if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
            return ended;
        var newEnd = ExtendPhaseHandler.NewEnd(phase, count, clock.Today);
        if (!newEnd.IsSuccess)
            return newEnd.Error!;
        var programPhases = await phases.ListByStudentAsync(phase.StudentId, coach.Id, ct);
        return new ShiftPreviewDto(newEnd.Value,
            PhaseChangeViews.Shifts(ScheduleShift.Plan(programPhases, phase.Id, newEnd.Value), programPhases));
    }
}
