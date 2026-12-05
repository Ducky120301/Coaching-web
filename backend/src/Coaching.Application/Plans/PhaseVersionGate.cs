using Coaching.Application.Abstractions;
using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-004 @ADR-f06a-phat-hanh-vong-doi-003: phần đầu chung của tạo / sửa / huỷ phiên bản, chạy TRONG transaction của lệnh:
/// khoá chương trình (ProgramId đọc nhẹ) → nạp phase của coach (so rowversion) → Đang chạy → học viên chưa kết thúc coaching → áp dụng bản chờ đã tới hạn (@ADR-f06b-phien-ban-giao-an-003).
/// </summary>
public sealed class PhaseVersionGate(IStudentRepository students, IPhaseRepository phases, PhaseActivation activation, IClock clock,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<Phase>> OpenAsync(Guid id, Guid coachId, byte[] version, CancellationToken ct)
    {
        // NFR-f06b-phien-ban-giao-an-003: phase của coach khác = không tồn tại
        if (await phases.GetProgramIdAsync(id, coachId, ct) is not { } programId)
            return PhaseErrors.NotFound;

        // NFR-f06b-phien-ban-giao-an-002 (final review I1): khoá chương trình TRƯỚC khi nạp phase — hệ thống áp bản tới hạn (worker / đọc) chỉ đổi dòng
        // con, không tăng rowversion của Phases, nên phase nạp trước khoá có thể là đồ thị cũ → áp dụng lại bản đã Applied (lịch sử trùng / 409 giả)
        await phases.LockProgramAsync(programId, ct);

        // NFR-f06b-phien-ban-giao-an-002: rowversion lúc mở
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f06b-phien-ban-giao-an-004: kiểm trước học viên (như phát hành F06a)
        if (phase.Status != PhaseStatus.Running)
            return PhaseErrors.VersionNotRunning;

        // @BR-f06b-phien-ban-giao-an-005: đã kết thúc coaching → 409; tạm dừng vẫn chỉnh được
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f06b-phien-ban-giao-an-003: bản chờ đã tới hạn (worker / đọc chưa kịp) áp dụng TRƯỚC lệnh, Hệ thống ghi lịch sử — để kiểm bản chờ
        // (BR-012) và sửa / huỷ thấy bản đã Applied. Lưu ngay trong cùng transaction: EF không biết UX_PhaseVersions_PhaseId_Pending (chỉ ở
        // Liquibase) nên một lần lưu có thể chèn bản chờ mới trước khi đổi bản cũ sang Applied
        if (activation.ApplyDueVersion(phase, clock.Today) is not null)
            await unitOfWork.SaveChangesAsync(ct);
        return phase;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-003: thân phiên bản phải giữ đúng ngày bắt đầu và số tuần của phase.</summary>
    public static bool ChangesDates(Phase phase, SavePhaseCommand content) =>
        content.StartDate != phase.StartDate || content.Weeks != phase.Weeks;
}
