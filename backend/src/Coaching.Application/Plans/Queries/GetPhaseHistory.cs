using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-007 @BR-f06a-phat-hanh-vong-doi-034: lịch sử đổi trạng thái của phase (F10 mới có màn xem).</summary>
public sealed class GetPhaseHistoryHandler(CurrentCoach currentCoach, IPhaseRepository phases, IPhaseHistoryReader history)
{
    public async Task<Result<IReadOnlyList<PhaseHistoryItemDto>>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại — kiểm bằng một cột (không nạp cả phase)
        if (await phases.GetVersionAsync(id, coach.Id, ct) is null)
            return PhaseErrors.NotFound;

        return Result<IReadOnlyList<PhaseHistoryItemDto>>.Success(await history.ListAsync(id, ct));
    }
}
