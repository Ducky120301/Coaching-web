using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @BR-f10-chuyen-phase-019: thân POST …/resume — <see cref="ScheduleConfirmed"/> phải là true (coach đã xem lịch sau khi lùi — GET …/resume-preview);
/// lý do tuỳ chọn (@BR-f10-chuyen-phase-029).
/// </summary>
public sealed record ResumePhaseCommand(string? Version, bool? ScheduleConfirmed, string? Reason = null,
    IReadOnlyList<ConfirmedShiftDto>? Shifts = null); // @BR-f10-chuyen-phase-024: đề xuất lùi coach đã xác nhận (rỗng = chưa / không cần)

/// <summary>
/// @BR-f10-chuyen-phase-018 @BR-f10-chuyen-phase-020: tiếp tục phase Tạm dừng từ hôm nay — một transaction dưới khoá chương trình; bị từ chối thì không
/// đổi gì, không ghi lịch sử.
/// </summary>
public sealed class ResumePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, ResumePhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;
        // @BR-f10-chuyen-phase-019: kiểm trước khi khoá / đổi gì
        if (command.ScheduleConfirmed != true)
            return PhaseErrors.ResumeScheduleUnconfirmed;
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
                var (phase, student, programPhases) = loaded.Value;
                if (LivePhaseLoader.RejectEndedCoaching(student) is { } ended)
                    return ended;
                // @BR-f10-chuyen-phase-018: ngày tiếp tục = hôm nay theo giờ Việt Nam (IClock)
                var today = clock.Today;
                // @BR-f10-chuyen-phase-024 NFR-f10-chuyen-phase-003 @ADR-f10-chuyen-phase-003: đề xuất lùi tính lại dưới khoá từ ngày kết thúc mới
                var plan = PhaseLifecycle.Attempt(() => phase.PlanResume(today));
                if (!plan.IsSuccess)
                    return plan.Error!;
                var shifts = ScheduleShift.Plan(programPhases, phase.Id, plan.Value.NewEndDate);
                if (ShiftConfirmation.Verify(shifts, command.Shifts, programPhases) is { } unconfirmed)
                    return unconfirmed;
                var resumed = PhaseLifecycle.Attempt(() => phase.Resume(today));
                if (!resumed.IsSuccess)
                    return resumed.Error!;
                // @BR-f10-chuyen-phase-013 @BR-f10-chuyen-phase-030: lùi các phase đã xác nhận (xa → gần), mỗi phase một dòng lịch sử
                ShiftConfirmation.Apply(audit, shifts, programPhases);
                // @ADR-f10-chuyen-phase-008: bản chờ (đã lùi) tới hạn hôm nay → áp dụng ngay, Hệ thống ghi lịch sử phiên bản
                activation.ApplyDueVersion(phase, today);
                // @BR-f10-chuyen-phase-029: một dòng "Tạm dừng → Đang chạy", số ngày dừng, ngày kết thúc dự kiến trước / sau
                PhaseAudit.RecordChange(audit, PhaseAudit.Resumed, phase.Id,
                    new PhaseChange(PhaseStatus.Paused, PhaseStatus.Running, phase.StartDate, reason,
                        PreviousEnd: resumed.Value.PreviousEnd, NewEnd: resumed.Value.NewEnd, PausedDays: resumed.Value.PausedDays));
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
