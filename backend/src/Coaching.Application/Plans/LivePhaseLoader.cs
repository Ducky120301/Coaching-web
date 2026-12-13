using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans;

/// <summary>@BR-f10-chuyen-phase-029: lý do tuỳ chọn của tạm dừng / tiếp tục / gia hạn — trim, chỉ khoảng trắng → null, tối đa 500 ký tự.</summary>
internal static class PhaseChangeReason
{
    public const int MaxLength = 500;

    public static string? Trim(string? reason) => string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
}

/// <summary>Phase (trọn nội dung, version lúc mở) + học viên + mọi phase của chương trình (dòng Phases, tracked) đã nạp SAU khoá chương trình.</summary>
internal sealed record LivePhaseContext(Phase Phase, Student Student, IReadOnlyList<Phase> ProgramPhases);

/// <summary>
/// NFR-f10-chuyen-phase-002: phần nạp chung của lệnh tạm dừng / tiếp tục / gia hạn — gọi TRONG IUnitOfWork.ExecuteInTransactionAsync: khoá chương
/// trình (UPDLOCK) rồi mới nạp phase, nên hai lệnh đồng thời trên cùng chương trình chạy tuần tự.
/// </summary>
internal static class LivePhaseLoader
{
    public static async Task<Result<LivePhaseContext>> LoadAsync(IPhaseRepository phases, IStudentRepository students, Guid coachId, Guid id,
        byte[] version, CancellationToken ct)
    {
        // NFR-f10-chuyen-phase-001: phase của coach khác coi như không tồn tại (404)
        if (await phases.GetProgramIdAsync(id, coachId, ct) is not { } programId)
            return PhaseErrors.NotFound;
        await phases.LockProgramAsync(programId, ct);
        if (await phases.GetForUpdateAsync(id, coachId, version, ct) is not { } phase)
            return PhaseErrors.NotFound;
        if (await students.GetAsync(phase.StudentId, coachId, ct) is not { } student)
            return StudentErrors.NotFound;
        var programPhases = await phases.ListInProgramForUpdateAsync(programId, ct);
        return new LivePhaseContext(phase, student, programPhases);
    }

    /// <summary>
    /// @BR-f10-chuyen-phase-025: học viên Đã kết thúc coaching → không gia hạn / tạm dừng / tiếp tục (kết thúc vẫn được). @BR-f10-chuyen-phase-026:
    /// chỉ đọc trạng thái coaching, không đổi.
    /// </summary>
    public static Error? RejectEndedCoaching(Student student)
    {
        ArgumentNullException.ThrowIfNull(student);
        return student.CoachingStatus == CoachingStatus.Ended ? PhaseErrors.StudentEnded : null;
    }
}
