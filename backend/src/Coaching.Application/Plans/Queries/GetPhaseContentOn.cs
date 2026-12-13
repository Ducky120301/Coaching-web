using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @BR-f06b-phien-ban-giao-an-017 @BR-f06b-phien-ban-giao-an-023 NFR-f06b-phien-ban-giao-an-001: nội dung phase tại ngày <c>date</c> — phiên bản áp dụng
/// lấy từ nguồn duy nhất Phase.VersionOn (F11/F12 dùng lại). Phase chưa từng chạy (hoặc chạy từ trước F06b — OQ-T3): nội dung hiện tại, không số bản.
/// </summary>
public sealed class GetPhaseContentOnHandler(CurrentCoach currentCoach, IPhaseRepository phases, PhaseActivation activation, IClock clock)
{
    public async Task<Result<PhaseContentOnDto>> HandleAsync(Guid id, DateOnly? date, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (date is not { } day)
            return PhaseErrors.DateRequired;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;
        if (await activation.CatchUpAsync(loaded, token => phases.GetAsync(id, coach.Id, token), ct) is not { } phase)
            return PhaseErrors.NotFound;

        if (phase.Versions.Count == 0)
            return new PhaseContentOnDto(day, null,
                (phase.Status.IsLive() || phase.Status == PhaseStatus.Ended) && day < phase.StartDate ? null : PhaseDetailDto.From(phase, clock));

        return phase.VersionOn(day) is { } version
            ? new PhaseContentOnDto(day, version.Number, PhaseVersionViews.FromContent(phase, version.Content, clock))
            : new PhaseContentOnDto(day, null, null);
    }
}
