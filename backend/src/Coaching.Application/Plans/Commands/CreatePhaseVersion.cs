using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-005: thân POST/PUT …/versions — <see cref="Version"/> rowversion của phase lúc mở (bắt buộc); <see cref="Content"/> =
/// thân "Lưu phase" (phần null = giữ như bản xuất phát). Trường lạ (người tạo, thời điểm…) bị bỏ qua (@BR-f06b-phien-ban-giao-an-007).
/// </summary>
public sealed record PhaseVersionCommand(string? Version, DateOnly? EffectiveDate, string? Reason, SavePhaseCommand? Content);

/// <summary>
/// @BR-f06b-phien-ban-giao-an-001 @ADR-f06b-phien-ban-giao-an-005: tạo phiên bản cho phase Đang chạy — nội dung = thân lưu áp lên bản làm việc của
/// bản đang áp dụng; bất biến trong Phase.CreateVersion. Một transaction dưới khoá chương trình; bị từ chối ở bất kỳ bước nào → không ghi gì, không
/// dòng lịch sử (@BR-f06b-phien-ban-giao-an-020).
/// </summary>
public sealed class CreatePhaseVersionHandler(
    CurrentCoach currentCoach,
    PhaseVersionGate gate,
    PhaseContentWriter writer,
    IAuditLog audit,
    IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PhaseVersionCommand command, CancellationToken ct = default)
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
            // mọi bước nạp nằm TRONG delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var opened = await gate.OpenAsync(id, coach.Id, version, token);
                if (!opened.IsSuccess)
                    return opened.Error!;
                var phase = opened.Value;

                // @BR-f06b-phien-ban-giao-an-003
                if (PhaseVersionGate.ChangesDates(phase, content))
                    return PhaseErrors.VersionDatesFixed;

                // @ADR-f06b-phien-ban-giao-an-005 @BR-f06b-phien-ban-giao-an-001 @BR-f06b-phien-ban-giao-an-002: mọi quy tắc nội dung F05 áp lên bản làm việc
                var working = phase.CreateWorkingCopy();
                var written = await writer.ApplyAsync(working, content, coach.Id, token);
                if (!written.IsSuccess)
                    return written.Error!;

                // @BR-f06b-phien-ban-giao-an-027 (final review I2): nội dung phiên bản phải đủ điều kiện phát hành như phase Đã lên lịch — 400
                // phase.not_publishable nêu mọi buổi vi phạm (cùng dạng @BR-f06a-phat-hanh-vong-doi-031)
                if (working.PublishBlockers() is { Count: > 0 } blockers)
                    return PhaseErrors.NotPublishable(blockers);

                // @BR-f06b-phien-ban-giao-an-007: người tạo = coach đang đăng nhập, thời điểm = đồng hồ hệ thống (không lấy từ thân)
                var created = PhaseLifecycle.Attempt(() =>
                    phase.CreateVersion(working.CaptureContent(), effectiveDate, command.Reason, clock.Today, coach.UserId, clock.UtcNow));
                if (!created.IsSuccess)
                    return created.Error!;

                // @BR-f06b-phien-ban-giao-an-020: một dòng tạo (+ một dòng áp dụng khi hiệu lực hôm nay), lưu cùng unit of work
                PhaseAudit.RecordVersion(audit, PhaseAudit.VersionCreated, phase, created.Value);
                if (created.Value.Status == PhaseVersionStatus.Applied)
                    PhaseAudit.RecordVersion(audit, PhaseAudit.VersionApplied, phase, created.Value);

                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase, clock);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002: rowversion
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.VersionConflict; // NFR-f06b-phien-ban-giao-an-002: UX_PhaseVersions_* (lưới an toàn)
        }
        catch (ReferenceConstraintException e)
        {
            return PhaseWriteErrors.FromReferenceConstraint(e); // bài / thực phẩm bị xoá giữa lúc kiểm và lúc ghi (áp dụng hôm nay)
        }
    }
}
