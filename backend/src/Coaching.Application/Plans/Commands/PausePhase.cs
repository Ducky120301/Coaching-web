using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;
using Coaching.Domain.Tracking;

namespace Coaching.Application.Plans.Commands;

/// <summary>@ADR-f10-chuyen-phase-001: thân POST …/pause — version (rowversion lúc mở) + lý do tuỳ chọn (@BR-f10-chuyen-phase-029).</summary>
public sealed record PausePhaseCommand(string? Version, string? Reason = null);

/// <summary>
/// @BR-f10-chuyen-phase-014 @BR-f10-chuyen-phase-015: tạm dừng phase Đang chạy từ hôm nay (giờ VN) — một transaction dưới khoá chương trình;
/// bị từ chối thì không đổi gì, không ghi lịch sử (@BR-f10-chuyen-phase-029).
/// </summary>
public sealed class PausePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    PhaseActivation activation,
    ISessionMoveRepository sessionMoves)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, PausePhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;
        var reason = PhaseChangeReason.Trim(command.Reason);
        if (reason is { Length: > PhaseChangeReason.MaxLength })
            return PhaseErrors.ReasonTooLong;

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync<PhaseDetailDto>(async token =>
            {
                var loaded = await LivePhaseLoader.LoadAsync(phases, students, coach.Id, id, version, token);
                if (!loaded.IsSuccess)
                    return loaded.Error!;
                var (phase, student, _) = loaded.Value;
                if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
                    return ended;
                // @BR-f10-chuyen-phase-015: ngày tạm dừng = hôm nay theo giờ Việt Nam (IClock)
                var today = clock.Today;
                // @ADR-f10-chuyen-phase-008: bản chờ đã tới hạn áp dụng trước khi dừng (trong lúc dừng không áp dụng bản nào)
                activation.ApplyDueVersion(phase, today);
                var paused = PhaseLifecycle.Try(() => phase.Pause(today));
                if (!paused.IsSuccess)
                    return paused.Error!;
                // @BR-f11-hom-nay-lich-dinh-duong-021 @ADR-f11-hom-nay-lich-dinh-duong-006: tạm dừng làm lùi "ngày theo lịch gốc" — huỷ lần dời có ngày gốc
                // hoặc ngày mới từ ngày tạm dừng (cùng transaction: lệnh bị từ chối về sau thì rollback)
                await sessionMoves.RemoveFromAsync(phase.Id, today, token);
                // @BR-f10-chuyen-phase-029 @ADR-f10-chuyen-phase-005: một dòng lịch sử kèm ngày kết thúc dự kiến sau thao tác
                PhaseAudit.RecordChange(audit, PhaseAudit.Paused, phase.Id,
                    new PhaseChange(PhaseStatus.Running, PhaseStatus.Paused, phase.StartDate, reason, NewEnd: phase.EndDate));
                await unitOfWork.SaveChangesAsync(token);
                return PhaseDetailDto.From(phase, clock);
            }, ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }
        catch (UniqueConstraintException)
        {
            return PhaseErrors.Conflict; // NFR-f10-chuyen-phase-002: UX_Phases_ProgramId_Live
        }
    }
}
