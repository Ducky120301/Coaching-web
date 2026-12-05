using Coaching.Application.Common;
using Coaching.Application.Plans.Commands;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans;

/// <summary>
/// @ADR-f06b-phien-ban-giao-an-004 @ADR-f06a-phat-hanh-vong-doi-003: phần đầu chung của tạo / sửa / huỷ phiên bản, chạy TRONG transaction của lệnh:
/// nạp phase của coach (so rowversion) → Đang chạy → học viên chưa kết thúc coaching → khoá chương trình. Task 4 thêm: áp dụng bản chờ đã tới hạn.
/// </summary>
public sealed class PhaseVersionGate(IStudentRepository students, IPhaseRepository phases)
{
    public async Task<Result<Phase>> OpenAsync(Guid id, Guid coachId, byte[] version, CancellationToken ct)
    {
        // NFR-f06b-phien-ban-giao-an-003: phase của coach khác = không tồn tại; NFR-f06b-phien-ban-giao-an-002: rowversion lúc mở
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

        // NFR-f06b-phien-ban-giao-an-002: tuần tự hoá mọi thao tác phiên bản / vòng đời của một chương trình
        await phases.LockProgramAsync(phase.ProgramId, ct);
        return phase;
    }

    /// <summary>@BR-f06b-phien-ban-giao-an-003: thân phiên bản phải giữ đúng ngày bắt đầu và số tuần của phase.</summary>
    public static bool ChangesDates(Phase phase, SavePhaseCommand content) =>
        content.StartDate != phase.StartDate || content.Weeks != phase.Weeks;
}
