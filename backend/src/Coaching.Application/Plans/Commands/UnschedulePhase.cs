using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>@ADR-f06a-phat-hanh-vong-doi-011: thu hồi phase Đã lên lịch — chỉ cần version lúc mở.</summary>
public sealed record UnschedulePhaseCommand(string? Version);

/// <summary>
/// @BR-f06a-phat-hanh-vong-doi-028 @ADR-f06a-phat-hanh-vong-doi-003 @ADR-f06a-phat-hanh-vong-doi-007 @ADR-f06a-phat-hanh-vong-doi-009:
/// thu hồi phase Đã lên lịch về Nháp trong một transaction có khoá chương trình; ghi lịch sử phase.unscheduled.
/// </summary>
public sealed class UnschedulePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, UnschedulePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @ADR-f06a-phat-hanh-vong-doi-011: version bắt buộc như PUT
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // Nạp trong delegate: execution strategy có thể chạy lại sau ChangeTracker.Clear()
        return await unitOfWork.ExecuteInTransactionAsync(innerCt => UnscheduleAsync(id, coach.Id, version, innerCt), ct);
    }

    private async Task<Result<PhaseDetailDto>> UnscheduleAsync(Guid id, Guid coachId, byte[] version, CancellationToken ct)
    {
        // NFR-f06a-phat-hanh-vong-doi-005: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @ADR-f06a-phat-hanh-vong-doi-003: mọi lệnh đổi trạng thái tuần tự hoá theo chương trình
        await phases.LockProgramAsync(phase.ProgramId, ct);

        // @BR-f06a-phat-hanh-vong-doi-028: chỉ Đã lên lịch → 409 phase.unschedule_not_scheduled
        var transition = PhaseLifecycle.Try(phase.Unschedule);
        if (!transition.IsSuccess)
            return transition.Error!;

        // @ADR-f06a-phat-hanh-vong-doi-009: học viên đã kết thúc coaching → không thu hồi (giữ quy tắc F05a); chưa SaveChanges nên
        // trạng thái đổi trong bộ nhớ không được ghi, transaction rollback
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f06a-phat-hanh-vong-doi-007: Đã lên lịch → Nháp, coach, ngày bắt đầu giữ nguyên
        PhaseAudit.Record(audit, PhaseAudit.Unscheduled, phase, transition.Value);

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict;
        }

        return PhaseDetailDto.From(phase, clock);
    }
}
