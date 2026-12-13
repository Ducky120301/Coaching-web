using Coaching.Application.Abstractions;
using Coaching.Application.Coaches;
using Coaching.Application.Common;
using Coaching.Application.Students;
using Coaching.Domain.Plans;

namespace Coaching.Application.Plans.Queries;

/// <summary>
/// @BR-f10-chuyen-phase-019: GET …/resume-preview — lịch sau khi lùi nếu tiếp tục hôm nay (ngày kết thúc dự kiến mới, buổi còn lại). Không ghi gì.
/// NFR-f10-chuyen-phase-001: phase của coach khác → 404.
/// </summary>
public sealed class PreviewResumeHandler(CurrentCoach currentCoach, IPhaseRepository phases, IClock clock)
{
    public async Task<Result<ResumePreviewDto>> HandleAsync(Guid id, CancellationToken ct = default)
    {
        if (await currentCoach.GetAsync(ct) is not { } coach)
            return StudentErrors.CoachNotFound;
        if (await phases.GetAsync(id, coach.Id, ct) is not { } phase)
            return PhaseErrors.NotFound;
        var plan = PhaseLifecycle.Attempt(() => phase.PlanResume(clock.Today));
        if (!plan.IsSuccess)
            return plan.Error!;
        return new ResumePreviewDto(plan.Value.ResumeOn, plan.Value.PausedDays, plan.Value.NewEndDate,
            plan.Value.Sessions.Select(s => new ResumeSessionDto(s.Date, s.Name)).ToList(), []);
    }
}
