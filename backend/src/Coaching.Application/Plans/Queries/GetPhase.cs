using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

public sealed class GetPhaseHandler(CurrentCoach currentCoach, IPhaseRepository phases, PhaseActivation activation, IClock clock)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;

        // @BR-f06a-phat-hanh-vong-doi-015 @ADR-f06a-phat-hanh-vong-doi-005: tới hẹn → tính lại tự chuyển cho cả chương trình rồi nạp lại
        // (GetAsync bỏ theo dõi bản cũ — ADR-f05c-nhan-ban-phase-006)
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;

        return PhaseDetailDto.From(phase, clock);
    }
}
