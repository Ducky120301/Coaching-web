using Coaching.Application.Common;

namespace Coaching.Application.Plans;

/// <summary>
/// Lỗi của soạn phase (mã + câu chữ theo bảng API Contracts của tech-design F05a). Học viên không có / của coach khác dùng
/// <see cref="Students.StudentErrors.NotFound"/> (student.not_found).
/// </summary>
public static class PhaseErrors
{
    public static readonly Error NotFound =
        new("phase.not_found", "Không tìm thấy phase.", ErrorKind.NotFound);

    // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007
    public static readonly Error StudentEnded =
        new("phase.student_ended", "Học viên đã kết thúc coaching.", ErrorKind.Conflict);
}
