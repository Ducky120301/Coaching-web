using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @BR-f06b-phien-ban-giao-an-013 @ADR-f06b-phien-ban-giao-an-005: sửa bản chờ — nội dung = thân lưu áp lên bản làm việc của chính bản chờ (editor nạp
/// GET …/versions/{versionId}); bất biến trong Phase.UpdatePendingVersion. Một transaction dưới khoá chương trình; bị từ chối → không ghi gì.
/// </summary>
public sealed class UpdatePhaseVersionHandler(
    CurrentCoach currentCoach,
    PhaseVersionGate gate,
    PhaseContentWriter writer,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, Guid versionId, PhaseVersionCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired; // NFR-f06b-phien-ban-giao-an-002
        if (command.EffectiveDate is not { } effectiveDate)
            return PhaseErrors.VersionEffectiveRequired;
        if (command.Content is not { } content)
            return PhaseErrors.VersionContentRequired;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var opened = await gate.OpenAsync(id, coach.Id, version, token);
                if (!opened.IsSuccess)
                    return opened.Error!;
                var phase = opened.Value;
                if (phase.Versions.FirstOrDefault(v => v.Id == versionId) is not { } target)
                    return PhaseErrors.VersionNotFound;
                if (PhaseVersionGate.ChangesDates(phase, content))
                    return PhaseErrors.VersionDatesFixed; // @BR-f06b-phien-ban-giao-an-003

                var working = phase.CreateWorkingCopy(target.Content);
                var written = await writer.ApplyAsync(working, content, coach.Id, token);
                if (!written.IsSuccess)
                    return written.Error!;

                // @BR-f06b-phien-ban-giao-an-027 (final review I2): nội dung phiên bản phải đủ điều kiện phát hành như phase Đã lên lịch — 400
                // phase.not_publishable nêu mọi buổi vi phạm (cùng dạng @BR-f06a-phat-hanh-vong-doi-031)
                if (working.PublishBlockers() is { Count: > 0 } blockers)
                    return PhaseErrors.NotPublishable(blockers);

                // @BR-f06b-phien-ban-giao-an-013 @BR-f06b-phien-ban-giao-an-015 @BR-f06b-phien-ban-giao-an-026 (409 phase.version_locked qua Attempt)
                var updated = PhaseLifecycle.Attempt(() =>
                    phase.UpdatePendingVersion(versionId, working.CaptureContent(), effectiveDate, command.Reason, clock.Today, clock.UtcNow));
                if (!updated.IsSuccess)
                    return updated.Error!;

                // @BR-f06b-phien-ban-giao-an-020
                PhaseAudit.RecordVersion(audit, PhaseAudit.VersionUpdated, phase, updated.Value);
                if (updated.Value.Status == PhaseVersionStatus.Applied)
                    PhaseAudit.RecordVersion(audit, PhaseAudit.VersionApplied, phase, updated.Value);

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
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002
        }
        catch (ReferenceConstraintException e)
        {
            return PhaseWriteErrors.FromReferenceConstraint(e);
        }
    }
}
