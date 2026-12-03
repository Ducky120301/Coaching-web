using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f05c-nhan-ban-phase-003: nhân bản phase <see cref="SourcePhaseId"/> (phase bất kỳ của coach) thành phase Nháp mới cho
/// học viên ở route. Coach chỉ nhập <see cref="StartDate"/>; null = chưa nhập (Domain báo phase.start_required).
/// </summary>
public sealed record ClonePhaseCommand(Guid? SourcePhaseId, DateOnly? StartDate);

public sealed class ClonePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IProgramRepository programs,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork)
{
    // @ADR-f05c-nhan-ban-phase-003: cùng thứ tự kiểm với CreatePhaseHandler, thêm bước nạp nguồn; một SaveChanges
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid studentId, ClonePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05c-nhan-ban-phase-005: học viên đích phải là học viên của coach — của coach khác coi như không tồn tại
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // NFR-f05c-nhan-ban-phase-003: phase nguồn của coach khác coi như không tồn tại; nguồn ở mọi trạng thái (BR-f05c-nhan-ban-phase-009)
        if (command.SourcePhaseId is not { } sourceId || await phases.GetAsync(sourceId, coach.Id, ct) is not { } source)
            return PhaseErrors.NotFound;

        // @BR-f05c-nhan-ban-phase-006: học viên đích đang coaching hoặc tạm dừng; đã kết thúc → 409
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f05c-nhan-ban-phase-009: bản thuộc chương trình của học viên đích — tạo ngầm nếu chưa có (như CreatePhaseHandler)
        var program = await programs.FindByStudentAsync(student.Id, coach.Id, ct);
        if (program is null)
        {
            program = Program.Create(coach.Id, student.Id);
            programs.Add(program);
        }

        // @BR-f05c-nhan-ban-phase-007 @BR-f05c-nhan-ban-phase-008: đúng một phase mới cho đúng một học viên đích (được là chủ nguồn)
        // @BR-f05c-nhan-ban-phase-010 → 400 phase.start_required (DomainException, chưa Add gì vào UoW nên không ghi gì)
        var clone = source.CloneTo(program.Id, coach.Id, student.Id, command.StartDate);

        // @BR-f05c-nhan-ban-phase-012 @BR-f05c-nhan-ban-phase-013: không chồng phase Đã lên lịch / Đang chạy của chương trình đích;
        // phase Nháp thì được — dùng đúng PhaseOverlap của F05a (Tạm dừng chốt ở F06, OQ-05)
        if (await PhaseOverlap.FindAsync(phases, clone, ct) is { } overlap)
            return overlap;

        // @ADR-f05c-nhan-ban-phase-008: ghi vào bảng sẵn có (Programs, Phases, PhaseSessions, …) — không có changeset mới,
        // không lưu nguồn gốc bản nhân bản
        phases.Add(clone);
        await unitOfWork.SaveChangesAsync(ct);

        return PhaseDetailDto.From(clone);
    }
}
