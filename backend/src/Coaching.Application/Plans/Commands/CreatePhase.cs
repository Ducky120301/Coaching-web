using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

/// <summary>Tạo phase nháp. null = coach chưa nhập (Domain báo lỗi theo mã).</summary>
public sealed record CreatePhaseCommand(
    string? Name,
    DateOnly? StartDate,
    int? Weeks,
    int? SessionsPerWeek,
    string? Goal,
    string? ScheduleNote)
{
    internal PhaseInfo ToInfo() => new(Name, StartDate, Weeks, SessionsPerWeek, Goal, ScheduleNote);
}

public sealed class CreatePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IProgramRepository programs,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    public async Task<Result<PhaseDetailDto>> HandleAsync(Guid studentId, CreatePhaseCommand command, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;

        // NFR-f05a-phase-buoi-tap-002: học viên của coach khác coi như không tồn tại
        if (await students.GetAsync(studentId, coach.Id, ct) is not { } student)
            return StudentErrors.NotFound;

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007: đang coaching / tạm dừng được, đã kết thúc thì không
        if (student.CoachingStatus == CoachingStatus.Ended)
            return PhaseErrors.StudentEnded;

        // @BR-f05a-phase-buoi-tap-001 @ADR-f05a-phase-buoi-tap-001: chương trình tạo ngầm ở phase đầu tiên, phase sau dùng lại
        var program = await programs.FindByStudentAsync(student.Id, coach.Id, ct);
        if (program is null)
        {
            program = Program.Create(coach.Id, student.Id);
            programs.Add(program);
        }

        // @BR-f05a-phase-buoi-tap-002…007 @BR-f05a-phase-buoi-tap-010 @BR-f05a-phase-buoi-tap-011 → 400 phase.*
        var phase = Phase.CreateDraft(program.Id, coach.Id, student.Id, command.ToInfo());

        // @BR-f05a-phase-buoi-tap-008 @BR-f05a-phase-buoi-tap-009: không chồng phase Đã lên lịch / Đang chạy; nháp thì được
        if (await PhaseOverlap.FindAsync(phases, phase, ct) is { } overlap)
            return overlap;

        phases.Add(phase);
        await unitOfWork.SaveChangesAsync(ct);

        return PhaseDetailDto.From(phase, clock);
    }
}
