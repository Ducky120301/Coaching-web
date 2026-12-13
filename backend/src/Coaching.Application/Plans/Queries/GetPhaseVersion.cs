using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Coaches;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>@ADR-f06b-phien-ban-giao-an-001: một phiên bản + nội dung bản chụp (editor nạp bản chờ — ADR-f06b-phien-ban-giao-an-007).</summary>
public sealed class GetPhaseVersionHandler(CurrentCoach currentCoach, ICoachRepository coaches, IPhaseRepository phases,
    PhaseActivation activation, IClock clock)
{
    public async Task<Result<PhaseVersionDetailDto>> HandleAsync(Guid id, Guid versionId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (phase.Versions.FirstOrDefault(v => v.Id == versionId) is not { } version)
            return PhaseErrors.VersionNotFound;

        var names = await PhaseVersionActors.ResolveAsync(phase, coach, coaches, ct);
        return new PhaseVersionDetailDto(PhaseVersionDto.From(version, phase.CurrentVersion, names, clock.ToVietnamTime),
            PhaseVersionViews.FromContent(phase, version.Content, clock));
    }
}
