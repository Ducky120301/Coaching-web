using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Commands;

public sealed class DeletePhaseHandler(
    CurrentCoach currentCoach,
    IStudentRepository students,
    IPhaseRepository phases,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return Result.Failure(StudentErrors.CoachNotFound);
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return Result.Failure(PhaseErrors.NotFound); // NFR-f05a-phase-buoi-tap-002

        // @BR-f05a-phase-buoi-tap-031 @ADR-f05a-phase-buoi-tap-007
        if (await students.GetAsync(phase.StudentId, coach.Id, ct) is not { } student)
            return Result.Failure(StudentErrors.NotFound);
        if (student.CoachingStatus == CoachingStatus.Ended)
            return Result.Failure(PhaseErrors.StudentEnded);

        // @BR-f05a-phase-buoi-tap-030 @BR-f06a-phat-hanh-vong-doi-029: chỉ phase Nháp xoá được; buổi (và bài) xoá theo, chương trình giữ nguyên
        if (phase.Status != PhaseStatus.Draft)
            return Result.Failure(PhaseErrors.NotDraft);

        phases.Remove(phase);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure(PhaseErrors.VersionConflict); // phase vừa được lưu ở nơi khác giữa lúc nạp và xoá
        }
        return Result.Success();
    }
}
