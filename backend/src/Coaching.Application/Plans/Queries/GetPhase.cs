using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

public sealed class GetPhaseHandler(CurrentCoach currentCoach, IPhaseRepository phases)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;

        return PhaseDetailDto.From(phase);
    }
}
