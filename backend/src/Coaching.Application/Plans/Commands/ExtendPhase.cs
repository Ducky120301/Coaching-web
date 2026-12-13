using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Common;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-012: thân POST …/extend — số tuần (1–52), lý do tuỳ chọn, đề xuất lùi coach đã xác nhận (GET
/// …/extend-preview; rỗng = chưa / không cần).
/// </summary>
public sealed record ExtendPhaseCommand(string? Version, int? Weeks, string? Reason = null, IReadOnlyList<ConfirmedShiftDto>? Shifts = null);

/// <summary>
/// @BR-f10-chuyen-phase-008 … 012 NFR-f10-chuyen-phase-002: gia hạn phase Đang chạy — một transaction dưới khoá chương trình: kiểm, tính lại đề xuất
/// lùi, so với xác nhận, lùi các phase Đã lên lịch (xa → gần), gia hạn, ghi lịch sử, lưu một lần. Bị từ chối → không đổi gì, không lịch sử.
/// </summary>
public sealed class ExtendPhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    IClock clock,
    PhaseActivation activation)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, ExtendPhaseCommand command, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;
        // @BR-f10-chuyen-phase-009: kiểm trước khi khoá
        if (command.Weeks is not { } weeks || weeks is < Phase.MinWeeks or > Phase.MaxWeeks)
            return PhaseErrors.ExtendWeeksInvalid;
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
                var today = clock.Today; // @BR-f10-chuyen-phase-011: "hôm nay" theo giờ Việt Nam
                // @ADR-f06b-phien-ban-giao-an-003: bản chờ đã tới hạn áp dụng trước lệnh (chỉ phase Đang chạy)
                activation.ApplyDueVersion(phase, today);
                var newEnd = NewEnd(phase, weeks, today);
                if (!newEnd.IsSuccess)
                    return newEnd.Error!;
                // @BR-f10-chuyen-phase-012 NFR-f10-chuyen-phase-003: đề xuất tính lại dưới khoá, phải khớp xác nhận của coach
                var shifts = ScheduleShift.Plan(programPhases, phase.Id, newEnd.Value);
                if (ShiftConfirmation.Verify(shifts, command.Shifts, programPhases) is { } unconfirmed)
                    return unconfirmed;
                ShiftConfirmation.Apply(audit, shifts, programPhases);
                var extension = phase.Extend(weeks, today);
                // @BR-f10-chuyen-phase-029: số tuần, ngày kết thúc dự kiến trước → sau, lý do
                PhaseAudit.RecordChange(audit, PhaseAudit.Extended, phase.Id,
                    new PhaseChange(StartDate: phase.StartDate, Reason: reason, WeeksAdded: extension.WeeksAdded,
                        PreviousEnd: extension.PreviousEnd, NewEnd: extension.NewEnd));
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
            return PhaseErrors.Conflict;
        }
    }

    /// <summary>@BR-f10-chuyen-phase-008 → 409; @BR-f10-chuyen-phase-009 @BR-f10-chuyen-phase-011 → 400 (mã Domain).</summary>
    internal static Result<DateOnly> NewEnd(Phase phase, int weeks, DateOnly today)
    {
        try
        {
            return PhaseLifecycle.Attempt(() => phase.ExtendedEnd(weeks, today));
        }
        catch (DomainException e)
        {
            return new Error(e.Code, e.Message);
        }
    }
}
