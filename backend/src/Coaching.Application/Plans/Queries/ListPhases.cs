using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;
using Coaching.Domain.Students;

namespace Coaching.Application.Plans.Queries;

public sealed class ListPhasesHandler(CurrentCoach currentCoach, IStudentRepository students, IPhaseRepository phases)
{
    public async Task<Result<IReadOnlyList<PhaseListItemDto>>> HandleAsync(Guid studentId, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await students.GetAsync(studentId, coach.Id, ct) is null)
            return StudentErrors.NotFound; // NFR-f05a-phase-buoi-tap-002

        // @BR-f05a-phase-buoi-tap-001: mọi phase trong chương trình của học viên, theo ngày bắt đầu rồi tên
        var items = (await phases.ListByStudentAsync(studentId, coach.Id, ct)).Select(PhaseListItemDto.From).ToList();
        return Result<IReadOnlyList<PhaseListItemDto>>.Success(items);
    }
}
