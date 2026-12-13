using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>Thân POST …/versions/{versionId}/cancel — rowversion của phase lúc mở (bắt buộc — NFR-f06b-phien-ban-giao-an-002).</summary>
public sealed record CancelPhaseVersionCommand(string? Version);

/// <summary>@BR-f06b-phien-ban-giao-an-014 @BR-f06b-phien-ban-giao-an-015: huỷ bản chờ (một transaction dưới khoá chương trình; một dòng lịch sử).</summary>
public sealed class CancelPhaseVersionHandler(
    CurrentCoach currentCoach,
    PhaseVersionGate gate,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, Guid versionId, CancelPhaseVersionCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var opened = await gate.OpenAsync(id, coach.Id, version, token);
                if (!opened.IsSuccess)
                    return opened.Error!;
                var phase = opened.Value;
                if (phase.Versions.All(v => v.Id != versionId))
                    return PhaseErrors.VersionNotFound;

                var cancelled = PhaseLifecycle.Attempt(() => phase.CancelPendingVersion(versionId, clock.Today, clock.UtcNow));
                if (!cancelled.IsSuccess)
                    return cancelled.Error!;

                PhaseAudit.RecordVersion(audit, PhaseAudit.VersionCancelled, phase, cancelled.Value); // @BR-f06b-phien-ban-giao-an-020
                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase, clock);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.VersionConflict;
        }
    }
}
