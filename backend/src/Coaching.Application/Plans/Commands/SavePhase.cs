using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Exercises;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>
/// @ADR-f05a-phase-buoi-tap-003: "Lưu nháp" gửi trọn phase + version lúc mở. null ở thông tin = coach chưa nhập (Domain báo lỗi
/// theo mã); <see cref="Sessions"/> null = giữ nguyên buổi tập.
/// </summary>
public sealed record SavePhaseCommand(
    string? Name,
    DateOnly? StartDate,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote,
    IReadOnlyList<SessionDraft>? Sessions,
    string? Version)
{
    internal PhaseInfo ToInfo() => new(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote);
}

public sealed class SavePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IExerciseRepository exercises,
    IExerciseCategoryRepository categories,
    IUnitOfWork unitOfWork)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid id, SavePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // @BR-f05a-phase-buoi-tap-029: bắt buộc version lúc mở
        if (StudentVersion.Parse(command.Version) is not { } version)
            return PhaseErrors.VersionRequired;

        // NFR-f05a-phase-buoi-tap-002: phase của coach khác coi như không tồn tại
        if (await phases.GetForUpdateAsync(id, coach.Id, version, ct) is not { } phase)
            return PhaseErrors.NotFound;

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: học viên đã kết thúc coaching → không sửa phase nào
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @ADR-f05a-phase-buoi-tap-003 @BR-f05a-phase-buoi-tap-003…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011:
        // thay toàn bộ thông tin → 400 phase.* (phase giữ nguyên)
        phase.UpdateInfo(command.ToInfo());

        // @BR-f05a-phase-buoi-tap-013 @BR-f05a-phase-buoi-tap-014 @BR-f05a-phase-buoi-tap-015 @BR-f05a-phase-buoi-tap-016 @BR-f05a-phase-buoi-tap-017 @BR-f05a-phase-buoi-tap-018 @BR-f05a-phase-buoi-tap-019 @ADR-f05a-phase-buoi-tap-002:
        // Sessions null → giữ nguyên buổi; có → thay trọn danh sách buổi (DomainException → 400 trước khi lưu)
        if (command.Sessions is not null)
        {
            // phần tử null (thân JSON lỗi) → 400 thay vì NullReferenceException
            if (command.Sessions.Any(s => s is null || (s.Exercises?.Any(e => e is null) ?? false)))
                return PhaseErrors.SessionsInvalid;

            // @BR-f05a-phase-buoi-tap-020 @BR-f05a-phase-buoi-tap-032 @BR-f05a-phase-buoi-tap-034 @ADR-f05a-phase-buoi-tap-005:
            // server chụp bản + áp liều mặc định, không tin client; một truy vấn bài + một truy vấn danh mục (NFR-f05a-phase-buoi-tap-001)
            var library = await PlanExerciseLibrary.LoadAsync(exercises, categories, coach.Id,
                PlanExerciseLibrary.ExerciseIdsOf(command.Sessions), ct);
            phase.ReplaceSessions(command.Sessions, library.SnapshotFor, library.DefaultDoseFor);
        }

        // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009
        if (await PhaseOverlap.FindAsync(phases, phase, ct) is { } overlap)
            return overlap;

        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return PhaseErrors.VersionConflict; // @BR-f05a-phase-buoi-tap-029
        }
        catch (ReferenceConstraintException)
        {
            return PhaseErrors.ExerciseUnavailable; // bài bị xoá khỏi thư viện giữa lúc kiểm và lúc ghi (FK SQL 547)
        }

        return PhaseDetailDto.From(phase);
    }
}
