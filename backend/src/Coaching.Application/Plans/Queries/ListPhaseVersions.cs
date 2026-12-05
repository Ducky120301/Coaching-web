using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>@BR-f06b-phien-ban-giao-an-021 @BR-f06b-phien-ban-giao-an-022: các phiên bản của phase, mới → cũ (NFR-f06b-phien-ban-giao-an-003: lọc coach).</summary>
public sealed class ListPhaseVersionsHandler(CurrentCoach currentCoach, ICoachRepository coaches, IPhaseRepository phases,
    PhaseActivation activation, IClock clock)
{
    public async Task<Result<IReadOnlyList<PhaseVersionDto>>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;

        var names = await PhaseVersionActors.ResolveAsync(phase, coach, coaches, ct);
        return Result<IReadOnlyList<PhaseVersionDto>>.Success(PhaseVersionDto.ListFrom(phase, names, clock.ToVietnamTime));
    }
}
