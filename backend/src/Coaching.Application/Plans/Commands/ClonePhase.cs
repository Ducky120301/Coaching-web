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

/// <summary>
/// @ADR-f05c-nhan-ban-phase-003 @ADR-f05c-nhan-ban-phase-006: chép nội dung đã lưu gần nhất của nguồn (so Version) thành phase Nháp
/// mới trong một lần ghi; vi phạm khoá ngoại lúc ghi → lỗi nghiệp vụ, không ghi gì.
/// </summary>
public sealed class ClonePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IProgramRepository programs,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    // @ADR-f05c-nhan-ban-phase-003: cùng thứ tự kiểm với CreatePhaseHandler, thêm bước nạp nguồn; một SaveChanges
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid studentId, ClonePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05c-nhan-ban-phase-005: học viên đích phải là học viên của coach — của coach khác coi như không tồn tại
        // (NFR-f05c-nhan-ban-phase-003)
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // NFR-f05c-nhan-ban-phase-003: phase nguồn của coach khác coi như không tồn tại; nguồn ở mọi trạng thái (BR-f05c-nhan-ban-phase-009)
        if (command.SourcePhaseId is not { } sourceId || await phases.GetAsync(sourceId, coach.Id, ct) is not { } loaded)
            return PhaseErrors.NotFound;

        // @BR-f05c-nhan-ban-phase-006: học viên đích đang coaching hoặc tạm dừng; đã kết thúc → 409 — kiểm trước khi so Version
        // nguồn, để nguồn đang được lưu ở nơi khác không che mất lỗi này bằng phase.version_conflict
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f05c-nhan-ban-phase-026 @ADR-f05c-nhan-ban-phase-006: nội dung đã lưu gần nhất tại thời điểm nhân bản
        var latest = await LatestSavedAsync(loaded, coach.Id, ct);
        if (!latest.IsSuccess)
            return latest.Error!;
        var source = latest.Value;

        // @BR-f05c-nhan-ban-phase-009: bản thuộc chương trình của học viên đích — tạo ngầm nếu chưa có (như CreatePhaseHandler)
        var program = await programs.FindByStudentAsync(student.Id, coach.Id, ct);
        if (program is null)
        {
            program = Program.Create(coach.Id, student.Id);
            programs.Add(program);
        }

        // @BR-f05c-nhan-ban-phase-007 @BR-f05c-nhan-ban-phase-008: đúng một phase mới cho đúng một học viên đích (được là chủ nguồn)
        // @BR-f05c-nhan-ban-phase-010 → 400 phase.start_required (DomainException, chưa SaveChanges nên không ghi gì)
        // @BR-f06b-phien-ban-giao-an-025: nguồn có phiên bản → nội dung bản mới nhất chưa huỷ (kể cả bản chờ); bản nhân bản không mang phiên bản nào
        // (CloneTo trên bản làm việc — Phase.CreateWorkingCopy không chép phiên bản); nguồn chưa có phiên bản → LatestContent = nội dung hiện tại
        var clone = source.CreateWorkingCopy(source.LatestContent()).CloneTo(program.Id, coach.Id, student.Id, command.StartDate);

        // @BR-f05c-nhan-ban-phase-012 @BR-f05c-nhan-ban-phase-013: không chồng phase Đã lên lịch / Đang chạy của chương trình đích;
        // phase Nháp thì được — dùng đúng PhaseOverlap của F05a (Tạm dừng chốt ở F06, OQ-05)
        if (await PhaseOverlap.FindAsync(phases, clone, ct) is { } overlap)
            return overlap;

        // @ADR-f05c-nhan-ban-phase-008: ghi vào bảng sẵn có (Programs, Phases, PhaseSessions, …) — không có changeset mới,
        // không lưu nguồn gốc bản nhân bản
        phases.Add(clone);
        try
        {
            // NFR-f05c-nhan-ban-phase-004: một SaveChanges (một transaction) — lỗi thì không còn dòng Programs / Phases mới
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ReferenceConstraintException e)
        {
            return PhaseWriteErrors.FromReferenceConstraint(e); // @ADR-f05c-nhan-ban-phase-006
        }

        return PhaseDetailDto.From(clone, clock);
    }

    /// <summary>
    /// @ADR-f05c-nhan-ban-phase-006 @BR-f05c-nhan-ban-phase-026: Version đang lưu (đọc một cột) bằng Version của nguồn vừa nạp → nguồn là
    /// bản đã lưu gần nhất (các truy vấn split không lẫn lần lưu khác). Khác → nạp lại một lần rồi so lại; vẫn khác → 409
    /// phase.version_conflict. Không còn Version (nguồn vừa bị xoá) → 404 phase.not_found.
    /// </summary>
    private async Task<Result<Phase>> LatestSavedAsync(Phase loaded, Guid coachId, CancellationToken ct)
    {
        var current = loaded;
        for (var attempt = 1; ; attempt++)
        {
            if (await phases.GetVersionAsync(current.Id, coachId, ct) is not { } saved)
                return PhaseErrors.NotFound;
            if (saved.AsSpan().SequenceEqual(current.Version))
                return current;
            if (attempt == 2)
                return PhaseErrors.VersionConflict;
            if (await phases.GetAsync(current.Id, coachId, ct) is not { } reloaded)
                return PhaseErrors.NotFound;
            current = reloaded;
        }
    }
}
